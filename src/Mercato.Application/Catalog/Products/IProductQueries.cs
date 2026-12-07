using Mercato.Application.Catalog.Products.GetProductById;
using Mercato.Application.Catalog.Products.ListProducts;
using Mercato.Application.Common.Models;

namespace Mercato.Application.Catalog.Products;

/// <summary>
/// Port for reading products. Application declares what it needs;
/// Infrastructure implements it with EF Core (TR-03).
/// </summary>
public interface IProductQueries
{
    /// <summary>Returns the active product with this id, or null when there is none.</summary>
    public Task<ProductDto?> GetByIdAsync(Guid productId, CancellationToken cancellationToken);

    /// <summary>
    /// Returns one page of active products, sorted by name. <paramref name="search"/> matches
    /// products whose name contains the text; a null filter is not applied.
    /// </summary>
    public Task<PagedResult<ProductListItemDto>> ListAsync(
        string? search,
        Guid? categoryId,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    /// <summary>True when this vendor already has a product with this SKU (active or not).</summary>
    public Task<bool> SkuExistsAsync(Guid vendorId, string sku, CancellationToken cancellationToken);
}
