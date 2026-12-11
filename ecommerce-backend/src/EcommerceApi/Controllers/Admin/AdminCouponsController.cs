using EcommerceApi.DTOs.Coupons;
using EcommerceApi.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EcommerceApi.Controllers.Admin;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/admin/coupons")]
public class AdminCouponsController : ControllerBase
{
    private readonly ICouponService _couponService;

    public AdminCouponsController(ICouponService couponService)
    {
        _couponService = couponService;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CouponDto>>> GetCoupons()
    {
        return Ok(await _couponService.GetAllCouponsAsync());
    }

    [HttpPost]
    public async Task<ActionResult<CouponDto>> CreateCoupon([FromBody] UpsertCouponRequest request)
    {
        var created = await _couponService.CreateCouponAsync(request);
        return CreatedAtAction(nameof(GetCoupons), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<CouponDto>> UpdateCoupon(Guid id, [FromBody] UpsertCouponRequest request)
    {
        return Ok(await _couponService.UpdateCouponAsync(id, request));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteCoupon(Guid id)
    {
        await _couponService.DeleteCouponAsync(id);
        return NoContent();
    }
}
