using System.ComponentModel.DataAnnotations;

namespace EcommerceApi.DTOs.Products;

public class ProductDto
{
    public Guid Id { get; set; }
    public Guid CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string CategorySlug { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string SKU { get; set; } = string.Empty;
    public string? ShortDescription { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public decimal? CompareAtPrice { get; set; }
    public int StockQuantity { get; set; }
    public int LowStockThreshold { get; set; }
    public string? Brand { get; set; }
    public string? ImageUrl { get; set; }
    public List<string> Gallery { get; set; } = new();
    public bool IsFeatured { get; set; }
    public bool IsActive { get; set; }
    public decimal AverageRating { get; set; }
    public int ReviewCount { get; set; }
    public int SoldCount { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class ProductQueryParams
{
    public string? Search { get; set; }
    public Guid? CategoryId { get; set; }
    public string? CategorySlug { get; set; }
    public string? Brand { get; set; }
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public bool? Featured { get; set; }
    public bool? InStock { get; set; }
    public string SortBy { get; set; } = "newest"; // newest, price_asc, price_desc, popular, rating
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 12;
    public bool IncludeInactive { get; set; } = false;
}

public class UpsertProductRequest
{
    [Required]
    public Guid CategoryId { get; set; }

    [Required, MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [Required, MaxLength(60)]
    public string SKU { get; set; } = string.Empty;

    [MaxLength(400)]
    public string? ShortDescription { get; set; }

    [Required]
    public string Description { get; set; } = string.Empty;

    [Range(0.01, 10000000)]
    public decimal Price { get; set; }

    [Range(0.01, 10000000)]
    public decimal? CompareAtPrice { get; set; }

    [Range(0, 1000000)]
    public int StockQuantity { get; set; }

    [Range(0, 10000)]
    public int LowStockThreshold { get; set; } = 10;

    [MaxLength(100)]
    public string? Brand { get; set; }

    [MaxLength(500)]
    public string? ImageUrl { get; set; }

    public List<string>? Gallery { get; set; }

    public bool IsFeatured { get; set; }
    public bool IsActive { get; set; } = true;
}

public class UpdateInventoryRequest
{
    [Range(0, 1000000)]
    public int StockQuantity { get; set; }

    [Range(0, 10000)]
    public int? LowStockThreshold { get; set; }
}
