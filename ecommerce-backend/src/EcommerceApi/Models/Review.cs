using System.ComponentModel.DataAnnotations;

namespace EcommerceApi.Models;

public class Review
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProductId { get; set; }
    public Guid UserId { get; set; }

    [Range(1, 5)]
    public int Rating { get; set; }

    [Required, MaxLength(150)]
    public string Title { get; set; } = string.Empty;

    [Required, MaxLength(2000)]
    public string Comment { get; set; } = string.Empty;

    public bool IsVerifiedPurchase { get; set; }
    public bool IsApproved { get; set; } = true;

    [MaxLength(1000)]
    public string? AdminReply { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public Product Product { get; set; } = null!;
    public ApplicationUser User { get; set; } = null!;
}
