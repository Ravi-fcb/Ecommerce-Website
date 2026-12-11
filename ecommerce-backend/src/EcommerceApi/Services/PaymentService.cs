using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EcommerceApi.Configuration;
using EcommerceApi.Data;
using EcommerceApi.DTOs.Admin;
using EcommerceApi.DTOs.Orders;
using EcommerceApi.DTOs.Payments;
using EcommerceApi.Interfaces;
using EcommerceApi.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EcommerceApi.Services;

public class PaymentService : IPaymentService
{
    private readonly ApplicationDbContext _db;
    private readonly RazorpaySettings _settings;
    private readonly IRazorpayGatewayClient _gatewayClient;
    private readonly IEmailService _emailService;
    private readonly IHostEnvironment _env;
    private readonly ILogger<PaymentService> _logger;

    public PaymentService(
        ApplicationDbContext db,
        IOptions<RazorpaySettings> settings,
        IRazorpayGatewayClient gatewayClient,
        IEmailService emailService,
        IHostEnvironment env,
        ILogger<PaymentService> logger)
    {
        _db = db;
        _settings = settings.Value;
        _gatewayClient = gatewayClient;
        _emailService = emailService;
        _env = env;
        _logger = logger;
    }

    private bool IsLiveRazorpayConfigured =>
        !string.IsNullOrWhiteSpace(_settings.KeyId) &&
        !string.IsNullOrWhiteSpace(_settings.KeySecret) &&
        !_settings.KeyId.Contains("placeholder", StringComparison.OrdinalIgnoreCase) &&
        !_settings.KeySecret.Contains("placeholder", StringComparison.OrdinalIgnoreCase) &&
        !_settings.KeyId.Contains("your_key", StringComparison.OrdinalIgnoreCase) &&
        !_settings.KeySecret.Contains("your_razorpay", StringComparison.OrdinalIgnoreCase);

    private bool IsMockAllowed => _env.IsDevelopment() && _settings.AllowMockWhenUnconfigured;

    public async Task<CreateRazorpayOrderResponse> CreateRazorpayOrderAsync(Guid userId, Guid orderId)
    {
        var order = await _db.Orders
            .Include(o => o.User)
            .Include(o => o.Items)
            .ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(o => o.Id == orderId && o.UserId == userId)
            ?? throw new KeyNotFoundException("Order not found.");

        if (order.PaymentStatus is OrderPaymentStatus.Paid or OrderPaymentStatus.PartialRefund or OrderPaymentStatus.Refunded or OrderPaymentStatus.RefundPending)
            throw new InvalidOperationException("This order has already been paid.");

        if (order.Status is OrderStatus.Cancelled or OrderStatus.Refunded)
            throw new InvalidOperationException("Cannot initiate payment for a cancelled or refunded order.");

        foreach (var item in order.Items)
        {
            if (!item.Product.IsActive)
                throw new InvalidOperationException($"Product '{item.ProductName}' is no longer available.");
            if (item.Product.StockQuantity < item.Quantity)
                throw new InvalidOperationException($"Insufficient stock for '{item.ProductName}'. Available: {item.Product.StockQuantity}.");
        }

        // Amount is always computed from server-stored order total (never client input)
        var amountInSubunits = (long)Math.Round(order.TotalAmount * 100m, MidpointRounding.AwayFromZero);
        string razorpayOrderId;
        bool isMockMode = false;

        if (IsLiveRazorpayConfigured)
        {
            var result = await _gatewayClient.CreateOrderAsync(amountInSubunits, _settings.Currency, order.OrderNumber);
            if (result.Outcome == GatewayCallOutcome.Uncertain)
                throw new TimeoutException(result.ErrorMessage ?? "Payment gateway timed out while creating order.");
            if (result.Outcome != GatewayCallOutcome.Succeeded || string.IsNullOrWhiteSpace(result.RazorpayOrderId))
                throw new InvalidOperationException(result.ErrorMessage ?? "Failed to create payment order with Razorpay.");

            razorpayOrderId = result.RazorpayOrderId;
        }
        else if (IsMockAllowed)
        {
            isMockMode = true;
            razorpayOrderId = $"order_mock_{Guid.NewGuid():N}"[..24];
            _logger.LogInformation("Razorpay keys not configured in Development; created test simulation order {RazorpayOrderId}", razorpayOrderId);
        }
        else
        {
            throw new InvalidOperationException("Razorpay credentials are not configured.");
        }

        var payment = new Payment
        {
            Id = Guid.NewGuid(),
            OrderId = order.Id,
            UserId = userId,
            Gateway = "Razorpay",
            RazorpayOrderId = razorpayOrderId,
            Amount = order.TotalAmount,
            Currency = _settings.Currency,
            Status = PaymentRecordStatus.Created,
            IsMock = isMockMode,
            CreatedAt = DateTime.UtcNow
        };

        _db.Payments.Add(payment);
        await _db.SaveChangesAsync();

        return new CreateRazorpayOrderResponse
        {
            OrderId = order.Id,
            OrderNumber = order.OrderNumber,
            RazorpayOrderId = razorpayOrderId,
            KeyId = IsLiveRazorpayConfigured ? _settings.KeyId : "rzp_test_simulation",
            AmountInSubunits = amountInSubunits,
            Amount = order.TotalAmount,
            Currency = _settings.Currency,
            IsMockMode = isMockMode,
            CustomerName = order.User.FullName,
            CustomerEmail = order.User.Email ?? string.Empty,
            CustomerPhone = order.User.PhoneNumber
        };
    }

