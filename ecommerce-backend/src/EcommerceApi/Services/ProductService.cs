using System.Text.Json;
using System.Text.RegularExpressions;
using EcommerceApi.Data;
using EcommerceApi.DTOs.Common;
using EcommerceApi.DTOs.Products;
using EcommerceApi.Interfaces;
using EcommerceApi.Models;
using Microsoft.EntityFrameworkCore;

namespace EcommerceApi.Services;

public class ProductService : IProductService
{
    private readonly ApplicationDbContext _db;
    private readonly IFileStorageService _fileStorage;
    private readonly IEmailService _emailService;

    public ProductService(
        ApplicationDbContext db,
        IFileStorageService fileStorage,
        IEmailService emailService)
    {
        _db = db;
        _fileStorage = fileStorage;
        _emailService = emailService;
    }

    public async Task<PagedResult<ProductDto>> GetProductsAsync(ProductQueryParams query)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var productsQuery = _db.Products
            .AsNoTracking()
            .Include(p => p.Category)
            .AsQueryable();

        if (!query.IncludeInactive)
        {
            productsQuery = productsQuery.Where(p => p.IsActive && p.Category.IsActive);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            productsQuery = productsQuery.Where(p =>
                p.Name.ToLower().Contains(term) ||
                p.SKU.ToLower().Contains(term) ||
                (p.Brand != null && p.Brand.ToLower().Contains(term)) ||
                (p.ShortDescription != null && p.ShortDescription.ToLower().Contains(term)));
        }

        if (query.CategoryId.HasValue)
        {
            productsQuery = productsQuery.Where(p => p.CategoryId == query.CategoryId.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.CategorySlug))
        {
            var slug = query.CategorySlug.Trim().ToLower();
            productsQuery = productsQuery.Where(p => p.Category.Slug.ToLower() == slug);
        }

        if (!string.IsNullOrWhiteSpace(query.Brand))
        {
            var brand = query.Brand.Trim().ToLower();
            productsQuery = productsQuery.Where(p => p.Brand != null && p.Brand.ToLower() == brand);
        }

        if (query.MinPrice.HasValue)
            productsQuery = productsQuery.Where(p => p.Price >= query.MinPrice.Value);

        if (query.MaxPrice.HasValue)
            productsQuery = productsQuery.Where(p => p.Price <= query.MaxPrice.Value);

        if (query.Featured.HasValue)
            productsQuery = productsQuery.Where(p => p.IsFeatured == query.Featured.Value);

        if (query.InStock == true)
            productsQuery = productsQuery.Where(p => p.StockQuantity > 0);

        productsQuery = query.SortBy?.ToLowerInvariant() switch
        {
            "price_asc" => productsQuery.OrderBy(p => p.Price),
            "price_desc" => productsQuery.OrderByDescending(p => p.Price),
            "popular" => productsQuery.OrderByDescending(p => p.SoldCount).ThenByDescending(p => p.ReviewCount),
            "rating" => productsQuery.OrderByDescending(p => p.AverageRating).ThenByDescending(p => p.ReviewCount),
            _ => productsQuery.OrderByDescending(p => p.CreatedAt)
        };

