using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using EcommerceApi.DTOs.Orders;
using EcommerceApi.DTOs.Payments;
using EcommerceApi.DTOs.Products;
using Microsoft.AspNetCore.Mvc.Testing;

namespace EcommerceApi.Tests;

public class PaymentWebhookTests
{
    private static async Task<(HttpClient AdminClient, HttpClient CustClient, ProductDto Product, OrderDto Order)> SetupOrderAsync(
        TestWebApplicationFactory factory,
        int stock = 10,
        decimal price = 1000m,
        int qty = 2)
    {
        var anon = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var adminAuth = await TestApiHelpers.LoginAdminAsync(anon);
        var adminClient = factory.CreateBearerClient(adminAuth.Token);
        var catId = await TestApiHelpers.GetFirstCategoryIdAsync(anon);
        var product = await TestApiHelpers.CreateProductAsync(adminClient, catId, price, stock);

        var cust = await TestApiHelpers.RegisterCustomerAsync(anon);
        var custClient = factory.CreateBearerClient(cust.Token);
        await custClient.PostAsJsonAsync("/api/cart/items", new { productId = product.Id, quantity = qty });
        var orderRes = await custClient.PostAsJsonAsync("/api/orders/checkout", new CheckoutRequest
        {
            ShippingAddress = new()
            {
                FullName = "Pay Tester",
                Phone = "+91-9111122222",
                AddressLine1 = "50 Park Street",
                City = "Kolkata",
                State = "WB",
                PostalCode = "700016",
                Country = "India"
            }
        });
        orderRes.EnsureSuccessStatusCode();
        var order = (await orderRes.Content.ReadFromJsonAsync<OrderDto>(TestApiHelpers.JsonOptions))!;
        return (adminClient, custClient, product, order);
    }

    [Fact]
    public async Task VerifyPayment_Success_And_DuplicateVerification_AreIdempotent()
    {
        using var factory = new TestWebApplicationFactory();
        var (adminClient, custClient, product, order) = await SetupOrderAsync(factory, stock: 10, qty: 2);

        var sessionRes = await custClient.PostAsJsonAsync("/api/payments/razorpay/create-order", new CreateRazorpayOrderRequest
        {
            OrderId = order.Id
        });
        sessionRes.EnsureSuccessStatusCode();
        var session = (await sessionRes.Content.ReadFromJsonAsync<CreateRazorpayOrderResponse>(TestApiHelpers.JsonOptions))!;
        Assert.False(session.IsMockMode);

        var rzpPaymentId = "pay_live_001";
        var signature = TestWebApplicationFactory.ComputePaymentSignature(session.RazorpayOrderId, rzpPaymentId);

        var verifyRes1 = await custClient.PostAsJsonAsync("/api/payments/razorpay/verify", new VerifyRazorpayPaymentRequest
        {
            OrderId = order.Id,
            RazorpayOrderId = session.RazorpayOrderId,
            RazorpayPaymentId = rzpPaymentId,
            RazorpaySignature = signature
        });
        verifyRes1.EnsureSuccessStatusCode();
        var paidOrder = (await verifyRes1.Content.ReadFromJsonAsync<OrderDto>(TestApiHelpers.JsonOptions))!;
        Assert.Equal("Confirmed", paidOrder.Status);
        Assert.Equal("Paid", paidOrder.PaymentStatus);

        // Duplicate verification must NOT deduct stock twice
        var verifyRes2 = await custClient.PostAsJsonAsync("/api/payments/razorpay/verify", new VerifyRazorpayPaymentRequest
        {
            OrderId = order.Id,
            RazorpayOrderId = session.RazorpayOrderId,
            RazorpayPaymentId = rzpPaymentId,
            RazorpaySignature = signature
        });
        verifyRes2.EnsureSuccessStatusCode();

        var updatedProduct = await adminClient.GetFromJsonAsync<ProductDto>($"/api/products/{product.Id}", TestApiHelpers.JsonOptions);
        Assert.Equal(8, updatedProduct!.StockQuantity);
        Assert.Equal(2, updatedProduct.SoldCount);
    }

