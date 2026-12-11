using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using EcommerceApi.Configuration;
using EcommerceApi.Interfaces;
using Microsoft.Extensions.Options;

namespace EcommerceApi.Services;

public class RazorpayGatewayClient : IRazorpayGatewayClient
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly RazorpaySettings _settings;
    private readonly ILogger<RazorpayGatewayClient> _logger;

    public RazorpayGatewayClient(
        IHttpClientFactory httpClientFactory,
        IOptions<RazorpaySettings> settings,
        ILogger<RazorpayGatewayClient> logger)
    {
        _httpClientFactory = httpClientFactory;
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task<RazorpayCreateOrderResult> CreateOrderAsync(
        long amountInSubunits,
        string currency,
        string receipt,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var client = CreateAuthorizedClient();
            var body = JsonSerializer.Serialize(new
            {
                amount = amountInSubunits,
                currency,
                receipt
            });

            using var response = await client.PostAsync(
                "https://api.razorpay.com/v1/orders",
                new StringContent(body, Encoding.UTF8, "application/json"),
                cancellationToken);

            var responseText = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var safeError = ExtractSafeGatewayError(responseText, $"HTTP {(int)response.StatusCode}");
                _logger.LogError(
                    "Razorpay order creation failed with status {StatusCode}: {Error}",
                    (int)response.StatusCode,
                    safeError);

                var outcome = (int)response.StatusCode >= 500
                    ? GatewayCallOutcome.Uncertain
                    : GatewayCallOutcome.Failed;
                return new RazorpayCreateOrderResult(outcome, null, safeError);
            }

            using var doc = JsonDocument.Parse(responseText);
            var id = doc.RootElement.TryGetProperty("id", out var idProp) ? idProp.GetString() : null;
            if (string.IsNullOrWhiteSpace(id))
            {
                return new RazorpayCreateOrderResult(
                    GatewayCallOutcome.Uncertain,
                    null,
                    "Razorpay returned an empty order ID.");
            }

            return new RazorpayCreateOrderResult(GatewayCallOutcome.Succeeded, id, null);
        }
        catch (TaskCanceledException ex)
        {
            _logger.LogWarning(ex, "Razorpay order creation timed out for receipt {Receipt}", receipt);
            return new RazorpayCreateOrderResult(
                GatewayCallOutcome.Uncertain,
                null,
                "Payment gateway request timed out.");
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Network error calling Razorpay order creation for receipt {Receipt}", receipt);
            return new RazorpayCreateOrderResult(
                GatewayCallOutcome.Uncertain,
                null,
                "Network error communicating with payment gateway.");
        }
    }

    public async Task<RazorpayRefundResult> CreateRefundAsync(
        string razorpayPaymentId,
        long amountInSubunits,
        string? reason,
        string? idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var client = CreateAuthorizedClient();
            using var requestMessage = new HttpRequestMessage(
                HttpMethod.Post,
                $"https://api.razorpay.com/v1/payments/{Uri.EscapeDataString(razorpayPaymentId)}/refund");

            if (!string.IsNullOrWhiteSpace(idempotencyKey))
            {
                requestMessage.Headers.TryAddWithoutValidation("X-Razorpay-Idempotency", idempotencyKey);
            }

            var payload = new
            {
                amount = amountInSubunits,
                notes = string.IsNullOrWhiteSpace(reason) ? null : new { reason }
            };
            requestMessage.Content = new StringContent(
                JsonSerializer.Serialize(payload),
                Encoding.UTF8,
                "application/json");

            using var response = await client.SendAsync(requestMessage, cancellationToken);
            var responseText = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var safeError = ExtractSafeGatewayError(responseText, $"HTTP {(int)response.StatusCode}");
                _logger.LogError(
                    "Razorpay refund failed for payment {PaymentId} with status {StatusCode}: {Error}",
                    razorpayPaymentId,
                    (int)response.StatusCode,
                    safeError);

                var outcome = response.StatusCode == HttpStatusCode.RequestTimeout ||
                              response.StatusCode == HttpStatusCode.TooManyRequests ||
                              (int)response.StatusCode >= 500
                    ? GatewayCallOutcome.Uncertain
                    : GatewayCallOutcome.Failed;

                return new RazorpayRefundResult(outcome, null, safeError, null);
            }

            using var doc = JsonDocument.Parse(responseText);
            var refundId = doc.RootElement.TryGetProperty("id", out var idProp) ? idProp.GetString() : null;
            if (string.IsNullOrWhiteSpace(refundId))
            {
                _logger.LogError("Razorpay refund response missing refund ID for payment {PaymentId}", razorpayPaymentId);
                return new RazorpayRefundResult(
                    GatewayCallOutcome.Uncertain,
                    null,
                    "Razorpay refund response did not contain a refund ID.",
                    null);
            }

            return new RazorpayRefundResult(GatewayCallOutcome.Succeeded, refundId, null, responseText);
        }
        catch (TaskCanceledException ex)
        {
            _logger.LogWarning(ex, "Razorpay refund timed out for payment {PaymentId}", razorpayPaymentId);
            return new RazorpayRefundResult(
                GatewayCallOutcome.Uncertain,
                null,
                "Refund request timed out at payment gateway. Status pending reconciliation.",
                null);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Network error calling Razorpay refund for payment {PaymentId}", razorpayPaymentId);
            return new RazorpayRefundResult(
                GatewayCallOutcome.Uncertain,
                null,
                "Network error communicating with payment gateway during refund.",
                null);
        }
    }

    private HttpClient CreateAuthorizedClient()
    {
        var client = _httpClientFactory.CreateClient("Razorpay");
        client.Timeout = TimeSpan.FromSeconds(20);
        var authToken = Convert.ToBase64String(Encoding.ASCII.GetBytes($"{_settings.KeyId}:{_settings.KeySecret}"));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", authToken);
        return client;
    }

    private static string ExtractSafeGatewayError(string responseText, string fallback)
    {
        if (string.IsNullOrWhiteSpace(responseText))
            return fallback;

        try
        {
            using var doc = JsonDocument.Parse(responseText);
            if (doc.RootElement.TryGetProperty("error", out var err))
            {
                var description = err.TryGetProperty("description", out var descProp) ? descProp.GetString() : null;
                var code = err.TryGetProperty("code", out var codeProp) ? codeProp.GetString() : null;
                if (!string.IsNullOrWhiteSpace(description))
                    return string.IsNullOrWhiteSpace(code) ? description : $"{code}: {description}";
            }
        }
        catch
        {
            // Ignore unparseable body
        }

        return fallback;
    }
}