        var totalCount = await productsQuery.CountAsync();
        var items = await productsQuery
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new PagedResult<ProductDto>
        {
            Items = items.Select(MapProduct).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task<ProductDto> GetProductByIdOrSlugAsync(string idOrSlug, bool includeInactive = false)
    {
        var query = _db.Products
            .AsNoTracking()
            .Include(p => p.Category)
            .AsQueryable();

        if (!includeInactive)
        {
            query = query.Where(p => p.IsActive && p.Category.IsActive);
        }

        Product? product;
        if (Guid.TryParse(idOrSlug, out var id))
        {
            product = await query.FirstOrDefaultAsync(p => p.Id == id);
        }
        else
        {
            product = await query.FirstOrDefaultAsync(p => p.Slug == idOrSlug);
        }

        if (product == null)
            throw new KeyNotFoundException("Product not found.");

        return MapProduct(product);
    }

    public async Task<ProductDto> CreateProductAsync(UpsertProductRequest request)
    {
        var categoryExists = await _db.Categories.AnyAsync(c => c.Id == request.CategoryId);
        if (!categoryExists)
            throw new ArgumentException("Selected category does not exist.");

        var sku = request.SKU.Trim().ToUpperInvariant();
        if (await _db.Products.AnyAsync(p => p.SKU == sku))
            throw new InvalidOperationException($"A product with SKU '{sku}' already exists.");

        var name = request.Name.Trim();
        var product = new Product
        {
            Id = Guid.NewGuid(),
            CategoryId = request.CategoryId,
            Name = name,
            Slug = await GenerateUniqueSlugAsync(name),
            SKU = sku,
            ShortDescription = request.ShortDescription?.Trim(),
            Description = request.Description.Trim(),
            Price = request.Price,
            CompareAtPrice = request.CompareAtPrice,
            StockQuantity = request.StockQuantity,
            LowStockThreshold = request.LowStockThreshold,
            Brand = request.Brand?.Trim(),
            ImageUrl = request.ImageUrl?.Trim(),
            GalleryJson = request.Gallery != null ? JsonSerializer.Serialize(request.Gallery) : null,
            IsFeatured = request.IsFeatured,
            IsActive = request.IsActive,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _db.Products.Add(product);
        await _db.SaveChangesAsync();

        return await GetProductByIdOrSlugAsync(product.Id.ToString(), includeInactive: true);
    }

    public async Task<ProductDto> UpdateProductAsync(Guid id, UpsertProductRequest request)
    {
        var product = await _db.Products.FindAsync(id)
            ?? throw new KeyNotFoundException("Product not found.");

        if (!await _db.Categories.AnyAsync(c => c.Id == request.CategoryId))
            throw new ArgumentException("Selected category does not exist.");

        var sku = request.SKU.Trim().ToUpperInvariant();
        if (await _db.Products.AnyAsync(p => p.Id != id && p.SKU == sku))
            throw new InvalidOperationException($"A product with SKU '{sku}' already exists.");

        var name = request.Name.Trim();
        if (!string.Equals(product.Name, name, StringComparison.OrdinalIgnoreCase))
        {
            product.Slug = await GenerateUniqueSlugAsync(name, id);
        }

        product.CategoryId = request.CategoryId;
        product.Name = name;
        product.SKU = sku;
        product.ShortDescription = request.ShortDescription?.Trim();
        product.Description = request.Description.Trim();
        product.Price = request.Price;
        product.CompareAtPrice = request.CompareAtPrice;
        product.StockQuantity = request.StockQuantity;
        product.LowStockThreshold = request.LowStockThreshold;
        product.Brand = request.Brand?.Trim();
        product.ImageUrl = request.ImageUrl?.Trim();
        if (request.Gallery != null)
        {
            product.GalleryJson = JsonSerializer.Serialize(request.Gallery);
        }
        product.IsFeatured = request.IsFeatured;
        product.IsActive = request.IsActive;
        product.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        if (product.StockQuantity <= product.LowStockThreshold)
        {
            await _emailService.SendLowStockAlertAsync(product.Name, product.SKU, product.StockQuantity);
        }

        return await GetProductByIdOrSlugAsync(product.Id.ToString(), includeInactive: true);
    }

    public async Task DeleteProductAsync(Guid id)
    {
        var product = await _db.Products
            .Include(p => p.OrderItems)
            .FirstOrDefaultAsync(p => p.Id == id)
            ?? throw new KeyNotFoundException("Product not found.");

        if (product.OrderItems.Any())
        {
            // Preserve historical order references by soft-deactivating
            product.IsActive = false;
            product.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            return;
        }

        _db.Products.Remove(product);
        await _db.SaveChangesAsync();
    }

    public async Task<ProductDto> UpdateInventoryAsync(Guid id, UpdateInventoryRequest request)
    {
        if (request.StockQuantity < 0)
            throw new ArgumentException("Stock quantity cannot be negative.");
        if (request.LowStockThreshold.HasValue && request.LowStockThreshold.Value < 0)
            throw new ArgumentException("Low stock threshold cannot be negative.");

        await using var transaction = await _db.Database.BeginTransactionAsync();

        var product = await _db.Products.FindAsync(id)
            ?? throw new KeyNotFoundException("Product not found.");

        product.StockQuantity = request.StockQuantity;
        if (request.LowStockThreshold.HasValue)
        {
            product.LowStockThreshold = request.LowStockThreshold.Value;
        }
        product.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        if (product.StockQuantity <= product.LowStockThreshold)
        {
            await _emailService.SendLowStockAlertAsync(product.Name, product.SKU, product.StockQuantity);
        }

        return await GetProductByIdOrSlugAsync(product.Id.ToString(), includeInactive: true);
    }

    public async Task<IReadOnlyList<ProductDto>> GetLowStockProductsAsync()
    {
        var products = await _db.Products
            .AsNoTracking()
            .Include(p => p.Category)
            .Where(p => p.IsActive && p.StockQuantity <= p.LowStockThreshold)
            .OrderBy(p => p.StockQuantity)
            .ToListAsync();

        return products.Select(MapProduct).ToList();
    }

    public async Task<string> UploadProductImageAsync(Guid id, IFormFile file, string baseUrl)
    {
        var product = await _db.Products.FindAsync(id)
            ?? throw new KeyNotFoundException("Product not found.");

        var imageUrl = await _fileStorage.SaveProductImageAsync(file, baseUrl);
        product.ImageUrl = imageUrl;
        product.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return imageUrl;
    }

    public static ProductDto MapProduct(Product p)
    {
        var gallery = new List<string>();
        if (!string.IsNullOrWhiteSpace(p.GalleryJson))
        {
            try
            {
                gallery = JsonSerializer.Deserialize<List<string>>(p.GalleryJson) ?? new List<string>();
            }
            catch
            {
                gallery = new List<string>();
            }
        }

        return new ProductDto
        {
            Id = p.Id,
            CategoryId = p.CategoryId,
            CategoryName = p.Category?.Name ?? string.Empty,
            CategorySlug = p.Category?.Slug ?? string.Empty,
            Name = p.Name,
            Slug = p.Slug,
            SKU = p.SKU,
            ShortDescription = p.ShortDescription,
            Description = p.Description,
            Price = p.Price,
            CompareAtPrice = p.CompareAtPrice,
            StockQuantity = p.StockQuantity,
            LowStockThreshold = p.LowStockThreshold,
            Brand = p.Brand,
            ImageUrl = p.ImageUrl,
            Gallery = gallery,
            IsFeatured = p.IsFeatured,
            IsActive = p.IsActive,
            AverageRating = p.AverageRating,
            ReviewCount = p.ReviewCount,
            SoldCount = p.SoldCount,
            CreatedAt = p.CreatedAt
        };
    }

    private async Task<string> GenerateUniqueSlugAsync(string name, Guid? excludeId = null)
    {
        var baseSlug = Regex.Replace(name.ToLowerInvariant(), @"[^a-z0-9\s-]", "");
        baseSlug = Regex.Replace(baseSlug, @"\s+", "-").Trim('-');
        if (string.IsNullOrEmpty(baseSlug)) baseSlug = "product";

        var slug = baseSlug;
        var counter = 1;
        while (await _db.Products.AnyAsync(p => p.Slug == slug && (!excludeId.HasValue || p.Id != excludeId.Value)))
        {
            slug = $"{baseSlug}-{counter++}";
        }
        return slug;
    }
}
