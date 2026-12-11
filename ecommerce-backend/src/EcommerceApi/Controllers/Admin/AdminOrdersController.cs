using EcommerceApi.DTOs.Admin;
using EcommerceApi.DTOs.Common;
using EcommerceApi.DTOs.Orders;
using EcommerceApi.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EcommerceApi.Controllers.Admin;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/admin/orders")]
public class AdminOrdersController : ControllerBase
{
    private readonly IOrderService _orderService;
    private readonly IPaymentService _paymentService;

    public AdminOrdersController(IOrderService orderService, IPaymentService paymentService)
    {
        _orderService = orderService;
        _paymentService = paymentService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<OrderDto>>> GetOrders([FromQuery] OrderQueryParams query)
    {
        return Ok(await _orderService.GetAllOrdersAsync(query));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<OrderDto>> GetOrder(Guid id)
    {
        return Ok(await _orderService.GetOrderByIdAdminAsync(id));
    }

    [HttpPatch("{id:guid}/status")]
    public async Task<ActionResult<OrderDto>> UpdateStatus(Guid id, [FromBody] UpdateOrderStatusRequest request)
    {
        return Ok(await _orderService.UpdateOrderStatusAsync(id, request));
    }

    [HttpPost("{id:guid}/refund")]
    public async Task<ActionResult<OrderDto>> RefundOrder(Guid id, [FromBody] RefundOrderRequest request)
    {
        return Ok(await _paymentService.RefundOrderAsync(id, request));
    }
}
