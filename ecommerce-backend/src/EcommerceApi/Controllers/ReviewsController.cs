using EcommerceApi.Configuration;
using EcommerceApi.DTOs.Reviews;
using EcommerceApi.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EcommerceApi.Controllers;

[ApiController]
[Route("api")]
public class ReviewsController : ControllerBase
{
    private readonly IReviewService _reviewService;

    public ReviewsController(IReviewService reviewService)
    {
        _reviewService = reviewService;
    }

    [HttpGet("products/{productId:guid}/reviews")]
    public async Task<ActionResult<IReadOnlyList<ReviewDto>>> GetProductReviews(Guid productId)
    {
        return Ok(await _reviewService.GetProductReviewsAsync(productId));
    }

    [Authorize]
    [HttpPost("products/{productId:guid}/reviews")]
    public async Task<ActionResult<ReviewDto>> CreateReview(Guid productId, [FromBody] CreateReviewRequest request)
    {
        return Ok(await _reviewService.CreateReviewAsync(User.GetUserId(), productId, request));
    }

    [Authorize]
    [HttpDelete("reviews/{reviewId:guid}")]
    public async Task<IActionResult> DeleteReview(Guid reviewId)
    {
        await _reviewService.DeleteUserReviewAsync(User.GetUserId(), reviewId);
        return NoContent();
    }
}
