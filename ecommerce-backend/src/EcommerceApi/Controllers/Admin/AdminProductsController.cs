using EcommerceApi.DTOs.Common;
using EcommerceApi.DTOs.Products;
using EcommerceApi.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EcommerceApi.Controllers.Admin;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/admin/products")]
public class AdminProductsController : ControllerBase
{
    private readonly IProductService _productService;
    private readonly IFileStorageService _fileStorageService;

    public AdminProductsController(IProductService productService, IFileStorageService fileStorageService)
    {
        _productService = productService;
        _fileStorageService = fileStorageService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<ProductDto>>> GetProducts([FromQuery] ProductQueryParams query)
    {
        query.IncludeInactive = true;
        return Ok(await _productService.GetProductsAsync(query));
    }

    [HttpPost]
    public async Task<ActionResult<ProductDto>> CreateProduct([FromBody] UpsertProductRequest request)
    {
        var created = await _productService.CreateProductAsync(request);
        return CreatedAtAction(nameof(GetProducts), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ProductDto>> UpdateProduct(Guid id, [FromBody] UpsertProductRequest request)
    {
        return Ok(await _productService.UpdateProductAsync(id, request));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteProduct(Guid id)
    {
        await _productService.DeleteProductAsync(id);
        return NoContent();
    }

    [HttpPost("{id:guid}/image")]
    public async Task<ActionResult<object>> UploadProductImage(Guid id, IFormFile file)
    {
        var url = await _productService.UploadProductImageAsync(id, file, string.Empty);
        return Ok(new { imageUrl = url });
    }

    [HttpPost("upload-image")]
    public async Task<ActionResult<object>> UploadStandaloneImage(IFormFile file)
    {
        var url = await _fileStorageService.SaveProductImageAsync(file, string.Empty);
        return Ok(new { imageUrl = url });
    }
}
