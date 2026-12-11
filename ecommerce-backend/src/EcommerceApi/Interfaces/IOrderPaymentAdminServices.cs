using EcommerceApi.DTOs.Admin;
using EcommerceApi.DTOs.Common;
using EcommerceApi.DTOs.Orders;
using EcommerceApi.DTOs.Payments;
using EcommerceApi.DTOs.Reviews;

namespace EcommerceApi.Interfaces;

public interface IOrderService
{
    Task<OrderDto> CheckoutAsync(Guid userId, CheckoutRequest request);
    Task<PagedResult<OrderDto>> GetUserOrdersAsync(Guid userId, int page = 1, int pageSize = 10);
    Task<OrderDto> GetUserOrderByIdAsync(Guid userId, Guid orderId);
    Task<OrderDto> TrackOrderAsync(Guid userId, string orderNumber);
    Task<OrderDto> CancelOrderAsync(Guid userId, Guid orderId, CancelOrderRequest request);
    Task<PagedResult<OrderDto>> GetAllOrdersAsync(OrderQueryParams query);
    Task<OrderDto> GetOrderByIdAdminAsync(Guid orderId);
    Task<OrderDto> UpdateOrderStatusAsync(Guid orderId, UpdateOrderStatusRequest request);
}

public interface IPaymentService
{
    Task<CreateRazorpayOrderResponse> CreateRazorpayOrderAsync(Guid userId, Guid orderId);
    Task<OrderDto> VerifyPaymentAsync(Guid userId, VerifyRazorpayPaymentRequest request);
    Task RecordPaymentFailureAsync(Guid userId, RecordPaymentFailureRequest request);
    Task HandleWebhookAsync(string rawBody, string signatureHeader, string? webhookEventId = null);
    Task<OrderDto> RefundOrderAsync(Guid orderId, RefundOrderRequest request);
    Task<OrderDto> ProcessCancellationRefundAsync(Guid userId, Guid orderId, string? reason, string? idempotencyKey);
    string GenerateMockSignature(string razorpayOrderId, string razorpayPaymentId);
}

public interface IReviewService
{
    Task<IReadOnlyList<ReviewDto>> GetProductReviewsAsync(Guid productId);
    Task<ReviewDto> CreateReviewAsync(Guid userId, Guid productId, CreateReviewRequest request);
    Task DeleteUserReviewAsync(Guid userId, Guid reviewId);
    Task<PagedResult<ReviewDto>> GetAllReviewsAdminAsync(int page = 1, int pageSize = 20);
    Task<ReviewDto> ModerateReviewAsync(Guid reviewId, ModerateReviewRequest request);
    Task DeleteReviewAdminAsync(Guid reviewId);
}

public interface IAdminAnalyticsService
{
    Task<DashboardAnalyticsDto> GetDashboardAnalyticsAsync();
    Task<SalesReportDto> GetSalesReportAsync(DateTime? startDate, DateTime? endDate);
    Task<PagedResult<AdminCustomerDto>> GetCustomersAsync(string? search, int page = 1, int pageSize = 15);
    Task<AdminCustomerDto> GetCustomerByIdAsync(Guid customerId);
    Task<AdminCustomerDto> ToggleCustomerStatusAsync(Guid customerId);
}

public interface IEmailService
{
    Task SendOrderConfirmationAsync(string toEmail, string customerName, OrderDto order);
    Task SendOrderStatusChangedAsync(string toEmail, string customerName, OrderDto order);
    Task SendLowStockAlertAsync(string productName, string sku, int currentStock);
}

public interface IFileStorageService
{
    Task<string> SaveProductImageAsync(IFormFile file, string baseUrl);
}
