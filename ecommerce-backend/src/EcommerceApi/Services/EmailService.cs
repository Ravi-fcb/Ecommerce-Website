using System.Net;
using System.Net.Mail;
using EcommerceApi.Configuration;
using EcommerceApi.DTOs.Orders;
using EcommerceApi.Interfaces;
using Microsoft.Extensions.Options;

namespace EcommerceApi.Services;

public class EmailService : IEmailService
{
    private readonly EmailSettings _settings;
    private readonly ILogger<EmailService> _logger;
    private readonly IHostEnvironment _env;

    public EmailService(
        IOptions<EmailSettings> settings,
        ILogger<EmailService> logger,
        IHostEnvironment env)
    {
        _settings = settings.Value;
        _logger = logger;
        _env = env;
    }

    public async Task SendOrderConfirmationAsync(string toEmail, string customerName, OrderDto order)
    {
        var subject = $"Order Confirmed - {order.OrderNumber}";
        var body = $@"
Hi {customerName},

Thank you for your order! Your order {order.OrderNumber} has been confirmed.

Order Summary:
- Items: {order.Items.Sum(i => i.Quantity)}
- Subtotal: INR {order.Subtotal:N2}
- Discount: INR {order.DiscountAmount:N2}
- Tax: INR {order.TaxAmount:N2}
- Shipping: INR {order.ShippingCharge:N2}
- Total Paid: INR {order.TotalAmount:N2}

We will notify you once your order ships.
";
        await SendAsync(toEmail, subject, body);
    }

    public async Task SendOrderStatusChangedAsync(string toEmail, string customerName, OrderDto order)
    {
        var subject = $"Order {order.OrderNumber} Status Update: {order.Status}";
        var trackingInfo = string.IsNullOrWhiteSpace(order.TrackingNumber)
            ? ""
            : $"\nTracking Number: {order.TrackingNumber} ({order.Carrier ?? "Standard Carrier"})";

        var body = $@"
Hi {customerName},

The status of your order {order.OrderNumber} has been updated to: {order.Status}.
Payment Status: {order.PaymentStatus}{trackingInfo}

Thank you for shopping with us!
";
        await SendAsync(toEmail, subject, body);
    }

    public async Task SendLowStockAlertAsync(string productName, string sku, int currentStock)
    {
        var subject = $"[Inventory Alert] Low Stock: {productName} ({sku})";
        var body = $"Product '{productName}' (SKU: {sku}) is running low on stock. Remaining quantity: {currentStock}.";
        await SendAsync(_settings.FromAddress, subject, body);
    }

    private async Task SendAsync(string toEmail, string subject, string body)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(_settings.SmtpHost))
            {
                using var client = new SmtpClient(_settings.SmtpHost, _settings.SmtpPort)
                {
                    EnableSsl = _settings.EnableSsl,
                    Credentials = new NetworkCredential(_settings.SmtpUsername, _settings.SmtpPassword)
                };
                using var message = new MailMessage(_settings.FromAddress, toEmail, subject, body);
                await client.SendMailAsync(message);
                _logger.LogInformation("Email sent via SMTP to {To}: {Subject}", toEmail, subject);
                return;
            }

            // Local log fallback when SMTP is not configured
            var logDir = Path.Combine(_env.ContentRootPath, "App_Data", "email-logs");
            Directory.CreateDirectory(logDir);
            var logPath = Path.Combine(logDir, $"{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.txt");
            await File.WriteAllTextAsync(logPath, $"TO: {toEmail}\nSUBJECT: {subject}\nDATE: {DateTime.UtcNow:O}\n\n{body}");
            _logger.LogInformation("Email notification logged to {LogPath} for {To}: {Subject}", logPath, toEmail, subject);
        }
        catch (Exception ex)
        {
            // Email failure must never break order/payment transactions
            _logger.LogWarning(ex, "Failed to dispatch email notification to {To}: {Subject}", toEmail, subject);
        }
    }
}
