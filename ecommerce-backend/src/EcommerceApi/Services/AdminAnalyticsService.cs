using EcommerceApi.Data;
using EcommerceApi.DTOs.Admin;
using EcommerceApi.DTOs.Common;
using EcommerceApi.Interfaces;
using EcommerceApi.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EcommerceApi.Services;

public class AdminAnalyticsService : IAdminAnalyticsService
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public AdminAnalyticsService(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    public async Task<DashboardAnalyticsDto> GetDashboardAnalyticsAsync()
    {
        var paidOrders = await _db.Orders
            .AsNoTracking()
            .Where(o => o.PaymentStatus == OrderPaymentStatus.Paid || o.PaymentStatus == OrderPaymentStatus.PartialRefund)
            .Include(o => o.Items)
            .ThenInclude(i => i.Product)
            .ThenInclude(p => p.Category)
            .ToListAsync();

        var totalRevenue = paidOrders.Sum(o => Math.Max(0m, o.TotalAmount - o.RefundedAmount));
        var totalOrders = await _db.Orders.CountAsync();
        var pendingOrders = await _db.Orders.CountAsync(o =>
            o.Status == OrderStatus.Confirmed || o.Status == OrderStatus.Processing);
        var totalProducts = await _db.Products.CountAsync(p => p.IsActive);

        var customerUsers = await _userManager.GetUsersInRoleAsync("Customer");
        var totalCustomers = customerUsers.Count;

        var lowStockProducts = await _db.Products
            .AsNoTracking()
            .Include(p => p.Category)
            .Where(p => p.IsActive && p.StockQuantity <= p.LowStockThreshold)
            .OrderBy(p => p.StockQuantity)
            .Take(10)
            .ToListAsync();

        var recentOrders = await _db.Orders
            .AsNoTracking()
            .Include(o => o.User)
            .Include(o => o.Items)
            .Include(o => o.Payments)
            .Include(o => o.RefundTransactions)
            .OrderByDescending(o => o.CreatedAt)
            .Take(8)
            .ToListAsync();

        // Build last 6 months sales series
        var sixMonthsAgo = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(-5);
        var monthlySales = new List<MonthlySalesDto>();
        for (int i = 0; i < 6; i++)
        {
            var monthStart = sixMonthsAgo.AddMonths(i);
            var monthEnd = monthStart.AddMonths(1);
            var monthOrders = paidOrders.Where(o => o.CreatedAt >= monthStart && o.CreatedAt < monthEnd).ToList();
            monthlySales.Add(new MonthlySalesDto
            {
                Month = monthStart.ToString("MMM yyyy"),
                Revenue = monthOrders.Sum(o => Math.Max(0m, o.TotalAmount - o.RefundedAmount)),
                Orders = monthOrders.Count
            });
        }

        var categoryRevenue = paidOrders
            .SelectMany(o => o.Items)
            .GroupBy(i => i.Product?.Category?.Name ?? "Other")
            .Select(g => new CategoryRevenueDto
            {
                CategoryName = g.Key,
                Revenue = g.Sum(x => x.LineTotal),
                UnitsSold = g.Sum(x => x.Quantity)
            })
            .OrderByDescending(c => c.Revenue)
            .ToList();

        var topSellingProducts = await _db.Products
            .AsNoTracking()
            .Where(p => p.IsActive)
            .OrderByDescending(p => p.SoldCount)
            .Take(5)
            .Select(p => new TopProductDto
            {
                ProductId = p.Id,
                Name = p.Name,
                ImageUrl = p.ImageUrl,
                UnitsSold = p.SoldCount,
                Revenue = p.SoldCount * p.Price,
                StockQuantity = p.StockQuantity
            })
            .ToListAsync();

        return new DashboardAnalyticsDto
        {
            TotalRevenue = totalRevenue,
            TotalOrders = totalOrders,
            TotalCustomers = totalCustomers,
            TotalProducts = totalProducts,
            PendingOrdersCount = pendingOrders,
            LowStockCount = lowStockProducts.Count,
            AverageOrderValue = paidOrders.Count > 0 ? Math.Round(totalRevenue / paidOrders.Count, 2) : 0m,
            MonthlySales = monthlySales,
            CategoryRevenue = categoryRevenue,
            TopSellingProducts = topSellingProducts,
            LowStockProducts = lowStockProducts.Select(ProductService.MapProduct).ToList(),
            RecentOrders = recentOrders.Select(OrderService.MapOrder).ToList()
        };
    }

    public async Task<SalesReportDto> GetSalesReportAsync(DateTime? startDate, DateTime? endDate)
    {
        var end = (endDate ?? DateTime.UtcNow).Date.AddDays(1).AddTicks(-1);
        var start = (startDate ?? DateTime.UtcNow.AddDays(-30)).Date;

        var orders = await _db.Orders
            .AsNoTracking()
            .Where(o => o.CreatedAt >= start && o.CreatedAt <= end)
            .Include(o => o.Items)
            .ThenInclude(i => i.Product)
            .ThenInclude(p => p.Category)
            .ToListAsync();

        var paidOrders = orders.Where(o =>
            o.PaymentStatus == OrderPaymentStatus.Paid || o.PaymentStatus == OrderPaymentStatus.PartialRefund).ToList();

        var daily = paidOrders
            .GroupBy(o => o.CreatedAt.Date)
            .OrderBy(g => g.Key)
            .Select(g => new DailySalesDto
            {
                Date = g.Key.ToString("yyyy-MM-dd"),
                Revenue = g.Sum(x => Math.Max(0m, x.TotalAmount - x.RefundedAmount)),
                Orders = g.Count()
            })
            .ToList();

        var byCategory = paidOrders
            .SelectMany(o => o.Items)
            .GroupBy(i => i.Product?.Category?.Name ?? "Other")
            .Select(g => new CategoryRevenueDto
            {
                CategoryName = g.Key,
                Revenue = g.Sum(x => x.LineTotal),
                UnitsSold = g.Sum(x => x.Quantity)
            })
            .OrderByDescending(c => c.Revenue)
            .ToList();

        return new SalesReportDto
        {
            StartDate = start,
            EndDate = end,
            GrossRevenue = paidOrders.Sum(o => Math.Max(0m, o.TotalAmount - o.RefundedAmount)),
            TotalDiscount = paidOrders.Sum(o => o.DiscountAmount),
            TotalTax = paidOrders.Sum(o => o.TaxAmount),
            TotalShipping = paidOrders.Sum(o => o.ShippingCharge),
            TotalOrders = orders.Count,
            PaidOrders = paidOrders.Count,
            CancelledOrRefundedOrders = orders.Count(o =>
                o.Status == OrderStatus.Cancelled || o.Status == OrderStatus.Refunded),
            DailyBreakdown = daily,
            CategoryBreakdown = byCategory
        };
    }

    public async Task<PagedResult<AdminCustomerDto>> GetCustomersAsync(string? search, int page = 1, int pageSize = 15)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var customerUsers = await _userManager.GetUsersInRoleAsync("Customer");
        var customerIds = customerUsers.Select(u => u.Id).ToHashSet();

        var query = _db.Users
            .AsNoTracking()
            .Where(u => customerIds.Contains(u.Id));

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(u =>
                u.FullName.ToLower().Contains(term) ||
                (u.Email != null && u.Email.ToLower().Contains(term)));
        }

        var total = await query.CountAsync();
        var users = await query
            .OrderByDescending(u => u.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(u => new AdminCustomerDto
            {
                Id = u.Id,
                FullName = u.FullName,
                Email = u.Email ?? string.Empty,
                PhoneNumber = u.PhoneNumber,
                IsActive = u.IsActive,
                OrderCount = u.Orders.Count,
                TotalSpent = u.Orders
                    .Where(o => o.PaymentStatus == OrderPaymentStatus.Paid)
                    .Sum(o => (decimal?)o.TotalAmount) ?? 0m,
                CreatedAt = u.CreatedAt
            })
            .ToListAsync();

        return new PagedResult<AdminCustomerDto>
        {
            Items = users,
            Page = page,
            PageSize = pageSize,
            TotalCount = total
        };
    }

    public async Task<AdminCustomerDto> GetCustomerByIdAsync(Guid customerId)
    {
        var user = await _db.Users
            .AsNoTracking()
            .Include(u => u.Orders)
            .FirstOrDefaultAsync(u => u.Id == customerId)
            ?? throw new KeyNotFoundException("Customer not found.");

        return new AdminCustomerDto
        {
            Id = user.Id,
            FullName = user.FullName,
            Email = user.Email ?? string.Empty,
            PhoneNumber = user.PhoneNumber,
            IsActive = user.IsActive,
            OrderCount = user.Orders.Count,
            TotalSpent = user.Orders
                .Where(o => o.PaymentStatus == OrderPaymentStatus.Paid)
                .Sum(o => o.TotalAmount),
            CreatedAt = user.CreatedAt
        };
    }

    public async Task<AdminCustomerDto> ToggleCustomerStatusAsync(Guid customerId)
    {
        var user = await _db.Users.FindAsync(customerId)
            ?? throw new KeyNotFoundException("Customer not found.");

        user.IsActive = !user.IsActive;
        user.TokenVersion += 1;
        user.UpdatedAt = DateTime.UtcNow;

        if (!user.IsActive)
        {
            var activeTokens = await _db.RefreshTokens
                .Where(rt => rt.UserId == customerId && rt.RevokedAt == null)
                .ToListAsync();
            foreach (var rt in activeTokens)
            {
                rt.RevokedAt = DateTime.UtcNow;
                rt.RevocationReason = "Account deactivated by administrator";
            }
        }

        await _db.SaveChangesAsync();

        return await GetCustomerByIdAsync(customerId);
    }
}