    public async Task<OrderDto> VerifyPaymentAsync(Guid userId, VerifyRazorpayPaymentRequest request)
    {
        var order = await _db.Orders
            .Include(o => o.User)
            .Include(o => o.Items)
            .Include(o => o.Payments)
            .Include(o => o.RefundTransactions)
            .FirstOrDefaultAsync(o => o.Id == request.OrderId && o.UserId == userId)
            ?? throw new KeyNotFoundException("Order not found.");

        if (order.PaymentStatus is OrderPaymentStatus.Paid or OrderPaymentStatus.PartialRefund or OrderPaymentStatus.Refunded
            && order.InventoryDeducted)
        {
            return OrderService.MapOrder(order);
        }

        if (order.Status is OrderStatus.Cancelled or OrderStatus.Refunded)
            throw new InvalidOperationException("Cannot verify payment for a cancelled or refunded order.");

        var payment = order.Payments.FirstOrDefault(p => p.RazorpayOrderId == request.RazorpayOrderId)
            ?? throw new KeyNotFoundException("Matching payment session not found for this order.");

        if (payment.IsMock && !IsMockAllowed)
            throw new InvalidOperationException("Mock payment verification is disabled outside development.");

        var signingSecret = payment.IsMock ? GetMockSigningSecret() : GetLiveSigningSecret();
        var expectedSignature = ComputeHmacSha256(
            $"{request.RazorpayOrderId}|{request.RazorpayPaymentId}",
            signingSecret);

        if (!ConstantTimeEquals(expectedSignature, request.RazorpaySignature))
        {
            if (order.PaymentStatus is not (OrderPaymentStatus.Paid or OrderPaymentStatus.PartialRefund or OrderPaymentStatus.Refunded))
            {
                payment.Status = PaymentRecordStatus.Failed;
                payment.FailureReason = "Invalid Razorpay signature verification.";
                order.PaymentStatus = OrderPaymentStatus.Failed;
                order.Status = OrderStatus.PaymentFailed;
                order.UpdatedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync();
            }
            throw new InvalidOperationException("Payment signature verification failed.");
        }

        return await FinalizeCapturedPaymentAsync(order.Id, payment.Id, request.RazorpayPaymentId, request.RazorpaySignature, null);
    }

    public async Task RecordPaymentFailureAsync(Guid userId, RecordPaymentFailureRequest request)
    {
        var order = await _db.Orders
            .Include(o => o.Payments)
            .FirstOrDefaultAsync(o => o.Id == request.OrderId && o.UserId == userId)
            ?? throw new KeyNotFoundException("Order not found.");

        if (order.PaymentStatus is OrderPaymentStatus.Paid or OrderPaymentStatus.PartialRefund or OrderPaymentStatus.Refunded or OrderPaymentStatus.RefundPending)
            return;

        if (order.Status is OrderStatus.Confirmed or OrderStatus.Processing or OrderStatus.Shipped or OrderStatus.Delivered or OrderStatus.Cancelled or OrderStatus.Refunded)
            return;

        var payment = !string.IsNullOrWhiteSpace(request.RazorpayOrderId)
            ? order.Payments.FirstOrDefault(p => p.RazorpayOrderId == request.RazorpayOrderId)
            : order.Payments.OrderByDescending(p => p.CreatedAt).FirstOrDefault();

        if (payment != null && payment.Status is not (PaymentRecordStatus.Captured or PaymentRecordStatus.PartialRefund or PaymentRecordStatus.Refunded))
        {
            payment.Status = PaymentRecordStatus.Failed;
            payment.RazorpayPaymentId = request.RazorpayPaymentId;
            payment.FailureReason = request.Reason?.Trim() ?? "Payment cancelled or failed at gateway.";
        }

        order.PaymentStatus = OrderPaymentStatus.Failed;
        order.Status = OrderStatus.PaymentFailed;
        order.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
    }

