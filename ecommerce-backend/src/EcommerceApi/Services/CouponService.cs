using EcommerceApi.Data;
using EcommerceApi.DTOs.Coupons;
using EcommerceApi.Interfaces;
using EcommerceApi.Models;
using Microsoft.EntityFrameworkCore;

namespace EcommerceApi.Services;

public class CouponService : ICouponService
{
    private readonly ApplicationDbContext _db;

    public CouponService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<CouponDto>> GetAllCouponsAsync()
    {
        return await _db.Coupons
            .AsNoTracking()
            .OrderByDescending(c => c.CreatedAt)
            .Select(c => MapCoupon(c))
            .ToListAsync();
    }

    public async Task<CouponDto> CreateCouponAsync(UpsertCouponRequest request)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        if (await _db.Coupons.AnyAsync(c => c.Code == code))
            throw new InvalidOperationException($"Coupon code '{code}' already exists.");

        if (request.DiscountType == DiscountType.Percentage && request.DiscountValue > 90)
            throw new ArgumentException("Percentage discount cannot exceed 90%.");

        if (request.ExpiresAt <= request.StartsAt)
            throw new ArgumentException("Expiry date must be after start date.");

        var coupon = new Coupon
        {
            Id = Guid.NewGuid(),
            Code = code,
            Description = request.Description?.Trim(),
            DiscountType = request.DiscountType,
            DiscountValue = request.DiscountValue,
            MinOrderAmount = request.MinOrderAmount,
            MaxDiscountAmount = request.MaxDiscountAmount,
            UsageLimit = request.UsageLimit,
            StartsAt = request.StartsAt,
            ExpiresAt = request.ExpiresAt,
            IsActive = request.IsActive,
            CreatedAt = DateTime.UtcNow
        };

        _db.Coupons.Add(coupon);
        await _db.SaveChangesAsync();
        return MapCoupon(coupon);
    }

    public async Task<CouponDto> UpdateCouponAsync(Guid id, UpsertCouponRequest request)
    {
        var coupon = await _db.Coupons.FindAsync(id)
            ?? throw new KeyNotFoundException("Coupon not found.");

        var code = request.Code.Trim().ToUpperInvariant();
        if (await _db.Coupons.AnyAsync(c => c.Id != id && c.Code == code))
            throw new InvalidOperationException($"Coupon code '{code}' already exists.");

        if (request.DiscountType == DiscountType.Percentage && request.DiscountValue > 90)
            throw new ArgumentException("Percentage discount cannot exceed 90%.");

        coupon.Code = code;
        coupon.Description = request.Description?.Trim();
        coupon.DiscountType = request.DiscountType;
        coupon.DiscountValue = request.DiscountValue;
        coupon.MinOrderAmount = request.MinOrderAmount;
        coupon.MaxDiscountAmount = request.MaxDiscountAmount;
        coupon.UsageLimit = request.UsageLimit;
        coupon.StartsAt = request.StartsAt;
        coupon.ExpiresAt = request.ExpiresAt;
        coupon.IsActive = request.IsActive;

        await _db.SaveChangesAsync();
        return MapCoupon(coupon);
    }

    public async Task DeleteCouponAsync(Guid id)
    {
        var coupon = await _db.Coupons.FindAsync(id)
            ?? throw new KeyNotFoundException("Coupon not found.");

        _db.Coupons.Remove(coupon);
        await _db.SaveChangesAsync();
    }

    public async Task<ValidateCouponResponse> ValidateCouponAsync(string code, decimal orderSubtotal)
    {
        var normalized = code.Trim().ToUpperInvariant();
        var coupon = await _db.Coupons.AsNoTracking().FirstOrDefaultAsync(c => c.Code == normalized);

        if (coupon == null || !coupon.IsActive)
        {
            return new ValidateCouponResponse { IsValid = false, Message = "Invalid or inactive coupon code." };
        }

        var now = DateTime.UtcNow;
        if (now < coupon.StartsAt)
        {
            return new ValidateCouponResponse { IsValid = false, Message = "This coupon is not active yet." };
        }

        if (now > coupon.ExpiresAt)
        {
            return new ValidateCouponResponse { IsValid = false, Message = "This coupon has expired." };
        }

        if (coupon.UsageLimit.HasValue && coupon.UsedCount >= coupon.UsageLimit.Value)
        {
            return new ValidateCouponResponse { IsValid = false, Message = "This coupon has reached its usage limit." };
        }

        if (orderSubtotal < coupon.MinOrderAmount)
        {
            return new ValidateCouponResponse
            {
                IsValid = false,
                Message = $"Minimum order amount of INR {coupon.MinOrderAmount:N2} is required for this coupon."
            };
        }

        decimal discount = coupon.DiscountType == DiscountType.Percentage
            ? Math.Round(orderSubtotal * (coupon.DiscountValue / 100m), 2)
            : coupon.DiscountValue;

        if (coupon.MaxDiscountAmount.HasValue && discount > coupon.MaxDiscountAmount.Value)
        {
            discount = coupon.MaxDiscountAmount.Value;
        }

        discount = Math.Min(discount, orderSubtotal);

        return new ValidateCouponResponse
        {
            IsValid = true,
            Code = coupon.Code,
            DiscountAmount = discount,
            Message = $"Coupon '{coupon.Code}' applied! You save INR {discount:N2}."
        };
    }

    private static CouponDto MapCoupon(Coupon c) => new()
    {
        Id = c.Id,
        Code = c.Code,
        Description = c.Description,
        DiscountType = c.DiscountType,
        DiscountValue = c.DiscountValue,
        MinOrderAmount = c.MinOrderAmount,
        MaxDiscountAmount = c.MaxDiscountAmount,
        UsageLimit = c.UsageLimit,
        UsedCount = c.UsedCount,
        StartsAt = c.StartsAt,
        ExpiresAt = c.ExpiresAt,
        IsActive = c.IsActive
    };
}
