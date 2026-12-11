using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EcommerceApi.Models;

public class RefundTransaction
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PaymentId { get; set; }
    public Guid OrderId { get; set; }

    [MaxLength(100)]
    public string? RazorpayRefundId { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal Amount { get; set; }

    [Required, MaxLength(10)]
    public string Currency { get; set; } = "INR";

    public RefundTransactionStatus Status { get; set; } = RefundTransactionStatus.Pending;

    [MaxLength(500)]
    public string? Reason { get; set; }

    [MaxLength(120)]
    public string? IdempotencyKey { get; set; }

    [MaxLength(500)]
    public string? FailureReason { get; set; }

    public string? RawPayloadJson { get; set; }

    public bool IsMock { get; set; }
    public bool Restocked { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ProcessedAt { get; set; }

    public Payment Payment { get; set; } = null!;
    public Order Order { get; set; } = null!;
}
