using EcommerceApi.DTOs.Addresses;
using EcommerceApi.DTOs.Cart;
using EcommerceApi.DTOs.Coupons;
using EcommerceApi.DTOs.Wishlist;

namespace EcommerceApi.Interfaces;

public interface ICartService
{
    Task<CartDto> GetCartAsync(Guid userId);
    Task<CartDto> AddItemAsync(Guid userId, AddToCartRequest request);
    Task<CartDto> UpdateItemQuantityAsync(Guid userId, Guid itemId, UpdateCartItemRequest request);
    Task<CartDto> RemoveItemAsync(Guid userId, Guid itemId);
    Task ClearCartAsync(Guid userId);
    Task<CartDto> ApplyCouponAsync(Guid userId, string code);
    Task<CartDto> RemoveCouponAsync(Guid userId);
}

public interface IWishlistService
{
    Task<WishlistDto> GetWishlistAsync(Guid userId);
    Task<WishlistDto> AddItemAsync(Guid userId, Guid productId);
    Task<WishlistDto> RemoveItemAsync(Guid userId, Guid productId);
    Task<CartDto> MoveToCartAsync(Guid userId, Guid productId);
}

public interface IAddressService
{
    Task<IReadOnlyList<AddressDto>> GetUserAddressesAsync(Guid userId);
    Task<AddressDto> CreateAddressAsync(Guid userId, UpsertAddressRequest request);
    Task<AddressDto> UpdateAddressAsync(Guid userId, Guid addressId, UpsertAddressRequest request);
    Task DeleteAddressAsync(Guid userId, Guid addressId);
}

public interface ICouponService
{
    Task<IReadOnlyList<CouponDto>> GetAllCouponsAsync();
    Task<CouponDto> CreateCouponAsync(UpsertCouponRequest request);
    Task<CouponDto> UpdateCouponAsync(Guid id, UpsertCouponRequest request);
    Task DeleteCouponAsync(Guid id);
    Task<ValidateCouponResponse> ValidateCouponAsync(string code, decimal orderSubtotal);
}
