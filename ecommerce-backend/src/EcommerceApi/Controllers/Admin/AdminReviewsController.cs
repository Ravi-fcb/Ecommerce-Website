using EcommerceApi.DTOs.Common;
using EcommerceApi.DTOs.Reviews;
using EcommerceApi.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EcommerceApi.Controllers.Admin;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/admin/reviews")]
public class AdminReviewsController : ControllerBase
{
    private readonly IReviewService _reviewService;

    public AdminReviewsController(IReviewService reviewService)
    {
        _reviewService = reviewService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<ReviewDto>>> GetReviews([FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        return Ok(await _reviewService.GetAllReviewsAdminAsync(page, pageSize));
    }

    [HttpPatch("{id:guid}/moderate")]
    public async Task<ActionResult<ReviewDto>> ModerateReview(Guid id, [FromBody] ModerateReviewRequest request)
    {
        return Ok(await _reviewService.ModerateReviewAsync(id, request));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteReview(Guid id)
    {
        await _reviewService.DeleteReviewAdminAsync(id);
        return NoContent();
    }
}
