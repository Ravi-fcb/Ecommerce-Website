using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using EcommerceApi.Data;
using EcommerceApi.DTOs.Auth;
using EcommerceApi.DTOs.Categories;
using EcommerceApi.DTOs.Orders;
using EcommerceApi.DTOs.Products;
using EcommerceApi.Interfaces;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace EcommerceApi.Tests;

public class FakeRazorpayGatewayClient : IRazorpayGatewayClient
{
    private int _orderSeq;
    private int _refundSeq;

    public int CreateOrderCallCount => _orderSeq;
    public int CreateRefundCallCount => _refundSeq;
    public ConcurrentQueue<(string PaymentId, long AmountSubunits, string? IdempotencyKey)> RefundCalls { get; } = new();

    public Func<string, long, string?, string?, RazorpayRefundResult>? RefundHandler { get; set; }

    public void Reset()
    {
        Interlocked.Exchange(ref _orderSeq, 0);
        Interlocked.Exchange(ref _refundSeq, 0);
        while (RefundCalls.TryDequeue(out _)) { }
        RefundHandler = null;
    }

    public Task<RazorpayCreateOrderResult> CreateOrderAsync(
        long amountInSubunits,
        string currency,
        string receipt,
        CancellationToken cancellationToken = default)
    {
        var seq = Interlocked.Increment(ref _orderSeq);
        return Task.FromResult(new RazorpayCreateOrderResult(
            GatewayCallOutcome.Succeeded,
            $"order_test_{seq:D6}",
            null));
    }

    public Task<RazorpayRefundResult> CreateRefundAsync(
        string razorpayPaymentId,
        long amountInSubunits,
        string? reason,
        string? idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        var seq = Interlocked.Increment(ref _refundSeq);
        RefundCalls.Enqueue((razorpayPaymentId, amountInSubunits, idempotencyKey));

        if (RefundHandler != null)
        {
            return Task.FromResult(RefundHandler(razorpayPaymentId, amountInSubunits, reason, idempotencyKey));
        }

        return Task.FromResult(new RazorpayRefundResult(
            GatewayCallOutcome.Succeeded,
            $"rfnd_live_{seq:D6}",
            null,
            $"{{\"id\":\"rfnd_live_{seq:D6}\",\"amount\":{amountInSubunits}}}"));
    }
}

public class FakeEmailService : IEmailService
{
    public ConcurrentBag<(string To, string Subject)> SentEmails { get; } = new();

    public Task SendOrderConfirmationAsync(string toEmail, string customerName, OrderDto order)
    {
        SentEmails.Add((toEmail, $"Order Confirmed - {order.OrderNumber}"));
        return Task.CompletedTask;
    }

    public Task SendOrderStatusChangedAsync(string toEmail, string customerName, OrderDto order)
    {
        SentEmails.Add((toEmail, $"Order {order.OrderNumber} Status Update: {order.Status}"));
        return Task.CompletedTask;
    }

    public Task SendLowStockAlertAsync(string productName, string sku, int currentStock)
    {
        SentEmails.Add(("admin@nexcart.com", $"Low Stock: {productName} ({sku})"));
        return Task.CompletedTask;
    }
}

