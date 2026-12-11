using EcommerceApi.DTOs.Categories;
using EcommerceApi.DTOs.Common;
using EcommerceApi.DTOs.Products;

namespace EcommerceApi.Interfaces;

public interface IProductService
{
    Task<PagedResult<ProductDto>> GetProductsAsync(ProductQueryParams query);
    Task<ProductDto> GetProductByIdOrSlugAsync(string idOrSlug, bool includeInactive = false);
    Task<ProductDto> CreateProductAsync(UpsertProductRequest request);
    Task<ProductDto> UpdateProductAsync(Guid id, UpsertProductRequest request);
    Task DeleteProductAsync(Guid id);
    Task<ProductDto> UpdateInventoryAsync(Guid id, UpdateInventoryRequest request);
    Task<IReadOnlyList<ProductDto>> GetLowStockProductsAsync();
    Task<string> UploadProductImageAsync(Guid id, IFormFile file, string baseUrl);
}

public interface ICategoryService
{
    Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync(bool includeInactive = false);
    Task<CategoryDto> GetCategoryByIdAsync(Guid id);
    Task<CategoryDto> CreateCategoryAsync(UpsertCategoryRequest request);
    Task<CategoryDto> UpdateCategoryAsync(Guid id, UpsertCategoryRequest request);
    Task DeleteCategoryAsync(Guid id);
}
