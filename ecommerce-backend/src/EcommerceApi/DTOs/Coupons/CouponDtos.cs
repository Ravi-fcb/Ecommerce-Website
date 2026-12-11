using System.ComponentModel.DataAnnotations;
using EcommerceApi.Models;

namespace EcommerceApi.DTOs.Coupons;

public class CouponDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DiscountType DiscountType { get; set; }
    public decimal DiscountValue { get; set; }
    public decimal MinOrderAmount { get; set; }
    public decimal? MaxDiscountAmount { get; set; }
    public int? UsageLimit { get; set; }
    public int UsedCount { get; set; }
    public DateTime StartsAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public bool IsActive { get; set; }
}

public class UpsertCouponRequest
{
    [Required, MaxLength(50)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(250)]
    public string? Description { get; set; }

    public DiscountType DiscountType { get; set; }

    [Range(0.01, 1000000)]
    public decimal DiscountValue { get; set; }

    [Range(0, 1000000)]
    public decimal MinOrderAmount { get; set; }

    [Range(0.01, 1000000)]
    public decimal? MaxDiscountAmount { get; set; }

    [Range(1, 1000000)]
    public int? UsageLimit { get; set; }

    public DateTime StartsAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; } = DateTime.UtcNow.AddMonths(1);
    public bool IsActive { get; set; } = true;
}

public class ValidateCouponRequest
{
    [Required]
    public string Code { get; set; } = string.Empty;

    [Range(0, 10000000)]
    public decimal OrderSubtotal { get; set; }
}

public class ValidateCouponResponse
{
    public bool IsValid { get; set; }
    public string Message { get; set; } = string.Empty;
    public decimal DiscountAmount { get; set; }
    public string? Code { get; set; }
}
