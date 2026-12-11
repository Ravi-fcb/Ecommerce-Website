using EcommerceApi.DTOs.Coupons;
using EcommerceApi.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EcommerceApi.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class CouponsController : ControllerBase
{
    private readonly ICouponService _couponService;

    public CouponsController(ICouponService couponService)
    {
        _couponService = couponService;
    }

    [HttpPost("validate")]
    public async Task<ActionResult<ValidateCouponResponse>> ValidateCoupon([FromBody] ValidateCouponRequest request)
    {
        return Ok(await _couponService.ValidateCouponAsync(request.Code, request.OrderSubtotal));
    }
}
