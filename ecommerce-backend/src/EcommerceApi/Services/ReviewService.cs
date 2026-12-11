using EcommerceApi.Data;
using EcommerceApi.DTOs.Common;
using EcommerceApi.DTOs.Reviews;
using EcommerceApi.Interfaces;
using EcommerceApi.Models;
using Microsoft.EntityFrameworkCore;

namespace EcommerceApi.Services;

public class ReviewService : IReviewService
{
    private readonly ApplicationDbContext _db;

    public ReviewService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<ReviewDto>> GetProductReviewsAsync(Guid productId)
    {
        return await _db.Reviews
            .AsNoTracking()
            .Include(r => r.User)
            .Include(r => r.Product)
            .Where(r => r.ProductId == productId && r.IsApproved)
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => MapReview(r))
            .ToListAsync();
    }

    public async Task<ReviewDto> CreateReviewAsync(Guid userId, Guid productId, CreateReviewRequest request)
    {
        var product = await _db.Products.FindAsync(productId)
            ?? throw new KeyNotFoundException("Product not found.");

        var existing = await _db.Reviews
            .FirstOrDefaultAsync(r => r.ProductId == productId && r.UserId == userId);

        var hasPurchased = await _db.Orders
            .AnyAsync(o => o.UserId == userId &&
                           o.PaymentStatus == OrderPaymentStatus.Paid &&
                           o.Items.Any(i => i.ProductId == productId));

        if (existing != null)
        {
            existing.Rating = request.Rating;
            existing.Title = request.Title.Trim();
            existing.Comment = request.Comment.Trim();
            existing.IsVerifiedPurchase = hasPurchased;
            existing.UpdatedAt = DateTime.UtcNow;
        }
        else
        {
            existing = new Review
            {
                Id = Guid.NewGuid(),
                ProductId = productId,
                UserId = userId,
                Rating = request.Rating,
                Title = request.Title.Trim(),
                Comment = request.Comment.Trim(),
                IsVerifiedPurchase = hasPurchased,
                IsApproved = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            _db.Reviews.Add(existing);
        }

        await _db.SaveChangesAsync();
        await RecalculateProductRatingAsync(product.Id);

        var saved = await _db.Reviews
            .AsNoTracking()
            .Include(r => r.User)
            .Include(r => r.Product)
            .FirstAsync(r => r.Id == existing.Id);

        return MapReview(saved);
    }

    public async Task DeleteUserReviewAsync(Guid userId, Guid reviewId)
    {
        var review = await _db.Reviews.FirstOrDefaultAsync(r => r.Id == reviewId && r.UserId == userId)
            ?? throw new KeyNotFoundException("Review not found.");

        var productId = review.ProductId;
        _db.Reviews.Remove(review);
        await _db.SaveChangesAsync();
        await RecalculateProductRatingAsync(productId);
    }

    public async Task<PagedResult<ReviewDto>> GetAllReviewsAdminAsync(int page = 1, int pageSize = 20)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _db.Reviews
            .AsNoTracking()
            .Include(r => r.User)
            .Include(r => r.Product)
            .OrderByDescending(r => r.CreatedAt);

        var total = await query.CountAsync();
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

        return new PagedResult<ReviewDto>
        {
            Items = items.Select(MapReview).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = total
        };
    }

    public async Task<ReviewDto> ModerateReviewAsync(Guid reviewId, ModerateReviewRequest request)
    {
        var review = await _db.Reviews
            .Include(r => r.User)
            .Include(r => r.Product)
            .FirstOrDefaultAsync(r => r.Id == reviewId)
            ?? throw new KeyNotFoundException("Review not found.");

        review.IsApproved = request.IsApproved;
        review.AdminReply = request.AdminReply?.Trim();
        review.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        await RecalculateProductRatingAsync(review.ProductId);

        return MapReview(review);
    }

    public async Task DeleteReviewAdminAsync(Guid reviewId)
    {
        var review = await _db.Reviews.FindAsync(reviewId)
            ?? throw new KeyNotFoundException("Review not found.");

        var productId = review.ProductId;
        _db.Reviews.Remove(review);
        await _db.SaveChangesAsync();
        await RecalculateProductRatingAsync(productId);
    }

    private async Task RecalculateProductRatingAsync(Guid productId)
    {
        var product = await _db.Products.FindAsync(productId);
        if (product == null) return;

        var approvedRatings = await _db.Reviews
            .Where(r => r.ProductId == productId && r.IsApproved)
            .Select(r => r.Rating)
            .ToListAsync();

        product.ReviewCount = approvedRatings.Count;
        product.AverageRating = approvedRatings.Count > 0
            ? Math.Round((decimal)approvedRatings.Average(), 2)
            : 0m;
        await _db.SaveChangesAsync();
    }

    private static ReviewDto MapReview(Review r) => new()
    {
        Id = r.Id,
        ProductId = r.ProductId,
        ProductName = r.Product?.Name ?? string.Empty,
        UserId = r.UserId,
        UserName = r.User?.FullName ?? "Customer",
        Rating = r.Rating,
        Title = r.Title,
        Comment = r.Comment,
        IsVerifiedPurchase = r.IsVerifiedPurchase,
        IsApproved = r.IsApproved,
        AdminReply = r.AdminReply,
        CreatedAt = r.CreatedAt
    };
}
