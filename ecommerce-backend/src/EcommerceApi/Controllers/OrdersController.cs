using EcommerceApi.Configuration;
using EcommerceApi.DTOs.Common;
using EcommerceApi.DTOs.Orders;
using EcommerceApi.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EcommerceApi.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class OrdersController : ControllerBase
{
    private readonly IOrderService _orderService;

    public OrdersController(IOrderService orderService)
    {
        _orderService = orderService;
    }

    [HttpPost("checkout")]
    public async Task<ActionResult<OrderDto>> Checkout([FromBody] CheckoutRequest request)
    {
        var order = await _orderService.CheckoutAsync(User.GetUserId(), request);
        return CreatedAtAction(nameof(GetOrder), new { id = order.Id }, order);
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<OrderDto>>> GetMyOrders([FromQuery] int page = 1, [FromQuery] int pageSize = 10)
    {
        return Ok(await _orderService.GetUserOrdersAsync(User.GetUserId(), page, pageSize));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<OrderDto>> GetOrder(Guid id)
    {
        return Ok(await _orderService.GetUserOrderByIdAsync(User.GetUserId(), id));
    }

    [HttpGet("track/{orderNumber}")]
    public async Task<ActionResult<OrderDto>> TrackOrder(string orderNumber)
    {
        return Ok(await _orderService.TrackOrderAsync(User.GetUserId(), orderNumber));
    }

    [HttpPost("{id:guid}/cancel")]
    public async Task<ActionResult<OrderDto>> CancelOrder(Guid id, [FromBody] CancelOrderRequest request)
    {
        return Ok(await _orderService.CancelOrderAsync(User.GetUserId(), id, request));
    }
}
