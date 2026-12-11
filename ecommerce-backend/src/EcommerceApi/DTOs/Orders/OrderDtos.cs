using System.ComponentModel.DataAnnotations;
using EcommerceApi.DTOs.Addresses;
using EcommerceApi.Models;

namespace EcommerceApi.DTOs.Orders;

public class CheckoutRequest
{
    public Guid? AddressId { get; set; }
    public UpsertAddressRequest? ShippingAddress { get; set; }

    [MaxLength(50)]
    public string? CouponCode { get; set; }

    [MaxLength(500)]
    public string? Notes { get; set; }
}

public class OrderDto
{
    public Guid Id { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public Guid UserId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string CustomerEmail { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string PaymentStatus { get; set; } = string.Empty;
    public decimal Subtotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal ShippingCharge { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal RefundedAmount { get; set; }
    public decimal RemainingRefundableAmount { get; set; }
    public string RefundStatus { get; set; } = "None";
    public string? CouponCode { get; set; }
    public AddressDto ShippingAddress { get; set; } = null!;
    public string? TrackingNumber { get; set; }
    public string? Carrier { get; set; }
    public string? Notes { get; set; }
    public string? CancellationReason { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public List<OrderItemDto> Items { get; set; } = new();
    public List<PaymentSummaryDto> Payments { get; set; } = new();
    public List<RefundTransactionDto> Refunds { get; set; } = new();
}

public class OrderItemDto
{
    public Guid Id { get; set; }
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string ProductSku { get; set; } = string.Empty;
    public string? ProductImageUrl { get; set; }
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public decimal LineTotal { get; set; }
}

public class PaymentSummaryDto
{
    public Guid Id { get; set; }
    public string Gateway { get; set; } = string.Empty;
    public string? RazorpayOrderId { get; set; }
    public string? RazorpayPaymentId { get; set; }
    public decimal Amount { get; set; }
    public decimal OriginalAmount { get; set; }
    public string Currency { get; set; } = "INR";
    public string Status { get; set; } = string.Empty;
    public string? FailureReason { get; set; }
    public string? RefundId { get; set; }
    public decimal? RefundAmount { get; set; }
    public decimal RefundedAmount { get; set; }
    public decimal RemainingRefundableAmount { get; set; }
    public string RefundStatus { get; set; } = "None";
    public bool IsMock { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? PaidAt { get; set; }
    public DateTime? RefundedAt { get; set; }
}

public class RefundTransactionDto
{
    public Guid Id { get; set; }
    public Guid PaymentId { get; set; }
    public string? RazorpayRefundId { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "INR";
    public string Status { get; set; } = string.Empty;
    public string? Reason { get; set; }
    public string? FailureReason { get; set; }
    public bool IsMock { get; set; }
    public bool Restocked { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ProcessedAt { get; set; }
}

public class CancelOrderRequest
{
    [MaxLength(500)]
    public string? Reason { get; set; }

    [MaxLength(120)]
    public string? IdempotencyKey { get; set; }
}

public class UpdateOrderStatusRequest
{
    [Required]
    public OrderStatus Status { get; set; }

    [MaxLength(100)]
    public string? TrackingNumber { get; set; }

    [MaxLength(100)]
    public string? Carrier { get; set; }
}

public class OrderQueryParams
{
    public string? Search { get; set; }
    public OrderStatus? Status { get; set; }
    public OrderPaymentStatus? PaymentStatus { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
