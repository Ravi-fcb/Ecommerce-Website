using EcommerceApi.Configuration;
using EcommerceApi.DTOs.Cart;
using EcommerceApi.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EcommerceApi.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class CartController : ControllerBase
{
    private readonly ICartService _cartService;

    public CartController(ICartService cartService)
    {
        _cartService = cartService;
    }

    [HttpGet]
    public async Task<ActionResult<CartDto>> GetCart()
    {
        return Ok(await _cartService.GetCartAsync(User.GetUserId()));
    }

    [HttpPost("items")]
    public async Task<ActionResult<CartDto>> AddItem([FromBody] AddToCartRequest request)
    {
        return Ok(await _cartService.AddItemAsync(User.GetUserId(), request));
    }

    [HttpPut("items/{itemId:guid}")]
    public async Task<ActionResult<CartDto>> UpdateItem(Guid itemId, [FromBody] UpdateCartItemRequest request)
    {
        return Ok(await _cartService.UpdateItemQuantityAsync(User.GetUserId(), itemId, request));
    }

    [HttpDelete("items/{itemId:guid}")]
    public async Task<ActionResult<CartDto>> RemoveItem(Guid itemId)
    {
        return Ok(await _cartService.RemoveItemAsync(User.GetUserId(), itemId));
    }

    [HttpDelete]
    public async Task<IActionResult> ClearCart()
    {
        await _cartService.ClearCartAsync(User.GetUserId());
        return NoContent();
    }

    [HttpPost("apply-coupon")]
    public async Task<ActionResult<CartDto>> ApplyCoupon([FromBody] ApplyCouponRequest request)
    {
        return Ok(await _cartService.ApplyCouponAsync(User.GetUserId(), request.Code));
    }

    [HttpDelete("remove-coupon")]
    public async Task<ActionResult<CartDto>> RemoveCoupon()
    {
        return Ok(await _cartService.RemoveCouponAsync(User.GetUserId()));
    }
}
