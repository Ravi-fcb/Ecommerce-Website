using EcommerceApi.DTOs.Common;
using EcommerceApi.DTOs.Products;
using EcommerceApi.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace EcommerceApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProductsController : ControllerBase
{
    private readonly IProductService _productService;

    public ProductsController(IProductService productService)
    {
        _productService = productService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<ProductDto>>> GetProducts([FromQuery] ProductQueryParams query)
    {
        query.IncludeInactive = false;
        return Ok(await _productService.GetProductsAsync(query));
    }

    [HttpGet("{idOrSlug}")]
    public async Task<ActionResult<ProductDto>> GetProduct(string idOrSlug)
    {
        return Ok(await _productService.GetProductByIdOrSlugAsync(idOrSlug, includeInactive: false));
    }
}
