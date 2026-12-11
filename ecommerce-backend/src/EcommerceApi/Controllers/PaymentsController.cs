using EcommerceApi.Configuration;
using EcommerceApi.DTOs.Common;
using EcommerceApi.DTOs.Orders;
using EcommerceApi.DTOs.Payments;
using EcommerceApi.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EcommerceApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PaymentsController : ControllerBase
{
    private readonly IPaymentService _paymentService;
    private readonly IHostEnvironment _env;

    public PaymentsController(IPaymentService paymentService, IHostEnvironment env)
    {
        _paymentService = paymentService;
        _env = env;
    }

    [Authorize]
    [HttpPost("razorpay/create-order")]
    public async Task<ActionResult<CreateRazorpayOrderResponse>> CreateRazorpayOrder([FromBody] CreateRazorpayOrderRequest request)
    {
        return Ok(await _paymentService.CreateRazorpayOrderAsync(User.GetUserId(), request.OrderId));
    }

    [Authorize]
    [HttpPost("razorpay/verify")]
    public async Task<ActionResult<OrderDto>> VerifyPayment([FromBody] VerifyRazorpayPaymentRequest request)
    {
        return Ok(await _paymentService.VerifyPaymentAsync(User.GetUserId(), request));
    }

    [Authorize]
    [HttpPost("razorpay/failure")]
    public async Task<ActionResult<ApiMessageResponse>> RecordFailure([FromBody] RecordPaymentFailureRequest request)
    {
        await _paymentService.RecordPaymentFailureAsync(User.GetUserId(), request);
        return Ok(new ApiMessageResponse { Message = "Payment failure recorded. You may retry payment." });
    }

    [Authorize]
    [HttpPost("razorpay/mock-complete")]
    public ActionResult<object> GenerateMockPaymentDetails([FromBody] SimulateMockPaymentSignatureRequest request)
    {
        if (!_env.IsDevelopment())
            return NotFound();

        var paymentId = $"pay_mock_{Guid.NewGuid():N}"[..22];
        var signature = _paymentService.GenerateMockSignature(request.RazorpayOrderId, paymentId);
        return Ok(new
        {
            razorpayOrderId = request.RazorpayOrderId,
            razorpayPaymentId = paymentId,
            razorpaySignature = signature
        });
    }

    [AllowAnonymous]
    [HttpPost("razorpay/webhook")]
    public async Task<IActionResult> RazorpayWebhook()
    {
        using var reader = new StreamReader(Request.Body);
        var rawBody = await reader.ReadToEndAsync();
        var signature = Request.Headers["X-Razorpay-Signature"].FirstOrDefault() ?? string.Empty;
        var eventId = Request.Headers["X-Razorpay-Event-Id"].FirstOrDefault();

        await _paymentService.HandleWebhookAsync(rawBody, signature, eventId);
        return Ok(new { status = "ok" });
    }
}
