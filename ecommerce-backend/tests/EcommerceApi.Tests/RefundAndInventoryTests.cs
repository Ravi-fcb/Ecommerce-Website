using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using EcommerceApi.Data;
using EcommerceApi.DTOs.Admin;
using EcommerceApi.DTOs.Orders;
using EcommerceApi.DTOs.Payments;
using EcommerceApi.DTOs.Products;
using EcommerceApi.Interfaces;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EcommerceApi.Tests;

public class RefundAndInventoryTests
{
    private static async Task<(HttpClient AdminClient, HttpClient CustClient, ProductDto Product, OrderDto Order)> CreatePaidOrderAsync(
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
        var order = await (await custClient.PostAsJsonAsync("/api/orders/checkout", new CheckoutRequest
        {
            ShippingAddress = new()
            {
                FullName = "Refund Tester",
                Phone = "+91-9222233333",
                AddressLine1 = "77 Brigade Road",
                City = "Bengaluru",
                State = "KA",
                PostalCode = "560001",
                Country = "India"
            }
        })).Content.ReadFromJsonAsync<OrderDto>(TestApiHelpers.JsonOptions);

        var session = await (await custClient.PostAsJsonAsync("/api/payments/razorpay/create-order", new CreateRazorpayOrderRequest
        {
            OrderId = order!.Id
        })).Content.ReadFromJsonAsync<CreateRazorpayOrderResponse>(TestApiHelpers.JsonOptions);

        var rzpPaymentId = $"pay_live_{Guid.NewGuid():N}"[..18];
        var sig = TestWebApplicationFactory.ComputePaymentSignature(session!.RazorpayOrderId, rzpPaymentId);
        var verified = await (await custClient.PostAsJsonAsync("/api/payments/razorpay/verify", new VerifyRazorpayPaymentRequest
        {
            OrderId = order.Id,
            RazorpayOrderId = session.RazorpayOrderId,
            RazorpayPaymentId = rzpPaymentId,
            RazorpaySignature = sig
        })).Content.ReadFromJsonAsync<OrderDto>(TestApiHelpers.JsonOptions);

        return (adminClient, custClient, product, verified!);
    }

    [Fact]
    public async Task PartialRefunds_MultipleAndFull_PreserveHistoryAndRespectInventoryRules()
    {
        using var factory = new TestWebApplicationFactory();
        var (adminClient, _, product, order) = await CreatePaidOrderAsync(factory, stock: 10, price: 1000m, qty: 2);
        var total = order.TotalAmount; // 2360.00 (2000 + 18% GST)

        // 1. First partial refund of 500 (no restock)
        var partial1Res = await adminClient.PostAsJsonAsync($"/api/admin/orders/{order.Id}/refund", new RefundOrderRequest
        {
            Amount = 500m,
            Reason = "Partial item damage discount",
            RestockItems = false,
            IdempotencyKey = "refund-key-1"
        });
        partial1Res.EnsureSuccessStatusCode();
        var afterP1 = (await partial1Res.Content.ReadFromJsonAsync<OrderDto>(TestApiHelpers.JsonOptions))!;
        Assert.Equal("PartialRefund", afterP1.PaymentStatus);
        Assert.Equal("PartialRefund", afterP1.RefundStatus);
        Assert.Equal("Confirmed", afterP1.Status);
        Assert.Equal(500m, afterP1.RefundedAmount);
        Assert.Equal(total - 500m, afterP1.RemainingRefundableAmount);
        Assert.Single(afterP1.Refunds);
        Assert.StartsWith("rfnd_live_", afterP1.Refunds[0].RazorpayRefundId);

        // Inventory must NOT be restored on partial refund without RestockItems
        var prodAfterP1 = await adminClient.GetFromJsonAsync<ProductDto>($"/api/products/{product.Id}", TestApiHelpers.JsonOptions);
        Assert.Equal(8, prodAfterP1!.StockQuantity);

        // 2. Duplicate idempotency key returns idempotently without calling Razorpay again
        var countBeforeReplay = factory.FakeGateway.CreateRefundCallCount;
        var replayRes = await adminClient.PostAsJsonAsync($"/api/admin/orders/{order.Id}/refund", new RefundOrderRequest
        {
            Amount = 500m,
            Reason = "Partial item damage discount",
            RestockItems = false,
            IdempotencyKey = "refund-key-1"
        });
        replayRes.EnsureSuccessStatusCode();
        Assert.Equal(countBeforeReplay, factory.FakeGateway.CreateRefundCallCount);

        // 3. Exceeding remaining refundable amount must fail 400
        var exceedRes = await adminClient.PostAsJsonAsync($"/api/admin/orders/{order.Id}/refund", new RefundOrderRequest
        {
            Amount = total,
            Reason = "Too much"
        });
        Assert.Equal(HttpStatusCode.BadRequest, exceedRes.StatusCode);

        // 4. Second partial refund covering the remaining balance transitions to FullyRefunded
        var partial2Res = await adminClient.PostAsJsonAsync($"/api/admin/orders/{order.Id}/refund", new RefundOrderRequest
        {
            Amount = total - 500m,
            Reason = "Final remaining refund",
            RestockItems = true,
            IdempotencyKey = "refund-key-2"
        });
        partial2Res.EnsureSuccessStatusCode();
        var afterP2 = (await partial2Res.Content.ReadFromJsonAsync<OrderDto>(TestApiHelpers.JsonOptions))!;
        Assert.Equal("Refunded", afterP2.PaymentStatus);
        Assert.Equal("FullyRefunded", afterP2.RefundStatus);
        Assert.Equal("Refunded", afterP2.Status);
        Assert.Equal(total, afterP2.RefundedAmount);
        Assert.Equal(0m, afterP2.RemainingRefundableAmount);
        Assert.Equal(2, afterP2.Refunds.Count);

        // Stock restored once because RestockItems = true
        var prodAfterFull = await adminClient.GetFromJsonAsync<ProductDto>($"/api/products/{product.Id}", TestApiHelpers.JsonOptions);
        Assert.Equal(10, prodAfterFull!.StockQuantity);
        Assert.Equal(0, prodAfterFull.SoldCount);
    }

