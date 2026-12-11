namespace EcommerceApi.Interfaces;

public enum GatewayCallOutcome
{
    Succeeded = 0,
    Failed = 1,
    Uncertain = 2
}

public record RazorpayCreateOrderResult(
    GatewayCallOutcome Outcome,
    string? RazorpayOrderId,
    string? ErrorMessage);

public record RazorpayRefundResult(
    GatewayCallOutcome Outcome,
    string? RazorpayRefundId,
    string? ErrorMessage,
    string? RawPayloadJson);

public interface IRazorpayGatewayClient
{
    Task<RazorpayCreateOrderResult> CreateOrderAsync(
        long amountInSubunits,
        string currency,
        string receipt,
        CancellationToken cancellationToken = default);

    Task<RazorpayRefundResult> CreateRefundAsync(
        string razorpayPaymentId,
        long amountInSubunits,
        string? reason,
        string? idempotencyKey,
        CancellationToken cancellationToken = default);
}
