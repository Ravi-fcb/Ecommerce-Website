using System.Text.RegularExpressions;
using EcommerceApi.Data;
using EcommerceApi.DTOs.Categories;
using EcommerceApi.Interfaces;
using EcommerceApi.Models;
using Microsoft.EntityFrameworkCore;

namespace EcommerceApi.Services;

public class CategoryService : ICategoryService
{
    private readonly ApplicationDbContext _db;

    public CategoryService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync(bool includeInactive = false)
    {
        var query = _db.Categories.AsNoTracking();
        if (!includeInactive)
        {
            query = query.Where(c => c.IsActive);
        }

        return await query
            .OrderBy(c => c.DisplayOrder)
            .ThenBy(c => c.Name)
            .Select(c => new CategoryDto
            {
                Id = c.Id,
                Name = c.Name,
                Slug = c.Slug,
                Description = c.Description,
                ImageUrl = c.ImageUrl,
                IsActive = c.IsActive,
                DisplayOrder = c.DisplayOrder,
                ProductCount = c.Products.Count(p => p.IsActive)
            })
            .ToListAsync();
    }

    public async Task<CategoryDto> GetCategoryByIdAsync(Guid id)
    {
        var c = await _db.Categories
            .AsNoTracking()
            .Include(x => x.Products)
            .FirstOrDefaultAsync(x => x.Id == id)
            ?? throw new KeyNotFoundException("Category not found.");

        return new CategoryDto
        {
            Id = c.Id,
            Name = c.Name,
            Slug = c.Slug,
            Description = c.Description,
            ImageUrl = c.ImageUrl,
            IsActive = c.IsActive,
            DisplayOrder = c.DisplayOrder,
            ProductCount = c.Products.Count(p => p.IsActive)
        };
    }

    public async Task<CategoryDto> CreateCategoryAsync(UpsertCategoryRequest request)
    {
        var name = request.Name.Trim();
        if (await _db.Categories.AnyAsync(c => c.Name.ToLower() == name.ToLower()))
        {
            throw new InvalidOperationException($"Category '{name}' already exists.");
        }

        var slug = await GenerateUniqueSlugAsync(name);
        var category = new Category
        {
            Id = Guid.NewGuid(),
            Name = name,
            Slug = slug,
            Description = request.Description?.Trim(),
            ImageUrl = request.ImageUrl?.Trim(),
            IsActive = request.IsActive,
            DisplayOrder = request.DisplayOrder,
            CreatedAt = DateTime.UtcNow
        };

        _db.Categories.Add(category);
        await _db.SaveChangesAsync();

        return await GetCategoryByIdAsync(category.Id);
    }

    public async Task<CategoryDto> UpdateCategoryAsync(Guid id, UpsertCategoryRequest request)
    {
        var category = await _db.Categories.FindAsync(id)
            ?? throw new KeyNotFoundException("Category not found.");

        var name = request.Name.Trim();
        if (await _db.Categories.AnyAsync(c => c.Id != id && c.Name.ToLower() == name.ToLower()))
        {
            throw new InvalidOperationException($"Category '{name}' already exists.");
        }

        if (!string.Equals(category.Name, name, StringComparison.OrdinalIgnoreCase))
        {
            category.Slug = await GenerateUniqueSlugAsync(name, id);
        }

        category.Name = name;
        category.Description = request.Description?.Trim();
        category.ImageUrl = request.ImageUrl?.Trim();
        category.IsActive = request.IsActive;
        category.DisplayOrder = request.DisplayOrder;

        await _db.SaveChangesAsync();
        return await GetCategoryByIdAsync(category.Id);
    }

    public async Task DeleteCategoryAsync(Guid id)
    {
        var category = await _db.Categories
            .Include(c => c.Products)
            .FirstOrDefaultAsync(c => c.Id == id)
            ?? throw new KeyNotFoundException("Category not found.");

        if (category.Products.Any())
        {
            throw new InvalidOperationException("Cannot delete a category that has products. Move or delete products first.");
        }

        _db.Categories.Remove(category);
        await _db.SaveChangesAsync();
    }

    private async Task<string> GenerateUniqueSlugAsync(string name, Guid? excludeId = null)
    {
        var baseSlug = Regex.Replace(name.ToLowerInvariant(), @"[^a-z0-9\s-]", "");
        baseSlug = Regex.Replace(baseSlug, @"\s+", "-").Trim('-');
        if (string.IsNullOrEmpty(baseSlug)) baseSlug = "category";

        var slug = baseSlug;
        var counter = 1;
        while (await _db.Categories.AnyAsync(c => c.Slug == slug && (!excludeId.HasValue || c.Id != excludeId.Value)))
        {
            slug = $"{baseSlug}-{counter++}";
        }
        return slug;
    }
}