    public async Task HandleWebhookAsync(string rawBody, string signatureHeader, string? webhookEventId = null)
    {
        if (string.IsNullOrWhiteSpace(rawBody))
            throw new ArgumentException("Webhook payload is required.");

        var webhookSecret = ResolveWebhookSecret();
        var expectedSignature = ComputeHmacSha256(rawBody, webhookSecret);
        if (!ConstantTimeEquals(expectedSignature, signatureHeader))
        {
            _logger.LogWarning("Rejected Razorpay webhook due to invalid signature.");
            throw new UnauthorizedAccessException("Invalid Razorpay webhook signature.");
        }

        using var doc = JsonDocument.Parse(rawBody);
        var root = doc.RootElement;
        var eventType = root.TryGetProperty("event", out var evProp) ? evProp.GetString() : null;
        if (string.IsNullOrWhiteSpace(eventType))
            return;

        var (razorpayOrderId, razorpayPaymentId, razorpayRefundId, amountSubunits, errorDesc) = ExtractWebhookFields(root, eventType);

        var payloadHash = ComputeSha256Hex(rawBody);
        var effectiveEventId = !string.IsNullOrWhiteSpace(webhookEventId)
            ? webhookEventId.Trim()
            : BuildDeterministicEventId(root, eventType, razorpayOrderId, razorpayPaymentId, razorpayRefundId, payloadHash);

        // Deduplicate event IDs safely
        var existingEvent = await _db.WebhookEvents.FirstOrDefaultAsync(e => e.EventId == effectiveEventId);
        if (existingEvent != null && existingEvent.Status is "Processed" or "Ignored")
        {
            _logger.LogInformation("Duplicate Razorpay webhook event {EventId} ({EventType}) ignored.", effectiveEventId, eventType);
            return;
        }

        var webhookRecord = existingEvent ?? new WebhookEvent
        {
            Id = Guid.NewGuid(),
            EventId = effectiveEventId,
            EventType = eventType,
            RazorpayOrderId = razorpayOrderId,
            RazorpayPaymentId = razorpayPaymentId,
            RazorpayRefundId = razorpayRefundId,
            PayloadHash = payloadHash,
            Status = "Processing",
            ReceivedAt = DateTime.UtcNow
        };

        if (existingEvent == null)
        {
            _db.WebhookEvents.Add(webhookRecord);
            try
            {
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                _db.Entry(webhookRecord).State = EntityState.Detached;
                var concurrent = await _db.WebhookEvents.AsNoTracking().FirstOrDefaultAsync(e => e.EventId == effectiveEventId);
                if (concurrent != null && concurrent.Status is "Processed" or "Ignored")
                {
                    return;
                }
                throw;
            }
        }

        try
        {
            switch (eventType)
            {
                case "payment.captured":
                case "order.paid":
                    await HandlePaymentCapturedWebhookAsync(webhookRecord, razorpayOrderId, razorpayPaymentId, signatureHeader, rawBody);
                    break;

                case "payment.failed":
                    await HandlePaymentFailedWebhookAsync(webhookRecord, razorpayOrderId, razorpayPaymentId, errorDesc, rawBody);
                    break;

                case "refund.processed":
                    await HandleRefundProcessedWebhookAsync(webhookRecord, razorpayPaymentId, razorpayRefundId, amountSubunits, rawBody);
                    break;

                case "refund.failed":
                    await HandleRefundFailedWebhookAsync(webhookRecord, razorpayPaymentId, razorpayRefundId, errorDesc);
                    break;

                default:
                    webhookRecord.Status = "Ignored";
                    webhookRecord.ProcessedAt = DateTime.UtcNow;
                    await _db.SaveChangesAsync();
                    break;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing Razorpay webhook event {EventId} ({EventType})", effectiveEventId, eventType);
            webhookRecord.Status = "Failed";
            webhookRecord.ErrorMessage = ex.Message.Length > 480 ? ex.Message[..480] : ex.Message;
            webhookRecord.ProcessedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            throw;
        }
    }

    public async Task<OrderDto> RefundOrderAsync(Guid orderId, RefundOrderRequest request)
    {
        return await ExecuteRefundAsync(
            orderId: orderId,
            requestedAmount: request.Amount,
            reason: request.Reason,
            restockItems: request.RestockItems,
            isCustomerCancellation: false,
            userIdFilter: null,
            idempotencyKey: request.IdempotencyKey);
    }

    public async Task<OrderDto> ProcessCancellationRefundAsync(Guid userId, Guid orderId, string? reason, string? idempotencyKey)
    {
        return await ExecuteRefundAsync(
            orderId: orderId,
            requestedAmount: null,
            reason: reason,
            restockItems: true,
            isCustomerCancellation: true,
            userIdFilter: userId,
            idempotencyKey: idempotencyKey);
    }

    public string GenerateMockSignature(string razorpayOrderId, string razorpayPaymentId)
    {
        if (!IsMockAllowed)
            throw new InvalidOperationException("Mock signature generation is only available in development.");

        return ComputeHmacSha256($"{razorpayOrderId}|{razorpayPaymentId}", GetMockSigningSecret());
    }

    private async Task<OrderDto> ExecuteRefundAsync(
        Guid orderId,
        decimal? requestedAmount,
        string? reason,
        bool restockItems,
        bool isCustomerCancellation,
        Guid? userIdFilter,
        string? idempotencyKey)
    {
        var normalizedKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();
        var cleanReason = string.IsNullOrWhiteSpace(reason)
            ? (isCustomerCancellation ? "Cancelled by customer" : "Refunded by administrator")
            : reason.Trim();

        Guid paymentId;
        string? razorpayPaymentId;
        decimal amountToRefund;
        bool isMockPayment;
        Guid refundTxId;

        // Phase 1: Validate and reserve the refund transaction atomically inside DB transaction
        await using (var reserveTx = await _db.Database.BeginTransactionAsync())
        {
            var orderQuery = _db.Orders
                .Include(o => o.User)
                .Include(o => o.Items)
                .Include(o => o.Payments)
                .Include(o => o.RefundTransactions)
                .AsQueryable();

            if (userIdFilter.HasValue)
                orderQuery = orderQuery.Where(o => o.UserId == userIdFilter.Value);

            var order = await orderQuery.FirstOrDefaultAsync(o => o.Id == orderId)
                ?? throw new KeyNotFoundException("Order not found.");

            if (normalizedKey != null)
            {
                var existingByKey = order.RefundTransactions.FirstOrDefault(r => r.IdempotencyKey == normalizedKey);
                if (existingByKey != null)
                {
                    if (existingByKey.Status == RefundTransactionStatus.Processed)
                    {
                        await reserveTx.CommitAsync();
                        return OrderService.MapOrder(order);
                    }
                    if (existingByKey.Status is RefundTransactionStatus.Pending or RefundTransactionStatus.Uncertain)
                    {
                        throw new InvalidOperationException("A refund with this idempotency key is already pending gateway confirmation.");
                    }
                    throw new InvalidOperationException("A previous refund attempt with this idempotency key failed. Please submit a new request.");
                }
            }

            if (isCustomerCancellation &&
                order.Status is not (OrderStatus.Confirmed or OrderStatus.Processing))
            {
                throw new InvalidOperationException($"Orders with status '{order.Status}' cannot be cancelled.");
            }

            if (order.PaymentStatus == OrderPaymentStatus.RefundPending ||
                order.RefundTransactions.Any(r => r.Status is RefundTransactionStatus.Pending or RefundTransactionStatus.Uncertain))
            {
                throw new InvalidOperationException("A refund is already in progress or awaiting gateway confirmation for this order.");
            }

            if (order.PaymentStatus is not (OrderPaymentStatus.Paid or OrderPaymentStatus.PartialRefund))
            {
                throw new InvalidOperationException("Only paid or partially refunded orders can be refunded.");
            }

            var payment = order.Payments
                .OrderByDescending(p => p.PaidAt ?? p.CreatedAt)
                .FirstOrDefault(p => p.Status is PaymentRecordStatus.Captured or PaymentRecordStatus.PartialRefund)
                ?? throw new InvalidOperationException("No captured payment record found for this order.");

            var remainingRefundable = Math.Round(payment.Amount - payment.RefundedAmount, 2);
            if (remainingRefundable <= 0)
            {
                throw new InvalidOperationException("This payment has already been fully refunded.");
            }

            amountToRefund = isCustomerCancellation
                ? remainingRefundable
                : Math.Round(requestedAmount ?? remainingRefundable, 2, MidpointRounding.AwayFromZero);

            if (amountToRefund <= 0 || amountToRefund > remainingRefundable)
            {
                throw new ArgumentException($"Refund amount must be between 0.01 and {remainingRefundable:N2}.");
            }

            isMockPayment = payment.IsMock ||
                            (payment.RazorpayPaymentId?.StartsWith("pay_mock_", StringComparison.Ordinal) == true);

            if (isMockPayment && !IsMockAllowed)
            {
                throw new InvalidOperationException("Mock payments cannot be refunded outside development mode.");
            }

            if (!isMockPayment)
            {
                if (!IsLiveRazorpayConfigured)
                    throw new InvalidOperationException("Razorpay credentials are not configured.");
                if (string.IsNullOrWhiteSpace(payment.RazorpayPaymentId))
                    throw new InvalidOperationException("Gateway payment ID is missing for this captured payment.");
            }

            paymentId = payment.Id;
            razorpayPaymentId = payment.RazorpayPaymentId;

            var refundTx = new RefundTransaction
            {
                Id = Guid.NewGuid(),
                PaymentId = payment.Id,
                OrderId = order.Id,
                Amount = amountToRefund,
                Currency = payment.Currency,
                Status = RefundTransactionStatus.Pending,
                Reason = cleanReason,
                IdempotencyKey = normalizedKey,
                IsMock = isMockPayment,
                Restocked = false,
                CreatedAt = DateTime.UtcNow
            };

            refundTxId = refundTx.Id;
            _db.RefundTransactions.Add(refundTx);
            await _db.SaveChangesAsync();
            await reserveTx.CommitAsync();
        }

        // Phase 2: Call Razorpay gateway outside database lock
        RazorpayRefundResult gatewayResult;
        if (isMockPayment)
        {
            gatewayResult = new RazorpayRefundResult(
                GatewayCallOutcome.Succeeded,
                $"rfnd_mock_{Guid.NewGuid():N}"[..20],
                null,
                "{\"mock\":true}");
        }
        else
        {
            var subunits = (long)Math.Round(amountToRefund * 100m, MidpointRounding.AwayFromZero);
            gatewayResult = await _gatewayClient.CreateRefundAsync(
                razorpayPaymentId!,
                subunits,
                cleanReason,
                normalizedKey ?? refundTxId.ToString("N"));
        }

        // Phase 3: Persist gateway outcome atomically
        await using var finalizeTx = await _db.Database.BeginTransactionAsync();

        var freshOrder = await _db.Orders
            .Include(o => o.User)
            .Include(o => o.Items)
            .Include(o => o.Payments)
            .Include(o => o.RefundTransactions)
            .FirstAsync(o => o.Id == orderId);

        var freshPayment = freshOrder.Payments.First(p => p.Id == paymentId);
        var freshRefundTx = freshOrder.RefundTransactions.First(r => r.Id == refundTxId);

        if (gatewayResult.Outcome == GatewayCallOutcome.Failed)
        {
            freshRefundTx.Status = RefundTransactionStatus.Failed;
            freshRefundTx.FailureReason = gatewayResult.ErrorMessage ?? "Refund rejected by payment gateway.";
            freshRefundTx.ProcessedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            await finalizeTx.CommitAsync();
            throw new InvalidOperationException($"Refund failed: {freshRefundTx.FailureReason}");
        }

        if (gatewayResult.Outcome == GatewayCallOutcome.Uncertain)
        {
            freshRefundTx.Status = RefundTransactionStatus.Uncertain;
            freshRefundTx.FailureReason = gatewayResult.ErrorMessage ?? "Gateway timeout or uncertain response.";
            freshPayment.Status = PaymentRecordStatus.RefundPending;
            freshOrder.PaymentStatus = OrderPaymentStatus.RefundPending;
            freshOrder.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            await finalizeTx.CommitAsync();
            throw new TimeoutException(freshRefundTx.FailureReason);
        }

        if (string.IsNullOrWhiteSpace(gatewayResult.RazorpayRefundId))
        {
            freshRefundTx.Status = RefundTransactionStatus.Uncertain;
            freshRefundTx.FailureReason = "Gateway did not return a refund ID.";
            freshPayment.Status = PaymentRecordStatus.RefundPending;
            freshOrder.PaymentStatus = OrderPaymentStatus.RefundPending;
            await _db.SaveChangesAsync();
            await finalizeTx.CommitAsync();
            throw new InvalidOperationException("Gateway did not return a valid refund ID.");
        }

        freshRefundTx.Status = RefundTransactionStatus.Processed;
        freshRefundTx.RazorpayRefundId = gatewayResult.RazorpayRefundId;
        freshRefundTx.RawPayloadJson = gatewayResult.RawPayloadJson;
        freshRefundTx.ProcessedAt = DateTime.UtcNow;

        freshPayment.RefundedAmount = Math.Round(freshPayment.RefundedAmount + amountToRefund, 2);
        freshPayment.RefundAmount = freshPayment.RefundedAmount;
        freshPayment.RefundId = gatewayResult.RazorpayRefundId;
        freshPayment.RefundedAt = DateTime.UtcNow;

        var isFullRefund = freshPayment.RefundedAmount >= freshPayment.Amount;
        freshPayment.Status = isFullRefund ? PaymentRecordStatus.Refunded : PaymentRecordStatus.PartialRefund;

        freshOrder.RefundedAmount = freshPayment.RefundedAmount;
        freshOrder.PaymentStatus = isFullRefund ? OrderPaymentStatus.Refunded : OrderPaymentStatus.PartialRefund;

        if (isCustomerCancellation)
        {
            freshOrder.Status = OrderStatus.Cancelled;
            freshOrder.CancelledAt ??= DateTime.UtcNow;
            freshOrder.CancellationReason = cleanReason;
        }
        else if (isFullRefund)
        {
            freshOrder.Status = OrderStatus.Refunded;
            freshOrder.CancelledAt ??= DateTime.UtcNow;
            freshOrder.CancellationReason = cleanReason;
        }

        if (restockItems || isCustomerCancellation)
        {
            var restored = await OrderService.RestoreOrderInventoryAtomicAsync(_db, freshOrder.Id, freshOrder.Items);
            if (restored)
            {
                freshRefundTx.Restocked = true;
                freshOrder.InventoryDeducted = false;
                _db.Entry(freshOrder).Property(o => o.InventoryDeducted).IsModified = false;
            }
        }

        freshOrder.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        await finalizeTx.CommitAsync();

        var dto = OrderService.MapOrder(freshOrder);
        if (!string.IsNullOrWhiteSpace(freshOrder.User.Email))
        {
            await _emailService.SendOrderStatusChangedAsync(freshOrder.User.Email, freshOrder.User.FullName, dto);
        }

        return dto;
    }

    private async Task<OrderDto> FinalizeCapturedPaymentAsync(
        Guid orderId,
        Guid paymentId,
        string razorpayPaymentId,
        string signature,
        string? rawWebhookPayload)
    {
        var lowStockAlerts = new List<(string Name, string Sku, int Stock)>();

        await using var transaction = await _db.Database.BeginTransactionAsync();

        var freshOrder = await _db.Orders
            .Include(o => o.User)
            .Include(o => o.Items)
            .Include(o => o.Payments)
            .Include(o => o.RefundTransactions)
            .FirstAsync(o => o.Id == orderId);

        if (freshOrder.PaymentStatus is OrderPaymentStatus.Paid or OrderPaymentStatus.PartialRefund or OrderPaymentStatus.Refunded
            && freshOrder.InventoryDeducted)
        {
            await transaction.CommitAsync();
            return OrderService.MapOrder(freshOrder);
        }

        if (freshOrder.Status is OrderStatus.Cancelled or OrderStatus.Refunded)
        {
            await transaction.CommitAsync();
            throw new InvalidOperationException("Cannot finalize payment for a cancelled or refunded order.");
        }

        var now = DateTime.UtcNow;
        // Atomic claim prevents duplicate stock deduction under concurrency
        var claimed = await _db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE Orders SET InventoryDeducted = 1, UpdatedAt = {now} WHERE Id = {freshOrder.Id} AND InventoryDeducted = 0");

        if (claimed == 1)
        {
            foreach (var item in freshOrder.Items)
            {
                var rowsAffected = await _db.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE Products SET StockQuantity = StockQuantity - {item.Quantity}, SoldCount = SoldCount + {item.Quantity}, UpdatedAt = {now} WHERE Id = {item.ProductId} AND StockQuantity >= {item.Quantity}");

                if (rowsAffected == 0)
                {
                    throw new InvalidOperationException($"Insufficient stock for '{item.ProductName}' while finalizing payment.");
                }

                var updatedProduct = await _db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == item.ProductId);
                if (updatedProduct != null && updatedProduct.StockQuantity <= updatedProduct.LowStockThreshold)
                {
                    lowStockAlerts.Add((updatedProduct.Name, updatedProduct.SKU, updatedProduct.StockQuantity));
                }
            }

            freshOrder.InventoryDeducted = true;
            _db.Entry(freshOrder).Property(o => o.InventoryDeducted).IsModified = false;
        }

        if (!string.IsNullOrWhiteSpace(freshOrder.CouponCode))
        {
            await _db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE Coupons SET UsedCount = UsedCount + 1 WHERE Code = {freshOrder.CouponCode} AND (UsageLimit IS NULL OR UsedCount < UsageLimit)");
        }

        var freshPayment = freshOrder.Payments.First(p => p.Id == paymentId);
        freshPayment.RazorpayPaymentId = razorpayPaymentId;
        freshPayment.RazorpaySignature = signature;
        freshPayment.Status = PaymentRecordStatus.Captured;
        freshPayment.PaidAt ??= now;
        if (rawWebhookPayload != null)
            freshPayment.RawPayloadJson = rawWebhookPayload;

        freshOrder.PaymentStatus = OrderPaymentStatus.Paid;
        freshOrder.Status = OrderStatus.Confirmed;
        freshOrder.UpdatedAt = now;

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        var dto = OrderService.MapOrder(freshOrder);
        if (!string.IsNullOrWhiteSpace(freshOrder.User.Email))
        {
            await _emailService.SendOrderConfirmationAsync(freshOrder.User.Email, freshOrder.User.FullName, dto);
        }

        foreach (var alert in lowStockAlerts)
        {
            await _emailService.SendLowStockAlertAsync(alert.Name, alert.Sku, alert.Stock);
        }

        return dto;
    }

