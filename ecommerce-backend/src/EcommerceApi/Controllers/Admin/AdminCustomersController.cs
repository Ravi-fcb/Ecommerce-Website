using EcommerceApi.DTOs.Admin;
using EcommerceApi.DTOs.Common;
using EcommerceApi.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EcommerceApi.Controllers.Admin;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/admin/customers")]
public class AdminCustomersController : ControllerBase
{
    private readonly IAdminAnalyticsService _analyticsService;

    public AdminCustomersController(IAdminAnalyticsService analyticsService)
    {
        _analyticsService = analyticsService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<AdminCustomerDto>>> GetCustomers(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15)
    {
        return Ok(await _analyticsService.GetCustomersAsync(search, page, pageSize));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AdminCustomerDto>> GetCustomer(Guid id)
    {
        return Ok(await _analyticsService.GetCustomerByIdAsync(id));
    }

    [HttpPatch("{id:guid}/toggle-status")]
    public async Task<ActionResult<AdminCustomerDto>> ToggleStatus(Guid id)
    {
        return Ok(await _analyticsService.ToggleCustomerStatusAsync(id));
    }
}