    [Fact]
    public async Task VerifyPayment_InvalidSignature_And_RecordFailure_DoNotDeductStock()
    {
        using var factory = new TestWebApplicationFactory();
        var (adminClient, custClient, product, order) = await SetupOrderAsync(factory, stock: 5, qty: 2);

        var session = await (await custClient.PostAsJsonAsync("/api/payments/razorpay/create-order", new CreateRazorpayOrderRequest
        {
            OrderId = order.Id
        })).Content.ReadFromJsonAsync<CreateRazorpayOrderResponse>(TestApiHelpers.JsonOptions);

        var badVerify = await custClient.PostAsJsonAsync("/api/payments/razorpay/verify", new VerifyRazorpayPaymentRequest
        {
            OrderId = order.Id,
            RazorpayOrderId = session!.RazorpayOrderId,
            RazorpayPaymentId = "pay_bad_001",
            RazorpaySignature = "invalid_signature_hex"
        });
        Assert.Equal(HttpStatusCode.BadRequest, badVerify.StatusCode);

        var failRes = await custClient.PostAsJsonAsync("/api/payments/razorpay/failure", new RecordPaymentFailureRequest
        {
            OrderId = order.Id,
            RazorpayOrderId = session.RazorpayOrderId,
            Reason = "Card declined"
        });
        failRes.EnsureSuccessStatusCode();

        var orderAfter = await custClient.GetFromJsonAsync<OrderDto>($"/api/orders/{order.Id}", TestApiHelpers.JsonOptions);
        Assert.Equal("PaymentFailed", orderAfter!.Status);
        Assert.Equal("Failed", orderAfter.PaymentStatus);

        var prodAfter = await adminClient.GetFromJsonAsync<ProductDto>($"/api/products/{product.Id}", TestApiHelpers.JsonOptions);
        Assert.Equal(5, prodAfter!.StockQuantity);
        Assert.Equal(0, prodAfter.SoldCount);
    }

    [Fact]
    public async Task Webhook_ValidatesSignature_DeduplicatesEvents_And_IgnoresStaleFailure()
    {
        using var factory = new TestWebApplicationFactory();
        var (adminClient, custClient, product, order) = await SetupOrderAsync(factory, stock: 6, qty: 2);

        var session = await (await custClient.PostAsJsonAsync("/api/payments/razorpay/create-order", new CreateRazorpayOrderRequest
        {
            OrderId = order.Id
        })).Content.ReadFromJsonAsync<CreateRazorpayOrderResponse>(TestApiHelpers.JsonOptions);

        var webhookClient = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        var capturedPayload = JsonSerializer.Serialize(new
        {
            @event = "payment.captured",
            created_at = 1765400000,
            payload = new
            {
                payment = new
                {
                    entity = new
                    {
                        id = "pay_wh_001",
                        order_id = session!.RazorpayOrderId
                    }
                }
            }
        });

        // 1. Invalid webhook signature -> 401
        var badReq = new HttpRequestMessage(HttpMethod.Post, "/api/payments/razorpay/webhook")
        {
            Content = new StringContent(capturedPayload, Encoding.UTF8, "application/json")
        };
        badReq.Headers.Add("X-Razorpay-Signature", "tampered");
        badReq.Headers.Add("X-Razorpay-Event-Id", "evt_bad_1");
        var badRes = await webhookClient.SendAsync(badReq);
        Assert.Equal(HttpStatusCode.Unauthorized, badRes.StatusCode);

        // 2. Valid captured webhook -> Paid + Confirmed + stock deducted once
        var validSig = TestWebApplicationFactory.ComputeWebhookSignature(capturedPayload);
        for (int i = 0; i < 2; i++)
        {
            var req = new HttpRequestMessage(HttpMethod.Post, "/api/payments/razorpay/webhook")
            {
                Content = new StringContent(capturedPayload, Encoding.UTF8, "application/json")
            };
            req.Headers.Add("X-Razorpay-Signature", validSig);
            req.Headers.Add("X-Razorpay-Event-Id", "evt_capture_1");
            var res = await webhookClient.SendAsync(req);
            res.EnsureSuccessStatusCode();
        }

        var prodAfterCapture = await adminClient.GetFromJsonAsync<ProductDto>($"/api/products/{product.Id}", TestApiHelpers.JsonOptions);
        Assert.Equal(4, prodAfterCapture!.StockQuantity);
        Assert.Equal(2, prodAfterCapture.SoldCount);

        // 3. Stale out-of-order payment.failed webhook must NOT overwrite Paid state
        var failedPayload = JsonSerializer.Serialize(new
        {
            @event = "payment.failed",
            created_at = 1765399900,
            payload = new
            {
                payment = new
                {
                    entity = new
                    {
                        id = "pay_wh_001",
                        order_id = session.RazorpayOrderId,
                        error_description = "Late stale failure"
                    }
                }
            }
        });
        var failedReq = new HttpRequestMessage(HttpMethod.Post, "/api/payments/razorpay/webhook")
        {
            Content = new StringContent(failedPayload, Encoding.UTF8, "application/json")
        };
        failedReq.Headers.Add("X-Razorpay-Signature", TestWebApplicationFactory.ComputeWebhookSignature(failedPayload));
        failedReq.Headers.Add("X-Razorpay-Event-Id", "evt_stale_fail_1");
        var failedRes = await webhookClient.SendAsync(failedReq);
        failedRes.EnsureSuccessStatusCode();

        var orderAfterStale = await custClient.GetFromJsonAsync<OrderDto>($"/api/orders/{order.Id}", TestApiHelpers.JsonOptions);
        Assert.Equal("Paid", orderAfterStale!.PaymentStatus);
        Assert.Equal("Confirmed", orderAfterStale.Status);
    }
}
