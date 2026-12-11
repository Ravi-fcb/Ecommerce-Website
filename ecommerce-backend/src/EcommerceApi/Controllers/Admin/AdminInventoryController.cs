using EcommerceApi.DTOs.Common;
using EcommerceApi.DTOs.Products;
using EcommerceApi.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EcommerceApi.Controllers.Admin;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/admin/inventory")]
public class AdminInventoryController : ControllerBase
{
    private readonly IProductService _productService;

    public AdminInventoryController(IProductService productService)
    {
        _productService = productService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<ProductDto>>> GetInventory([FromQuery] ProductQueryParams query)
    {
        query.IncludeInactive = true;
        return Ok(await _productService.GetProductsAsync(query));
    }

    [HttpGet("low-stock")]
    public async Task<ActionResult<IReadOnlyList<ProductDto>>> GetLowStock()
    {
        return Ok(await _productService.GetLowStockProductsAsync());
    }

    [HttpPatch("{productId:guid}")]
    public async Task<ActionResult<ProductDto>> UpdateStock(Guid productId, [FromBody] UpdateInventoryRequest request)
    {
        return Ok(await _productService.UpdateInventoryAsync(productId, request));
    }
}