    [Fact]
    public async Task FailedRefund_And_UncertainTimeoutRefund_HandleStateSafely()
    {
        using var factory = new TestWebApplicationFactory();
        var (adminClient, custClient, product, order) = await CreatePaidOrderAsync(factory, stock: 5, price: 1000m, qty: 1);

        // 1. Gateway rejects refund -> payment/order stay Paid & Confirmed, no fake refund ID
        factory.FakeGateway.RefundHandler = (_, _, _, _) =>
            new RazorpayRefundResult(GatewayCallOutcome.Failed, null, "BAD_REQUEST_ERROR: Refund declined", null);

        var failedCancel = await custClient.PostAsJsonAsync($"/api/orders/{order.Id}/cancel", new CancelOrderRequest
        {
            Reason = "Changed mind"
        });
        Assert.Equal(HttpStatusCode.BadRequest, failedCancel.StatusCode);

        var orderAfterFail = await custClient.GetFromJsonAsync<OrderDto>($"/api/orders/{order.Id}", TestApiHelpers.JsonOptions);
        Assert.Equal("Paid", orderAfterFail!.PaymentStatus);
        Assert.Equal("Confirmed", orderAfterFail.Status);
        Assert.Equal(0m, orderAfterFail.RefundedAmount);
        Assert.Contains(orderAfterFail.Refunds, r => r.Status == "Failed" && r.RazorpayRefundId == null);

        var prodAfterFail = await adminClient.GetFromJsonAsync<ProductDto>($"/api/products/{product.Id}", TestApiHelpers.JsonOptions);
        Assert.Equal(4, prodAfterFail!.StockQuantity);

        // 2. Gateway times out (Uncertain) -> RefundPending, blocks duplicate requests, reconciles via webhook
        factory.FakeGateway.RefundHandler = (_, _, _, _) =>
            new RazorpayRefundResult(GatewayCallOutcome.Uncertain, null, "Gateway timeout", null);

        var timeoutRefund = await adminClient.PostAsJsonAsync($"/api/admin/orders/{order.Id}/refund", new RefundOrderRequest
        {
            Amount = order.TotalAmount,
            Reason = "Admin refund timeout test"
        });
        Assert.Equal(HttpStatusCode.GatewayTimeout, timeoutRefund.StatusCode);

        var pendingOrder = await adminClient.GetFromJsonAsync<OrderDto>($"/api/admin/orders/{order.Id}", TestApiHelpers.JsonOptions);
        Assert.Equal("RefundPending", pendingOrder!.PaymentStatus);
        Assert.Equal("RefundPending", pendingOrder.RefundStatus);

        // Duplicate refund request while RefundPending must be blocked (400)
        factory.FakeGateway.RefundHandler = null;
        var dupWhilePending = await adminClient.PostAsJsonAsync($"/api/admin/orders/{order.Id}/refund", new RefundOrderRequest
        {
            Amount = order.TotalAmount,
            Reason = "Duplicate attempt"
        });
        Assert.Equal(HttpStatusCode.BadRequest, dupWhilePending.StatusCode);

        // Reconcile via refund.processed webhook
        var rzpPaymentId = pendingOrder.Payments[0].RazorpayPaymentId;
        var webhookPayload = JsonSerializer.Serialize(new
        {
            @event = "refund.processed",
            created_at = 1765401000,
            payload = new
            {
                refund = new
                {
                    entity = new
                    {
                        id = "rfnd_wh_reconciled_1",
                        payment_id = rzpPaymentId,
                        amount = (long)Math.Round(order.TotalAmount * 100m)
                    }
                }
            }
        });
        var whReq = new HttpRequestMessage(HttpMethod.Post, "/api/payments/razorpay/webhook")
        {
            Content = new StringContent(webhookPayload, Encoding.UTF8, "application/json")
        };
        whReq.Headers.Add("X-Razorpay-Signature", TestWebApplicationFactory.ComputeWebhookSignature(webhookPayload));
        whReq.Headers.Add("X-Razorpay-Event-Id", "evt_rfnd_reconcile_1");
        var whRes = await factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false }).SendAsync(whReq);
        whRes.EnsureSuccessStatusCode();

        var reconciled = await adminClient.GetFromJsonAsync<OrderDto>($"/api/admin/orders/{order.Id}", TestApiHelpers.JsonOptions);
        Assert.Equal("Refunded", reconciled!.PaymentStatus);
        Assert.Equal("FullyRefunded", reconciled.RefundStatus);
        Assert.Equal("rfnd_wh_reconciled_1", reconciled.Refunds[0].RazorpayRefundId);
    }

    [Fact]
    public async Task CustomerCancellation_PaidOrder_And_UnpaidOrder()
    {
        using var factory = new TestWebApplicationFactory();
        var (adminClient, custClient, product, paidOrder) = await CreatePaidOrderAsync(factory, stock: 5, price: 1000m, qty: 2);

        // Paid order cancellation calls Razorpay refund, stores actual refund ID, restores stock
        var cancelPaidRes = await custClient.PostAsJsonAsync($"/api/orders/{paidOrder.Id}/cancel", new CancelOrderRequest
        {
            Reason = "Ordered wrong size",
            IdempotencyKey = "cust-cancel-1"
        });
        cancelPaidRes.EnsureSuccessStatusCode();
        var cancelledPaid = (await cancelPaidRes.Content.ReadFromJsonAsync<OrderDto>(TestApiHelpers.JsonOptions))!;
        Assert.Equal("Cancelled", cancelledPaid.Status);
        Assert.Equal("Refunded", cancelledPaid.PaymentStatus);
        Assert.Single(cancelledPaid.Refunds);
        Assert.StartsWith("rfnd_live_", cancelledPaid.Refunds[0].RazorpayRefundId);
        Assert.Equal(1, factory.FakeGateway.CreateRefundCallCount);

        var prodAfterCancel = await adminClient.GetFromJsonAsync<ProductDto>($"/api/products/{product.Id}", TestApiHelpers.JsonOptions);
        Assert.Equal(5, prodAfterCancel!.StockQuantity);
        Assert.Equal(0, prodAfterCancel.SoldCount);

        // Unpaid order cancellation marks Cancelled WITHOUT calling Razorpay refund
        await custClient.PostAsJsonAsync("/api/cart/items", new { productId = product.Id, quantity = 1 });
        var unpaidOrder = await (await custClient.PostAsJsonAsync("/api/orders/checkout", new CheckoutRequest
        {
            ShippingAddress = new()
            {
                FullName = "Unpaid Canceller",
                Phone = "+91-9222233333",
                AddressLine1 = "77 Brigade Road",
                City = "Bengaluru",
                State = "KA",
                PostalCode = "560001",
                Country = "India"
            }
        })).Content.ReadFromJsonAsync<OrderDto>(TestApiHelpers.JsonOptions);

        var cancelUnpaidRes = await custClient.PostAsJsonAsync($"/api/orders/{unpaidOrder!.Id}/cancel", new CancelOrderRequest
        {
            Reason = "Never mind"
        });
        cancelUnpaidRes.EnsureSuccessStatusCode();
        var cancelledUnpaid = (await cancelUnpaidRes.Content.ReadFromJsonAsync<OrderDto>(TestApiHelpers.JsonOptions))!;
        Assert.Equal("Cancelled", cancelledUnpaid.Status);
        Assert.Equal("Pending", cancelledUnpaid.PaymentStatus);
        Assert.Empty(cancelledUnpaid.Refunds);
        Assert.Equal(1, factory.FakeGateway.CreateRefundCallCount);
    }

    [Fact]
    public async Task Inventory_ConcurrentPurchases_And_ConcurrentRestoration_PreventOversellAndDoubleRestore()
    {
        using var factory = new TestWebApplicationFactory();
        var anon = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var adminAuth = await TestApiHelpers.LoginAdminAsync(anon);
        var adminClient = factory.CreateBearerClient(adminAuth.Token);
        var catId = await TestApiHelpers.GetFirstCategoryIdAsync(anon);

        // Only 1 unit in stock!
        var product = await TestApiHelpers.CreateProductAsync(adminClient, catId, price: 1500m, stock: 1, name: "Limited Edition GPU");

        var c1 = await TestApiHelpers.RegisterCustomerAsync(anon, "race1@nexcart.test");
        var c2 = await TestApiHelpers.RegisterCustomerAsync(anon, "race2@nexcart.test");
        var client1 = factory.CreateBearerClient(c1.Token);
        var client2 = factory.CreateBearerClient(c2.Token);

        await client1.PostAsJsonAsync("/api/cart/items", new { productId = product.Id, quantity = 1 });
        await client2.PostAsJsonAsync("/api/cart/items", new { productId = product.Id, quantity = 1 });

        var addr = new
        {
            FullName = "Racer",
            Phone = "+91-9000000001",
            AddressLine1 = "1 Race Track",
            City = "Pune",
            State = "MH",
            PostalCode = "411001",
            Country = "India"
        };

        var order1 = await (await client1.PostAsJsonAsync("/api/orders/checkout", new { shippingAddress = addr }))
            .Content.ReadFromJsonAsync<OrderDto>(TestApiHelpers.JsonOptions);
        var order2 = await (await client2.PostAsJsonAsync("/api/orders/checkout", new { shippingAddress = addr }))
            .Content.ReadFromJsonAsync<OrderDto>(TestApiHelpers.JsonOptions);

        var sess1 = await (await client1.PostAsJsonAsync("/api/payments/razorpay/create-order", new CreateRazorpayOrderRequest { OrderId = order1!.Id }))
            .Content.ReadFromJsonAsync<CreateRazorpayOrderResponse>(TestApiHelpers.JsonOptions);
        var sess2 = await (await client2.PostAsJsonAsync("/api/payments/razorpay/create-order", new CreateRazorpayOrderRequest { OrderId = order2!.Id }))
            .Content.ReadFromJsonAsync<CreateRazorpayOrderResponse>(TestApiHelpers.JsonOptions);

        var verifyTask1 = client1.PostAsJsonAsync("/api/payments/razorpay/verify", new VerifyRazorpayPaymentRequest
        {
            OrderId = order1.Id,
            RazorpayOrderId = sess1!.RazorpayOrderId,
            RazorpayPaymentId = "pay_race_1",
            RazorpaySignature = TestWebApplicationFactory.ComputePaymentSignature(sess1.RazorpayOrderId, "pay_race_1")
        });
        var verifyTask2 = client2.PostAsJsonAsync("/api/payments/razorpay/verify", new VerifyRazorpayPaymentRequest
        {
            OrderId = order2.Id,
            RazorpayOrderId = sess2!.RazorpayOrderId,
            RazorpayPaymentId = "pay_race_2",
            RazorpaySignature = TestWebApplicationFactory.ComputePaymentSignature(sess2.RazorpayOrderId, "pay_race_2")
        });

        var responses = await Task.WhenAll(verifyTask1, verifyTask2);
        var successCount = responses.Count(r => r.IsSuccessStatusCode);
        Assert.Equal(1, successCount);

        var prodAfterRace = await adminClient.GetFromJsonAsync<ProductDto>($"/api/products/{product.Id}", TestApiHelpers.JsonOptions);
        Assert.Equal(0, prodAfterRace!.StockQuantity);
        Assert.Equal(1, prodAfterRace.SoldCount);

        // Concurrent cancellation/restoration on the winning order must restore stock at most once
        var winningClient = responses[0].IsSuccessStatusCode ? client1 : client2;
        var winningOrderId = responses[0].IsSuccessStatusCode ? order1.Id : order2.Id;

        var cTask1 = winningClient.PostAsJsonAsync($"/api/orders/{winningOrderId}/cancel", new CancelOrderRequest { Reason = "Cancel A" });
        var cTask2 = winningClient.PostAsJsonAsync($"/api/orders/{winningOrderId}/cancel", new CancelOrderRequest { Reason = "Cancel B" });
        await Task.WhenAll(cTask1, cTask2);

        var prodAfterRestore = await adminClient.GetFromJsonAsync<ProductDto>($"/api/products/{product.Id}", TestApiHelpers.JsonOptions);
        Assert.Equal(1, prodAfterRestore!.StockQuantity);
        Assert.Equal(0, prodAfterRestore.SoldCount);
    }

    [Fact]
    public async Task SqliteMigration_PreservesLegacyEnsureCreatedDatabaseWithoutDataLoss()
    {
        var devDbPath = Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "EcommerceApi", "ecommerce_dev.db");
        var tempDb = Path.Combine(Path.GetTempPath(), $"nexcart_legacy_mig_{Guid.NewGuid():N}.db");

        try
        {
            if (File.Exists(devDbPath))
            {
                File.Copy(devDbPath, tempDb, overwrite: true);
            }
            else
            {
                // Simulate a fresh EnsureCreated database if ecommerce_dev.db is absent
                var opts = new DbContextOptionsBuilder<ApplicationDbContext>()
                    .UseSqlite($"Data Source={tempDb}")
                    .Options;
                await using var legacyCtx = new ApplicationDbContext(opts);
                await legacyCtx.Database.EnsureCreatedAsync();
            }

            int preMigrationOrderCount;
            await using (var conn = new SqliteConnection($"Data Source={tempDb}"))
            {
                await conn.OpenAsync();
                await using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT COUNT(*) FROM Orders;";
                preMigrationOrderCount = Convert.ToInt32(await cmd.ExecuteScalarAsync());
            }

            // Now boot a provider pointing at tempDb -> DbInitializer must run MigrateAsync() without losing rows
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSingleton<Microsoft.Extensions.Hosting.IHostEnvironment>(new FakeHostEnv());
            services.AddSingleton<IConfiguration>(new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Database:Provider"] = "Sqlite",
                    ["ConnectionStrings:SqliteConnection"] = $"Data Source={tempDb}"
                }).Build());
            services.AddDbContext<ApplicationDbContext, SqliteApplicationDbContext>(o => o.UseSqlite($"Data Source={tempDb}"));
            services.AddIdentity<Models.ApplicationUser, Microsoft.AspNetCore.Identity.IdentityRole<Guid>>()
                .AddEntityFrameworkStores<ApplicationDbContext>();
            await using var provider = services.BuildServiceProvider();

            await DbInitializer.SeedAsync(provider);

            using var verifyScope = provider.CreateScope();
            var db = verifyScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var postOrders = await db.Orders.CountAsync();
            Assert.Equal(preMigrationOrderCount, postOrders);

            // Verify new tables & columns exist after migration
            var refundCount = await db.RefundTransactions.CountAsync();
            var webhookCount = await db.WebhookEvents.CountAsync();
            Assert.True(refundCount >= 0 && webhookCount >= 0);
        }
        finally
        {
            if (File.Exists(tempDb)) File.Delete(tempDb);
            if (File.Exists(tempDb + "-wal")) File.Delete(tempDb + "-wal");
            if (File.Exists(tempDb + "-shm")) File.Delete(tempDb + "-shm");
        }
    }

    private sealed class FakeHostEnv : Microsoft.Extensions.Hosting.IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "EcommerceApi.Tests";
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }
}
