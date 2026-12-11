using EcommerceApi.Data;
using EcommerceApi.DTOs.Cart;
using EcommerceApi.DTOs.Wishlist;
using EcommerceApi.Interfaces;
using EcommerceApi.Models;
using Microsoft.EntityFrameworkCore;

namespace EcommerceApi.Services;

public class WishlistService : IWishlistService
{
    private readonly ApplicationDbContext _db;
    private readonly ICartService _cartService;

    public WishlistService(ApplicationDbContext db, ICartService cartService)
    {
        _db = db;
        _cartService = cartService;
    }

    public async Task<WishlistDto> GetWishlistAsync(Guid userId)
    {
        var wishlist = await GetOrCreateWishlistAsync(userId);
        return MapWishlist(wishlist);
    }

    public async Task<WishlistDto> AddItemAsync(Guid userId, Guid productId)
    {
        var productExists = await _db.Products.AnyAsync(p => p.Id == productId && p.IsActive);
        if (!productExists)
            throw new KeyNotFoundException("Product not found.");

        var wishlist = await GetOrCreateWishlistAsync(userId);
        if (!wishlist.Items.Any(i => i.ProductId == productId))
        {
            var item = new WishlistItem
            {
                Id = Guid.NewGuid(),
                WishlistId = wishlist.Id,
                ProductId = productId,
                AddedAt = DateTime.UtcNow
            };
            _db.WishlistItems.Add(item);
            await _db.SaveChangesAsync();
            wishlist = await GetOrCreateWishlistAsync(userId);
        }

        return MapWishlist(wishlist);
    }

    public async Task<WishlistDto> RemoveItemAsync(Guid userId, Guid productId)
    {
        var wishlist = await GetOrCreateWishlistAsync(userId);
        var item = wishlist.Items.FirstOrDefault(i => i.ProductId == productId);
        if (item != null)
        {
            _db.WishlistItems.Remove(item);
            wishlist.Items.Remove(item);
            await _db.SaveChangesAsync();
        }

        return MapWishlist(wishlist);
    }

    public async Task<CartDto> MoveToCartAsync(Guid userId, Guid productId)
    {
        var cart = await _cartService.AddItemAsync(userId, new AddToCartRequest
        {
            ProductId = productId,
            Quantity = 1
        });
        await RemoveItemAsync(userId, productId);
        return cart;
    }

    private async Task<Wishlist> GetOrCreateWishlistAsync(Guid userId)
    {
        var wishlist = await _db.Wishlists
            .Include(w => w.Items)
            .ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(w => w.UserId == userId);

        if (wishlist != null) return wishlist;

        wishlist = new Wishlist
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            CreatedAt = DateTime.UtcNow
        };
        _db.Wishlists.Add(wishlist);
        await _db.SaveChangesAsync();
        return wishlist;
    }

    private static WishlistDto MapWishlist(Wishlist w) => new()
    {
        Id = w.Id,
        Items = w.Items
            .OrderByDescending(i => i.AddedAt)
            .Select(i => new WishlistItemDto
            {
                Id = i.Id,
                ProductId = i.ProductId,
                ProductName = i.Product.Name,
                ProductSlug = i.Product.Slug,
                ProductImageUrl = i.Product.ImageUrl,
                Price = i.Product.Price,
                CompareAtPrice = i.Product.CompareAtPrice,
                StockQuantity = i.Product.StockQuantity,
                AverageRating = i.Product.AverageRating,
                AddedAt = i.AddedAt
            })
            .ToList()
    };
}
