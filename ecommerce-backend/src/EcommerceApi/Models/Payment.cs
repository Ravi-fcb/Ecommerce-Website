using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EcommerceApi.Models;

public class Payment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrderId { get; set; }
    public Guid UserId { get; set; }

    [Required, MaxLength(50)]
    public string Gateway { get; set; } = "Razorpay";

    [MaxLength(100)]
    public string? RazorpayOrderId { get; set; }

    [MaxLength(100)]
    public string? RazorpayPaymentId { get; set; }

    [MaxLength(256)]
    public string? RazorpaySignature { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal Amount { get; set; }

    [Required, MaxLength(10)]
    public string Currency { get; set; } = "INR";

    public PaymentRecordStatus Status { get; set; } = PaymentRecordStatus.Created;

    [MaxLength(500)]
    public string? FailureReason { get; set; }

    [MaxLength(100)]
    public string? WebhookEventId { get; set; }

    public string? RawPayloadJson { get; set; }

    [MaxLength(100)]
    public string? RefundId { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal? RefundAmount { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal RefundedAmount { get; set; }

    public bool IsMock { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? PaidAt { get; set; }
    public DateTime? RefundedAt { get; set; }

    public Order Order { get; set; } = null!;
    public ApplicationUser User { get; set; } = null!;
    public ICollection<RefundTransaction> RefundTransactions { get; set; } = new List<RefundTransaction>();
}