public class TestWebApplicationFactory : WebApplicationFactory<Program>, IDisposable
{
    public const string TestKeyId = "rzp_test_unit_key";
    public const string TestKeySecret = "rzp_test_unit_secret_1234567890";
    public const string TestWebhookSecret = "rzp_webhook_secret_1234567890";
    public const string TestJwtKey = "TEST_ONLY_JWT_SIGNING_KEY_AT_LEAST_32_CHARS_LONG_2026";

    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"nexcart_test_{Guid.NewGuid():N}.db");
    private readonly int _authPermitLimit;
    private readonly int _jwtExpirationMinutes;

    public FakeRazorpayGatewayClient FakeGateway { get; } = new();
    public FakeEmailService FakeEmails { get; } = new();

    public TestWebApplicationFactory(int authPermitLimit = 200, int jwtExpirationMinutes = 30)
    {
        _authPermitLimit = authPermitLimit;
        _jwtExpirationMinutes = jwtExpirationMinutes;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("Database:Provider", "Sqlite");
        builder.UseSetting("ConnectionStrings:SqliteConnection", $"Data Source={_dbPath}");
        builder.UseSetting("Jwt:Key", TestJwtKey);
        builder.UseSetting("Jwt:Issuer", "EcommerceApi");
        builder.UseSetting("Jwt:Audience", "EcommerceFrontend");
        builder.UseSetting("Jwt:ExpirationMinutes", _jwtExpirationMinutes.ToString());
        builder.UseSetting("Jwt:RefreshTokenDays", "7");
        builder.UseSetting("Razorpay:KeyId", TestKeyId);
        builder.UseSetting("Razorpay:KeySecret", TestKeySecret);
        builder.UseSetting("Razorpay:WebhookSecret", TestWebhookSecret);
        builder.UseSetting("Razorpay:AllowMockWhenUnconfigured", "false");
        builder.UseSetting("RateLimiting:AuthPermitLimit", _authPermitLimit.ToString());
        builder.UseSetting("RateLimiting:AuthWindowSeconds", "60");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IRazorpayGatewayClient>();
            services.AddSingleton<IRazorpayGatewayClient>(FakeGateway);

            services.RemoveAll<IEmailService>();
            services.AddSingleton<IEmailService>(FakeEmails);
        });
    }

    public static string ComputeHmacSha256(string payload, string secret)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public static string ComputePaymentSignature(string razorpayOrderId, string razorpayPaymentId) =>
        ComputeHmacSha256($"{razorpayOrderId}|{razorpayPaymentId}", TestKeySecret);

    public static string ComputeWebhookSignature(string rawBody) =>
        ComputeHmacSha256(rawBody, TestWebhookSecret);

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            TryDeleteFile(_dbPath);
            TryDeleteFile(_dbPath + "-wal");
            TryDeleteFile(_dbPath + "-shm");
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch
        {
            // Ignore locked temp cleanup
        }
    }
}

public static class TestApiHelpers
{
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public static HttpClient CreateBearerClient(this TestWebApplicationFactory factory, string token)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            HandleCookies = false
        });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    public static async Task<AuthResponse> RegisterCustomerAsync(
        HttpClient client,
        string? email = null,
        string password = "Password@123",
        string fullName = "Test Customer")
    {
        email ??= $"user_{Guid.NewGuid():N}@nexcart.test";
        var res = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest
        {
            FullName = fullName,
            Email = email,
            PhoneNumber = "+91-9999999999",
            Password = password
        });
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;
    }

    public static async Task<AuthResponse> LoginAdminAsync(HttpClient client)
    {
        var res = await client.PostAsJsonAsync("/api/auth/admin/login", new LoginRequest
        {
            Email = "admin@nexcart.com",
            Password = "Admin@12345"
        });
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;
    }

    public static async Task<Guid> GetFirstCategoryIdAsync(HttpClient client)
    {
        var cats = await client.GetFromJsonAsync<List<CategoryDto>>("/api/categories", JsonOptions);
        return cats!.First().Id;
    }

    public static async Task<ProductDto> CreateProductAsync(
        HttpClient adminClient,
        Guid categoryId,
        decimal price = 1500m,
        int stock = 10,
        string? name = null)
    {
        name ??= $"Test Product {Guid.NewGuid():N}"[..24];
        var res = await adminClient.PostAsJsonAsync("/api/admin/products", new UpsertProductRequest
        {
            CategoryId = categoryId,
            Name = name,
            SKU = $"SKU-{Guid.NewGuid():N}"[..16].ToUpperInvariant(),
            Description = "Automated integration test product.",
            Price = price,
            StockQuantity = stock,
            LowStockThreshold = 2,
            IsActive = true
        });
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<ProductDto>(JsonOptions))!;
    }
}
