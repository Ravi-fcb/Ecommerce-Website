using System.ComponentModel.DataAnnotations;
using EcommerceApi.DTOs.Orders;
using EcommerceApi.DTOs.Products;

namespace EcommerceApi.DTOs.Admin;

public class DashboardAnalyticsDto
{
    public decimal TotalRevenue { get; set; }
    public int TotalOrders { get; set; }
    public int TotalCustomers { get; set; }
    public int TotalProducts { get; set; }
    public int PendingOrdersCount { get; set; }
    public int LowStockCount { get; set; }
    public decimal AverageOrderValue { get; set; }
    public List<MonthlySalesDto> MonthlySales { get; set; } = new();
    public List<CategoryRevenueDto> CategoryRevenue { get; set; } = new();
    public List<TopProductDto> TopSellingProducts { get; set; } = new();
    public List<ProductDto> LowStockProducts { get; set; } = new();
    public List<OrderDto> RecentOrders { get; set; } = new();
}

public class MonthlySalesDto
{
    public string Month { get; set; } = string.Empty;
    public decimal Revenue { get; set; }
    public int Orders { get; set; }
}

public class CategoryRevenueDto
{
    public string CategoryName { get; set; } = string.Empty;
    public decimal Revenue { get; set; }
    public int UnitsSold { get; set; }
}

public class TopProductDto
{
    public Guid ProductId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
    public int UnitsSold { get; set; }
    public decimal Revenue { get; set; }
    public int StockQuantity { get; set; }
}

public class SalesReportDto
{
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public decimal GrossRevenue { get; set; }
    public decimal TotalDiscount { get; set; }
    public decimal TotalTax { get; set; }
    public decimal TotalShipping { get; set; }
    public int TotalOrders { get; set; }
    public int PaidOrders { get; set; }
    public int CancelledOrRefundedOrders { get; set; }
    public List<DailySalesDto> DailyBreakdown { get; set; } = new();
    public List<CategoryRevenueDto> CategoryBreakdown { get; set; } = new();
}

public class DailySalesDto
{
    public string Date { get; set; } = string.Empty;
    public decimal Revenue { get; set; }
    public int Orders { get; set; }
}

public class AdminCustomerDto
{
    public Guid Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public bool IsActive { get; set; }
    public int OrderCount { get; set; }
    public decimal TotalSpent { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class RefundOrderRequest
{
    [Range(0.01, 100000000)]
    public decimal? Amount { get; set; }

    [MaxLength(500)]
    public string? Reason { get; set; }

    public bool RestockItems { get; set; } = false;

    [MaxLength(120)]
    public string? IdempotencyKey { get; set; }
}