    private async Task HandlePaymentCapturedWebhookAsync(
        WebhookEvent webhookRecord,
        string? razorpayOrderId,
        string? razorpayPaymentId,
        string signatureHeader,
        string rawBody)
    {
        if (string.IsNullOrWhiteSpace(razorpayOrderId) || string.IsNullOrWhiteSpace(razorpayPaymentId))
        {
            webhookRecord.Status = "Ignored";
            webhookRecord.ErrorMessage = "Missing order_id or payment_id in captured payload.";
            webhookRecord.ProcessedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            return;
        }

        var payment = await _db.Payments
            .Include(p => p.Order)
            .FirstOrDefaultAsync(p => p.RazorpayOrderId == razorpayOrderId);

        if (payment == null)
        {
            _logger.LogWarning("Webhook received for unknown Razorpay order {RazorpayOrderId}", razorpayOrderId);
            webhookRecord.Status = "Ignored";
            webhookRecord.ErrorMessage = "Order not found.";
            webhookRecord.ProcessedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            return;
        }

        if (payment.Order.Status is OrderStatus.Cancelled or OrderStatus.Refunded)
        {
            _logger.LogWarning("Captured webhook arrived for already cancelled/refunded order {OrderId}", payment.OrderId);
            webhookRecord.Status = "Ignored";
            webhookRecord.ErrorMessage = "Order is already cancelled or refunded.";
            webhookRecord.ProcessedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            return;
        }

        payment.WebhookEventId = webhookRecord.EventId;
        await _db.SaveChangesAsync();

        await FinalizeCapturedPaymentAsync(payment.OrderId, payment.Id, razorpayPaymentId, signatureHeader, rawBody);

        webhookRecord.Status = "Processed";
        webhookRecord.ProcessedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
    }

