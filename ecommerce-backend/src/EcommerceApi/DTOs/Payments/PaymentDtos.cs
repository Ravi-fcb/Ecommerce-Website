using System.ComponentModel.DataAnnotations;

namespace EcommerceApi.DTOs.Payments;

public class CreateRazorpayOrderRequest
{
    [Required]
    public Guid OrderId { get; set; }
}

public class CreateRazorpayOrderResponse
{
    public Guid OrderId { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public string RazorpayOrderId { get; set; } = string.Empty;
    public string KeyId { get; set; } = string.Empty;
    public long AmountInSubunits { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "INR";
    public bool IsMockMode { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string CustomerEmail { get; set; } = string.Empty;
    public string? CustomerPhone { get; set; }
}

public class VerifyRazorpayPaymentRequest
{
    [Required]
    public Guid OrderId { get; set; }

    [Required]
    public string RazorpayOrderId { get; set; } = string.Empty;

    [Required]
    public string RazorpayPaymentId { get; set; } = string.Empty;

    [Required]
    public string RazorpaySignature { get; set; } = string.Empty;
}

public class RecordPaymentFailureRequest
{
    [Required]
    public Guid OrderId { get; set; }

    [MaxLength(100)]
    public string? RazorpayOrderId { get; set; }

    [MaxLength(100)]
    public string? RazorpayPaymentId { get; set; }

    [MaxLength(500)]
    public string? Reason { get; set; }
}

public class SimulateMockPaymentSignatureRequest
{
    [Required]
    public string RazorpayOrderId { get; set; } = string.Empty;
}
