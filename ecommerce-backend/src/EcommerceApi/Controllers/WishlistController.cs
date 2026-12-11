using EcommerceApi.Configuration;
using EcommerceApi.DTOs.Cart;
using EcommerceApi.DTOs.Wishlist;
using EcommerceApi.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EcommerceApi.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class WishlistController : ControllerBase
{
    private readonly IWishlistService _wishlistService;

    public WishlistController(IWishlistService wishlistService)
    {
        _wishlistService = wishlistService;
    }

    [HttpGet]
    public async Task<ActionResult<WishlistDto>> GetWishlist()
    {
        return Ok(await _wishlistService.GetWishlistAsync(User.GetUserId()));
    }

    [HttpPost("items/{productId:guid}")]
    public async Task<ActionResult<WishlistDto>> AddItem(Guid productId)
    {
        return Ok(await _wishlistService.AddItemAsync(User.GetUserId(), productId));
    }

    [HttpDelete("items/{productId:guid}")]
    public async Task<ActionResult<WishlistDto>> RemoveItem(Guid productId)
    {
        return Ok(await _wishlistService.RemoveItemAsync(User.GetUserId(), productId));
    }

    [HttpPost("items/{productId:guid}/move-to-cart")]
    public async Task<ActionResult<CartDto>> MoveToCart(Guid productId)
    {
        return Ok(await _wishlistService.MoveToCartAsync(User.GetUserId(), productId));
    }
}