    private async Task HandlePaymentFailedWebhookAsync(
        WebhookEvent webhookRecord,
        string? razorpayOrderId,
        string? razorpayPaymentId,
        string? errorDesc,
        string rawBody)
    {
        if (string.IsNullOrWhiteSpace(razorpayOrderId))
        {
            webhookRecord.Status = "Ignored";
            webhookRecord.ProcessedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            return;
        }

        var payment = await _db.Payments
            .Include(p => p.Order)
            .FirstOrDefaultAsync(p => p.RazorpayOrderId == razorpayOrderId);

        if (payment == null)
        {
            webhookRecord.Status = "Ignored";
            webhookRecord.ProcessedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            return;
        }

        // Guard against out-of-order stale failed events overwriting successful/refunded orders
        if (payment.Order.PaymentStatus is OrderPaymentStatus.Paid or OrderPaymentStatus.PartialRefund or OrderPaymentStatus.Refunded or OrderPaymentStatus.RefundPending ||
            payment.Order.Status is OrderStatus.Confirmed or OrderStatus.Processing or OrderStatus.Shipped or OrderStatus.Delivered or OrderStatus.Cancelled or OrderStatus.Refunded ||
            payment.Status is PaymentRecordStatus.Captured or PaymentRecordStatus.PartialRefund or PaymentRecordStatus.Refunded or PaymentRecordStatus.RefundPending)
        {
            _logger.LogInformation("Ignored stale payment.failed webhook {EventId} for order {OrderId}", webhookRecord.EventId, payment.OrderId);
            webhookRecord.Status = "Ignored";
            webhookRecord.ErrorMessage = "Order already finalized.";
            webhookRecord.ProcessedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            return;
        }

        payment.Status = PaymentRecordStatus.Failed;
        payment.RazorpayPaymentId ??= razorpayPaymentId;
        payment.FailureReason = errorDesc ?? "Payment failed via webhook";
        payment.WebhookEventId = webhookRecord.EventId;
        payment.RawPayloadJson = rawBody;

        payment.Order.PaymentStatus = OrderPaymentStatus.Failed;
        payment.Order.Status = OrderStatus.PaymentFailed;
        payment.Order.UpdatedAt = DateTime.UtcNow;

        webhookRecord.Status = "Processed";
        webhookRecord.ProcessedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
    }

