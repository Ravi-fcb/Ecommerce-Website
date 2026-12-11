using System.Text.Json;
using EcommerceApi.Configuration;
using EcommerceApi.Data;
using EcommerceApi.DTOs.Addresses;
using EcommerceApi.DTOs.Common;
using EcommerceApi.DTOs.Orders;
using EcommerceApi.Interfaces;
using EcommerceApi.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EcommerceApi.Services;

public class OrderService : IOrderService
{
    private readonly ApplicationDbContext _db;
    private readonly ICouponService _couponService;
    private readonly IPaymentService _paymentService;
    private readonly IEmailService _emailService;
    private readonly StoreSettings _storeSettings;

    public OrderService(
        ApplicationDbContext db,
        ICouponService couponService,
        IPaymentService paymentService,
        IEmailService emailService,
        IOptions<StoreSettings> storeSettings)
    {
        _db = db;
        _couponService = couponService;
        _paymentService = paymentService;
        _emailService = emailService;
        _storeSettings = storeSettings.Value;
    }

    public async Task<OrderDto> CheckoutAsync(Guid userId, CheckoutRequest request)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync();

        var cart = await _db.Carts
            .Include(c => c.Items)
            .ThenInclude(i => i.Product)
            .ThenInclude(p => p.Category)
            .FirstOrDefaultAsync(c => c.UserId == userId);

        if (cart == null || !cart.Items.Any())
            throw new InvalidOperationException("Your shopping cart is empty.");

        foreach (var item in cart.Items)
        {
            if (!item.Product.IsActive || !item.Product.Category.IsActive)
                throw new InvalidOperationException($"Product '{item.Product.Name}' is no longer available.");
            if (item.Quantity <= 0)
                throw new ArgumentException($"Invalid quantity for '{item.Product.Name}'.");
            if (item.Product.StockQuantity < item.Quantity)
                throw new InvalidOperationException($"Insufficient stock for '{item.Product.Name}'. Available: {item.Product.StockQuantity}.");
        }

        // Resolve shipping address
        AddressDto shippingDto;
        if (request.AddressId.HasValue)
        {
            var savedAddress = await _db.Addresses
                .AsNoTracking()
                .FirstOrDefaultAsync(a => a.Id == request.AddressId.Value && a.UserId == userId)
                ?? throw new KeyNotFoundException("Selected shipping address not found.");
            shippingDto = AddressService.MapAddress(savedAddress);
        }
        else if (request.ShippingAddress != null)
        {
            shippingDto = new AddressDto
            {
                Id = Guid.NewGuid(),
                FullName = request.ShippingAddress.FullName.Trim(),
                Phone = request.ShippingAddress.Phone.Trim(),
                AddressLine1 = request.ShippingAddress.AddressLine1.Trim(),
                AddressLine2 = request.ShippingAddress.AddressLine2?.Trim(),
                City = request.ShippingAddress.City.Trim(),
                State = request.ShippingAddress.State.Trim(),
                PostalCode = request.ShippingAddress.PostalCode.Trim(),
                Country = request.ShippingAddress.Country.Trim(),
                AddressType = request.ShippingAddress.AddressType,
                IsDefault = false
            };
        }
        else
        {
            throw new ArgumentException("Please select or provide a shipping address.");
        }

        // Compute totals strictly from DB prices
        var subtotal = cart.Items.Sum(i => i.Product.Price * i.Quantity);
        decimal discountAmount = 0m;
        string? appliedCoupon = !string.IsNullOrWhiteSpace(request.CouponCode)
            ? request.CouponCode.Trim().ToUpperInvariant()
            : cart.AppliedCouponCode;

        if (!string.IsNullOrWhiteSpace(appliedCoupon))
        {
            var couponCheck = await _couponService.ValidateCouponAsync(appliedCoupon, subtotal);
            if (!couponCheck.IsValid)
                throw new InvalidOperationException(couponCheck.Message);
            discountAmount = couponCheck.DiscountAmount;
            appliedCoupon = couponCheck.Code;
        }

