using System.ComponentModel.DataAnnotations;

namespace EcommerceApi.Models;

public class WebhookEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required, MaxLength(120)]
    public string EventId { get; set; } = string.Empty;

    [Required, MaxLength(100)]
    public string EventType { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? RazorpayOrderId { get; set; }

    [MaxLength(100)]
    public string? RazorpayPaymentId { get; set; }

    [MaxLength(100)]
    public string? RazorpayRefundId { get; set; }

    [Required, MaxLength(64)]
    public string PayloadHash { get; set; } = string.Empty;

    [Required, MaxLength(40)]
    public string Status { get; set; } = "Processing";

    [MaxLength(500)]
    public string? ErrorMessage { get; set; }

    public DateTime ReceivedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ProcessedAt { get; set; }
}