    private async Task HandleRefundProcessedWebhookAsync(
        WebhookEvent webhookRecord,
        string? razorpayPaymentId,
        string? razorpayRefundId,
        long? amountSubunits,
        string rawBody)
    {
        if (string.IsNullOrWhiteSpace(razorpayPaymentId) || string.IsNullOrWhiteSpace(razorpayRefundId))
        {
            webhookRecord.Status = "Ignored";
            webhookRecord.ProcessedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            return;
        }

        await using var tx = await _db.Database.BeginTransactionAsync();

        var payment = await _db.Payments
            .Include(p => p.Order)
            .Include(p => p.RefundTransactions)
            .FirstOrDefaultAsync(p => p.RazorpayPaymentId == razorpayPaymentId);

        if (payment == null)
        {
            webhookRecord.Status = "Ignored";
            webhookRecord.ProcessedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            return;
        }

        var existingRefund = payment.RefundTransactions.FirstOrDefault(r => r.RazorpayRefundId == razorpayRefundId);
        if (existingRefund != null && existingRefund.Status == RefundTransactionStatus.Processed)
        {
            webhookRecord.Status = "Processed";
            webhookRecord.ProcessedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            return;
        }

        var amount = amountSubunits.HasValue
            ? Math.Round(amountSubunits.Value / 100m, 2)
            : payment.Amount - payment.RefundedAmount;

        var targetRefund = existingRefund ?? payment.RefundTransactions
            .OrderByDescending(r => r.CreatedAt)
            .FirstOrDefault(r => r.Status is RefundTransactionStatus.Pending or RefundTransactionStatus.Uncertain && r.Amount == amount);

        if (targetRefund == null)
        {
            targetRefund = new RefundTransaction
            {
                Id = Guid.NewGuid(),
                PaymentId = payment.Id,
                OrderId = payment.OrderId,
                RazorpayRefundId = razorpayRefundId,
                Amount = amount,
                Currency = payment.Currency,
                Status = RefundTransactionStatus.Processed,
                Reason = "Reconciled via Razorpay refund.processed webhook",
                RawPayloadJson = rawBody,
                CreatedAt = DateTime.UtcNow,
                ProcessedAt = DateTime.UtcNow
            };
            _db.RefundTransactions.Add(targetRefund);
        }
        else
        {
            targetRefund.RazorpayRefundId = razorpayRefundId;
            targetRefund.Status = RefundTransactionStatus.Processed;
            targetRefund.RawPayloadJson = rawBody;
            targetRefund.ProcessedAt = DateTime.UtcNow;
        }

        payment.RefundedAmount = Math.Round(Math.Min(payment.Amount, payment.RefundedAmount + amount), 2);
        payment.RefundAmount = payment.RefundedAmount;
        payment.RefundId = razorpayRefundId;
        payment.RefundedAt = DateTime.UtcNow;

        var isFull = payment.RefundedAmount >= payment.Amount;
        payment.Status = isFull ? PaymentRecordStatus.Refunded : PaymentRecordStatus.PartialRefund;
        payment.Order.RefundedAmount = payment.RefundedAmount;
        payment.Order.PaymentStatus = isFull ? OrderPaymentStatus.Refunded : OrderPaymentStatus.PartialRefund;
        if (isFull && payment.Order.Status != OrderStatus.Cancelled)
        {
            payment.Order.Status = OrderStatus.Refunded;
        }
        payment.Order.UpdatedAt = DateTime.UtcNow;

        webhookRecord.Status = "Processed";
        webhookRecord.ProcessedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    private async Task HandleRefundFailedWebhookAsync(
        WebhookEvent webhookRecord,
        string? razorpayPaymentId,
        string? razorpayRefundId,
        string? errorDesc)
    {
        var payment = !string.IsNullOrWhiteSpace(razorpayPaymentId)
            ? await _db.Payments
                .Include(p => p.Order)
                .Include(p => p.RefundTransactions)
                .FirstOrDefaultAsync(p => p.RazorpayPaymentId == razorpayPaymentId)
            : null;

        if (payment == null)
        {
            webhookRecord.Status = "Ignored";
            webhookRecord.ProcessedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            return;
        }

        var targetRefund = payment.RefundTransactions
            .FirstOrDefault(r => !string.IsNullOrWhiteSpace(razorpayRefundId) && r.RazorpayRefundId == razorpayRefundId)
            ?? payment.RefundTransactions
                .OrderByDescending(r => r.CreatedAt)
                .FirstOrDefault(r => r.Status is RefundTransactionStatus.Pending or RefundTransactionStatus.Uncertain);

        if (targetRefund != null && targetRefund.Status != RefundTransactionStatus.Processed)
        {
            targetRefund.Status = RefundTransactionStatus.Failed;
            targetRefund.FailureReason = errorDesc ?? "Refund failed via webhook";
            targetRefund.ProcessedAt = DateTime.UtcNow;
        }

        if (payment.Status == PaymentRecordStatus.RefundPending)
        {
            payment.Status = payment.RefundedAmount > 0 ? PaymentRecordStatus.PartialRefund : PaymentRecordStatus.Captured;
            payment.Order.PaymentStatus = payment.RefundedAmount > 0 ? OrderPaymentStatus.PartialRefund : OrderPaymentStatus.Paid;
            payment.Order.UpdatedAt = DateTime.UtcNow;
        }

        webhookRecord.Status = "Processed";
        webhookRecord.ProcessedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
    }

    private static (string? OrderId, string? PaymentId, string? RefundId, long? AmountSubunits, string? ErrorDescription) ExtractWebhookFields(
        JsonElement root,
        string eventType)
    {
        if (!root.TryGetProperty("payload", out var payload))
            return (null, null, null, null, null);

        if (eventType.StartsWith("refund.", StringComparison.OrdinalIgnoreCase) &&
            payload.TryGetProperty("refund", out var refundWrapper) &&
            refundWrapper.TryGetProperty("entity", out var refundEntity))
        {
            var refundId = refundEntity.TryGetProperty("id", out var rid) ? rid.GetString() : null;
            var paymentId = refundEntity.TryGetProperty("payment_id", out var rpid) ? rpid.GetString() : null;
            long? amt = refundEntity.TryGetProperty("amount", out var ramt) && ramt.TryGetInt64(out var val) ? val : null;
            var err = refundEntity.TryGetProperty("failure_reason", out var ferr) ? ferr.GetString() : null;
            return (null, paymentId, refundId, amt, err);
        }

        if (payload.TryGetProperty("payment", out var paymentWrapper) &&
            paymentWrapper.TryGetProperty("entity", out var paymentEntity))
        {
            var orderId = paymentEntity.TryGetProperty("order_id", out var oid) ? oid.GetString() : null;
            var paymentId = paymentEntity.TryGetProperty("id", out var pid) ? pid.GetString() : null;
            var err = paymentEntity.TryGetProperty("error_description", out var eprop) ? eprop.GetString() : null;
            return (orderId, paymentId, null, null, err);
        }

        return (null, null, null, null, null);
    }

    private static string BuildDeterministicEventId(
        JsonElement root,
        string eventType,
        string? orderId,
        string? paymentId,
        string? refundId,
        string payloadHash)
    {
        if (root.TryGetProperty("id", out var idProp) && !string.IsNullOrWhiteSpace(idProp.GetString()))
            return idProp.GetString()!;

        var createdAt = root.TryGetProperty("created_at", out var cProp) ? cProp.ToString() : "0";
        return $"{eventType}:{orderId ?? "-"}:{paymentId ?? "-"}:{refundId ?? "-"}:{createdAt}:{payloadHash[..12]}";
    }

    private string ResolveWebhookSecret()
    {
        var hasWebhookSecret = !string.IsNullOrWhiteSpace(_settings.WebhookSecret) &&
                               !_settings.WebhookSecret.Contains("placeholder", StringComparison.OrdinalIgnoreCase) &&
                               !_settings.WebhookSecret.Contains("your_razorpay", StringComparison.OrdinalIgnoreCase);

        if (hasWebhookSecret)
            return _settings.WebhookSecret;

        if (!_env.IsDevelopment())
            throw new InvalidOperationException("Razorpay webhook secret is not configured.");

        return IsLiveRazorpayConfigured ? _settings.KeySecret : GetMockSigningSecret();
    }

    private string GetLiveSigningSecret()
    {
        if (!IsLiveRazorpayConfigured)
            throw new InvalidOperationException("Razorpay signing secret is not configured.");
        return _settings.KeySecret;
    }

    private static string GetMockSigningSecret() => "mock_test_secret_key_for_dev_verification";

    private static string ComputeHmacSha256(string payload, string secret)
    {
        var keyBytes = Encoding.UTF8.GetBytes(secret);
        var payloadBytes = Encoding.UTF8.GetBytes(payload);
        using var hmac = new HMACSHA256(keyBytes);
        var hash = hmac.ComputeHash(payloadBytes);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static string ComputeSha256Hex(string payload)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static bool ConstantTimeEquals(string a, string b)
    {
        if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
        var bytesA = Encoding.UTF8.GetBytes(a.ToLowerInvariant());
        var bytesB = Encoding.UTF8.GetBytes(b.ToLowerInvariant());
        return bytesA.Length == bytesB.Length && CryptographicOperations.FixedTimeEquals(bytesA, bytesB);
    }
}