        var taxableAmount = Math.Max(0m, subtotal - discountAmount);
        var taxAmount = Math.Round(taxableAmount * (_storeSettings.TaxRatePercent / 100m), 2);
        var shippingCharge = subtotal >= _storeSettings.FreeShippingThreshold ? 0m : _storeSettings.ShippingFee;
        var totalAmount = Math.Round(taxableAmount + taxAmount + shippingCharge, 2);

        var order = new Order
        {
            Id = Guid.NewGuid(),
            OrderNumber = GenerateOrderNumber(),
            UserId = userId,
            Status = OrderStatus.PendingPayment,
            PaymentStatus = OrderPaymentStatus.Pending,
            Subtotal = subtotal,
            DiscountAmount = discountAmount,
            TaxAmount = taxAmount,
            ShippingCharge = shippingCharge,
            TotalAmount = totalAmount,
            RefundedAmount = 0m,
            CouponCode = appliedCoupon,
            ShippingAddressJson = JsonSerializer.Serialize(shippingDto),
            Notes = request.Notes?.Trim(),
            InventoryDeducted = false,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        foreach (var cartItem in cart.Items)
        {
            order.Items.Add(new OrderItem
            {
                Id = Guid.NewGuid(),
                OrderId = order.Id,
                ProductId = cartItem.ProductId,
                ProductName = cartItem.Product.Name,
                ProductSku = cartItem.Product.SKU,
                ProductImageUrl = cartItem.Product.ImageUrl,
                UnitPrice = cartItem.Product.Price,
                Quantity = cartItem.Quantity,
                LineTotal = cartItem.Product.Price * cartItem.Quantity
            });
        }

        _db.Orders.Add(order);
        _db.CartItems.RemoveRange(cart.Items);
        cart.AppliedCouponCode = null;
        cart.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        return await GetUserOrderByIdAsync(userId, order.Id);
    }

