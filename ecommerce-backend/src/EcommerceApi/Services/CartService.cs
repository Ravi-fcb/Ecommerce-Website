using EcommerceApi.Configuration;
using EcommerceApi.Data;
using EcommerceApi.DTOs.Cart;
using EcommerceApi.Interfaces;
using EcommerceApi.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EcommerceApi.Services;

public class CartService : ICartService
{
    private readonly ApplicationDbContext _db;
    private readonly ICouponService _couponService;
    private readonly StoreSettings _storeSettings;

    public CartService(
        ApplicationDbContext db,
        ICouponService couponService,
        IOptions<StoreSettings> storeSettings)
    {
        _db = db;
        _couponService = couponService;
        _storeSettings = storeSettings.Value;
    }

    public async Task<CartDto> GetCartAsync(Guid userId)
    {
        var cart = await GetOrCreateCartEntityAsync(userId);
        return await BuildCartDtoAsync(cart);
    }

    public async Task<CartDto> AddItemAsync(Guid userId, AddToCartRequest request)
    {
        if (request.Quantity <= 0)
            throw new ArgumentException("Quantity must be at least 1.");

        var product = await _db.Products
            .Include(p => p.Category)
            .FirstOrDefaultAsync(p => p.Id == request.ProductId && p.IsActive && p.Category.IsActive)
            ?? throw new KeyNotFoundException("Product not found or unavailable.");

        if (product.StockQuantity <= 0)
            throw new InvalidOperationException("This product is currently out of stock.");

        var cart = await GetOrCreateCartEntityAsync(userId);
        var existingItem = cart.Items.FirstOrDefault(i => i.ProductId == request.ProductId);

        var desiredQty = (existingItem?.Quantity ?? 0) + request.Quantity;
        if (desiredQty > product.StockQuantity)
            throw new InvalidOperationException($"Only {product.StockQuantity} unit(s) available in stock.");

        if (existingItem != null)
        {
            existingItem.Quantity = desiredQty;
        }
        else
        {
            var item = new CartItem
            {
                Id = Guid.NewGuid(),
                CartId = cart.Id,
                ProductId = product.Id,
                Quantity = request.Quantity,
                AddedAt = DateTime.UtcNow
            };
            _db.CartItems.Add(item);
        }

        cart.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        cart = await GetOrCreateCartEntityAsync(userId);
        return await BuildCartDtoAsync(cart);
    }

    public async Task<CartDto> UpdateItemQuantityAsync(Guid userId, Guid itemId, UpdateCartItemRequest request)
    {
        if (request.Quantity <= 0)
            throw new ArgumentException("Quantity must be at least 1.");

        var cart = await GetOrCreateCartEntityAsync(userId);
        var item = cart.Items.FirstOrDefault(i => i.Id == itemId)
            ?? throw new KeyNotFoundException("Cart item not found.");

        if (!item.Product.IsActive)
            throw new InvalidOperationException($"Product '{item.Product.Name}' is no longer available.");

        if (request.Quantity > item.Product.StockQuantity)
            throw new InvalidOperationException($"Only {item.Product.StockQuantity} unit(s) available in stock.");

        item.Quantity = request.Quantity;
        cart.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return await BuildCartDtoAsync(cart);
    }

    public async Task<CartDto> RemoveItemAsync(Guid userId, Guid itemId)
    {
        var cart = await GetOrCreateCartEntityAsync(userId);
        var item = cart.Items.FirstOrDefault(i => i.Id == itemId)
            ?? throw new KeyNotFoundException("Cart item not found.");

        _db.CartItems.Remove(item);
        cart.Items.Remove(item);
        cart.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return await BuildCartDtoAsync(cart);
    }

    public async Task ClearCartAsync(Guid userId)
    {
        var cart = await _db.Carts
            .Include(c => c.Items)
            .FirstOrDefaultAsync(c => c.UserId == userId);

        if (cart == null) return;

        _db.CartItems.RemoveRange(cart.Items);
        cart.AppliedCouponCode = null;
        cart.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
    }

    public async Task<CartDto> ApplyCouponAsync(Guid userId, string code)
    {
        var cart = await GetOrCreateCartEntityAsync(userId);
        var subtotal = cart.Items.Where(i => i.Product.IsActive).Sum(i => i.Product.Price * i.Quantity);

        var validation = await _couponService.ValidateCouponAsync(code, subtotal);
        if (!validation.IsValid)
            throw new InvalidOperationException(validation.Message);

        cart.AppliedCouponCode = validation.Code;
        cart.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return await BuildCartDtoAsync(cart);
    }

    public async Task<CartDto> RemoveCouponAsync(Guid userId)
    {
        var cart = await GetOrCreateCartEntityAsync(userId);
        cart.AppliedCouponCode = null;
        cart.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return await BuildCartDtoAsync(cart);
    }

    private async Task<Cart> GetOrCreateCartEntityAsync(Guid userId)
    {
        var cart = await _db.Carts
            .Include(c => c.Items)
            .ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(c => c.UserId == userId);

        if (cart != null) return cart;

        cart = new Cart
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            UpdatedAt = DateTime.UtcNow
        };
        _db.Carts.Add(cart);
        await _db.SaveChangesAsync();
        return cart;
    }

    private async Task<CartDto> BuildCartDtoAsync(Cart cart)
    {
        var itemDtos = cart.Items
            .OrderBy(i => i.AddedAt)
            .Select(i => new CartItemDto
            {
                Id = i.Id,
                ProductId = i.ProductId,
                ProductName = i.Product.Name,
                ProductSlug = i.Product.Slug,
                ProductImageUrl = i.Product.ImageUrl,
                UnitPrice = i.Product.Price,
                CompareAtPrice = i.Product.CompareAtPrice,
                Quantity = i.Quantity,
                AvailableStock = i.Product.StockQuantity,
                IsAvailable = i.Product.IsActive && i.Product.StockQuantity >= i.Quantity,
                LineTotal = i.Product.Price * i.Quantity
            })
            .ToList();

        var subtotal = itemDtos.Sum(i => i.LineTotal);
        decimal discountAmount = 0m;
        string? appliedCoupon = cart.AppliedCouponCode;
        string? couponError = null;

        if (!string.IsNullOrWhiteSpace(appliedCoupon) && subtotal > 0)
        {
            var validation = await _couponService.ValidateCouponAsync(appliedCoupon, subtotal);
            if (validation.IsValid)
            {
                discountAmount = validation.DiscountAmount;
                appliedCoupon = validation.Code;
            }
            else
            {
                couponError = validation.Message;
                appliedCoupon = null;
            }
        }

        var taxableAmount = Math.Max(0m, subtotal - discountAmount);
        var taxAmount = Math.Round(taxableAmount * (_storeSettings.TaxRatePercent / 100m), 2);
        var shippingCharge = subtotal == 0 || subtotal >= _storeSettings.FreeShippingThreshold
            ? 0m
            : _storeSettings.ShippingFee;
        var totalAmount = Math.Round(taxableAmount + taxAmount + shippingCharge, 2);

        return new CartDto
        {
            Id = cart.Id,
            Items = itemDtos,
            AppliedCouponCode = appliedCoupon,
            CouponError = couponError,
            Subtotal = subtotal,
            DiscountAmount = discountAmount,
            TaxAmount = taxAmount,
            ShippingCharge = shippingCharge,
            TotalAmount = totalAmount,
            TotalItems = itemDtos.Sum(i => i.Quantity)
        };
    }
}