    public async Task<PagedResult<OrderDto>> GetUserOrdersAsync(Guid userId, int page = 1, int pageSize = 10)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);

        var query = _db.Orders
            .AsNoTracking()
            .Include(o => o.User)
            .Include(o => o.Items)
            .Include(o => o.Payments)
            .Include(o => o.RefundTransactions)
            .Where(o => o.UserId == userId)
            .OrderByDescending(o => o.CreatedAt);

        var total = await query.CountAsync();
        var orders = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

        return new PagedResult<OrderDto>
        {
            Items = orders.Select(MapOrder).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = total
        };
    }

    public async Task<OrderDto> GetUserOrderByIdAsync(Guid userId, Guid orderId)
    {
        var order = await _db.Orders
            .AsNoTracking()
            .Include(o => o.User)
            .Include(o => o.Items)
            .Include(o => o.Payments)
            .Include(o => o.RefundTransactions)
            .FirstOrDefaultAsync(o => o.Id == orderId && o.UserId == userId)
            ?? throw new KeyNotFoundException("Order not found.");

        return MapOrder(order);
    }

    public async Task<OrderDto> TrackOrderAsync(Guid userId, string orderNumber)
    {
        var normalized = orderNumber.Trim().ToUpperInvariant();
        var order = await _db.Orders
            .AsNoTracking()
            .Include(o => o.User)
            .Include(o => o.Items)
            .Include(o => o.Payments)
            .Include(o => o.RefundTransactions)
            .FirstOrDefaultAsync(o => o.OrderNumber == normalized && o.UserId == userId)
            ?? throw new KeyNotFoundException("Order not found.");

        return MapOrder(order);
    }

    public async Task<OrderDto> CancelOrderAsync(Guid userId, Guid orderId, CancelOrderRequest request)
    {
        var orderSnapshot = await _db.Orders
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == orderId && o.UserId == userId)
            ?? throw new KeyNotFoundException("Order not found.");

        if (orderSnapshot.Status is not (OrderStatus.PendingPayment or OrderStatus.PaymentFailed or OrderStatus.Confirmed or OrderStatus.Processing))
        {
            throw new InvalidOperationException($"Orders with status '{orderSnapshot.Status}' cannot be cancelled.");
        }

        if (orderSnapshot.PaymentStatus == OrderPaymentStatus.RefundPending)
        {
            throw new InvalidOperationException("A refund is already pending confirmation for this order.");
        }

        if (orderSnapshot.PaymentStatus is OrderPaymentStatus.Paid or OrderPaymentStatus.PartialRefund)
        {
            // Paid orders must initiate an actual Razorpay refund before marking cancelled/refunded
            return await _paymentService.ProcessCancellationRefundAsync(
                userId,
                orderId,
                request.Reason,
                request.IdempotencyKey);
        }

        await using var transaction = await _db.Database.BeginTransactionAsync();

        var order = await _db.Orders
            .Include(o => o.User)
            .Include(o => o.Items)
            .Include(o => o.Payments)
            .Include(o => o.RefundTransactions)
            .FirstOrDefaultAsync(o => o.Id == orderId && o.UserId == userId)
            ?? throw new KeyNotFoundException("Order not found.");

        if (order.Status is not (OrderStatus.PendingPayment or OrderStatus.PaymentFailed))
        {
            throw new InvalidOperationException($"Orders with status '{order.Status}' cannot be cancelled without payment reconciliation.");
        }

        if (await RestoreOrderInventoryAtomicAsync(_db, order.Id, order.Items))
        {
            order.InventoryDeducted = false;
            _db.Entry(order).Property(o => o.InventoryDeducted).IsModified = false;
        }

        order.Status = OrderStatus.Cancelled;
        order.CancellationReason = string.IsNullOrWhiteSpace(request.Reason)
            ? "Cancelled by customer"
            : request.Reason.Trim();
        order.CancelledAt = DateTime.UtcNow;
        order.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        var dto = MapOrder(order);
        if (!string.IsNullOrWhiteSpace(order.User.Email))
        {
            await _emailService.SendOrderStatusChangedAsync(order.User.Email, order.User.FullName, dto);
        }

        return dto;
    }

    public async Task<PagedResult<OrderDto>> GetAllOrdersAsync(OrderQueryParams query)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var ordersQuery = _db.Orders
            .AsNoTracking()
            .Include(o => o.User)
            .Include(o => o.Items)
            .Include(o => o.Payments)
            .Include(o => o.RefundTransactions)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            ordersQuery = ordersQuery.Where(o =>
                o.OrderNumber.ToLower().Contains(term) ||
                o.User.FullName.ToLower().Contains(term) ||
                o.User.Email!.ToLower().Contains(term));
        }

        if (query.Status.HasValue)
            ordersQuery = ordersQuery.Where(o => o.Status == query.Status.Value);

        if (query.PaymentStatus.HasValue)
            ordersQuery = ordersQuery.Where(o => o.PaymentStatus == query.PaymentStatus.Value);

        ordersQuery = ordersQuery.OrderByDescending(o => o.CreatedAt);

        var total = await ordersQuery.CountAsync();
        var items = await ordersQuery.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

        return new PagedResult<OrderDto>
        {
            Items = items.Select(MapOrder).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = total
        };
    }

    public async Task<OrderDto> GetOrderByIdAdminAsync(Guid orderId)
    {
        var order = await _db.Orders
            .AsNoTracking()
            .Include(o => o.User)
            .Include(o => o.Items)
            .Include(o => o.Payments)
            .Include(o => o.RefundTransactions)
            .FirstOrDefaultAsync(o => o.Id == orderId)
            ?? throw new KeyNotFoundException("Order not found.");

        return MapOrder(order);
    }

    public async Task<OrderDto> UpdateOrderStatusAsync(Guid orderId, UpdateOrderStatusRequest request)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync();

        var order = await _db.Orders
            .Include(o => o.User)
            .Include(o => o.Items)
            .Include(o => o.Payments)
            .Include(o => o.RefundTransactions)
            .FirstOrDefaultAsync(o => o.Id == orderId)
            ?? throw new KeyNotFoundException("Order not found.");

        if (request.Status == OrderStatus.Refunded &&
            order.PaymentStatus is OrderPaymentStatus.Paid or OrderPaymentStatus.PartialRefund)
        {
            throw new InvalidOperationException("Use the refund endpoint to issue refunds for paid orders.");
        }

        if (order.Status is OrderStatus.Cancelled or OrderStatus.Refunded &&
            request.Status != order.Status)
        {
            throw new InvalidOperationException($"Cannot transition an order that is already '{order.Status}'.");
        }

        if (request.Status is OrderStatus.Confirmed or OrderStatus.Processing or OrderStatus.Shipped or OrderStatus.Delivered &&
            order.PaymentStatus is not (OrderPaymentStatus.Paid or OrderPaymentStatus.PartialRefund))
        {
            throw new InvalidOperationException("Cannot advance fulfillment status for an unpaid order.");
        }

        if (request.Status is OrderStatus.Cancelled or OrderStatus.Refunded)
        {
            if (await RestoreOrderInventoryAtomicAsync(_db, order.Id, order.Items))
            {
                order.InventoryDeducted = false;
                _db.Entry(order).Property(o => o.InventoryDeducted).IsModified = false;
            }
            order.CancelledAt ??= DateTime.UtcNow;
        }

        order.Status = request.Status;
        if (!string.IsNullOrWhiteSpace(request.TrackingNumber))
            order.TrackingNumber = request.TrackingNumber.Trim();
        if (!string.IsNullOrWhiteSpace(request.Carrier))
            order.Carrier = request.Carrier.Trim();

        if (request.Status == OrderStatus.Delivered)
            order.DeliveredAt ??= DateTime.UtcNow;

        order.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        var dto = MapOrder(order);
        if (!string.IsNullOrWhiteSpace(order.User.Email))
        {
            await _emailService.SendOrderStatusChangedAsync(order.User.Email, order.User.FullName, dto);
        }

        return dto;
    }

    /// <summary>
    /// Atomically claims inventory restoration on the order and restores product stock/sold counts once.
    /// Must be called inside an active database transaction.
    /// </summary>
    public static async Task<bool> RestoreOrderInventoryAtomicAsync(
        ApplicationDbContext db,
        Guid orderId,
        IEnumerable<OrderItem> items)
    {
        var now = DateTime.UtcNow;
        var claimed = await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE Orders SET InventoryDeducted = 0, UpdatedAt = {now} WHERE Id = {orderId} AND InventoryDeducted = 1");

        if (claimed == 0)
            return false;

        foreach (var item in items)
        {
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE Products SET StockQuantity = StockQuantity + {item.Quantity}, SoldCount = CASE WHEN SoldCount >= {item.Quantity} THEN SoldCount - {item.Quantity} ELSE 0 END, UpdatedAt = {now} WHERE Id = {item.ProductId}");
        }

        return true;
    }

    public static OrderDto MapOrder(Order o)
    {
        AddressDto shippingAddress;
        try
        {
            shippingAddress = JsonSerializer.Deserialize<AddressDto>(o.ShippingAddressJson) ?? new AddressDto();
        }
        catch
        {
            shippingAddress = new AddressDto();
        }

        var capturedPayment = o.Payments
            .OrderByDescending(p => p.PaidAt ?? p.CreatedAt)
            .FirstOrDefault(p => p.Status is PaymentRecordStatus.Captured or PaymentRecordStatus.PartialRefund or PaymentRecordStatus.Refunded or PaymentRecordStatus.RefundPending);

        var originalPaid = capturedPayment?.Amount ?? 0m;
        var refundedTotal = capturedPayment?.RefundedAmount ?? o.RefundedAmount;
        var remainingRefundable = Math.Max(0m, Math.Round(originalPaid - refundedTotal, 2));

        var orderRefundStatus = o.PaymentStatus switch
        {
            OrderPaymentStatus.Refunded => "FullyRefunded",
            OrderPaymentStatus.PartialRefund => "PartialRefund",
            OrderPaymentStatus.RefundPending => "RefundPending",
            _ => "None"
        };

        return new OrderDto
        {
            Id = o.Id,
            OrderNumber = o.OrderNumber,
            UserId = o.UserId,
            CustomerName = o.User?.FullName ?? shippingAddress.FullName,
            CustomerEmail = o.User?.Email ?? string.Empty,
            Status = o.Status.ToString(),
            PaymentStatus = o.PaymentStatus.ToString(),
            Subtotal = o.Subtotal,
            DiscountAmount = o.DiscountAmount,
            TaxAmount = o.TaxAmount,
            ShippingCharge = o.ShippingCharge,
            TotalAmount = o.TotalAmount,
            RefundedAmount = refundedTotal,
            RemainingRefundableAmount = remainingRefundable,
            RefundStatus = orderRefundStatus,
            CouponCode = o.CouponCode,
            ShippingAddress = shippingAddress,
            TrackingNumber = o.TrackingNumber,
            Carrier = o.Carrier,
            Notes = o.Notes,
            CancellationReason = o.CancellationReason,
            CreatedAt = o.CreatedAt,
            UpdatedAt = o.UpdatedAt,
            DeliveredAt = o.DeliveredAt,
            CancelledAt = o.CancelledAt,
            Items = o.Items.Select(i => new OrderItemDto
            {
                Id = i.Id,
                ProductId = i.ProductId,
                ProductName = i.ProductName,
                ProductSku = i.ProductSku,
                ProductImageUrl = i.ProductImageUrl,
                UnitPrice = i.UnitPrice,
                Quantity = i.Quantity,
                LineTotal = i.LineTotal
            }).ToList(),
            Payments = o.Payments.OrderByDescending(p => p.CreatedAt).Select(p =>
            {
                var payRemaining = p.Status is PaymentRecordStatus.Captured or PaymentRecordStatus.PartialRefund or PaymentRecordStatus.RefundPending
                    ? Math.Max(0m, Math.Round(p.Amount - p.RefundedAmount, 2))
                    : 0m;
                var payRefundStatus = p.Status switch
                {
                    PaymentRecordStatus.Refunded => "FullyRefunded",
                    PaymentRecordStatus.PartialRefund => "PartialRefund",
                    PaymentRecordStatus.RefundPending => "RefundPending",
                    _ => "None"
                };

                return new PaymentSummaryDto
                {
                    Id = p.Id,
                    Gateway = p.Gateway,
                    RazorpayOrderId = p.RazorpayOrderId,
                    RazorpayPaymentId = p.RazorpayPaymentId,
                    Amount = p.Amount,
                    OriginalAmount = p.Amount,
                    Currency = p.Currency,
                    Status = p.Status.ToString(),
                    FailureReason = p.FailureReason,
                    RefundId = p.RefundId,
                    RefundAmount = p.RefundedAmount > 0 ? p.RefundedAmount : p.RefundAmount,
                    RefundedAmount = p.RefundedAmount,
                    RemainingRefundableAmount = payRemaining,
                    RefundStatus = payRefundStatus,
                    IsMock = p.IsMock,
                    CreatedAt = p.CreatedAt,
                    PaidAt = p.PaidAt,
                    RefundedAt = p.RefundedAt
                };
            }).ToList(),
            Refunds = o.RefundTransactions.OrderByDescending(r => r.CreatedAt).Select(r => new RefundTransactionDto
            {
                Id = r.Id,
                PaymentId = r.PaymentId,
                RazorpayRefundId = r.RazorpayRefundId,
                Amount = r.Amount,
                Currency = r.Currency,
                Status = r.Status.ToString(),
                Reason = r.Reason,
                FailureReason = r.FailureReason,
                IsMock = r.IsMock,
                Restocked = r.Restocked,
                CreatedAt = r.CreatedAt,
                ProcessedAt = r.ProcessedAt
            }).ToList()
        };
    }

    private static string GenerateOrderNumber()
    {
        var stamp = DateTime.UtcNow.ToString("yyyyMMdd");
        var random = Random.Shared.Next(100000, 999999);
        return $"ORD-{stamp}-{random}";
    }
}
