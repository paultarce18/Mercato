using Mercato.Application.Catalog.Products.GetProductById;

namespace Mercato.Application.Catalog.Products;

/// <summary>
/// Port for reading products. Application declares what it needs;
/// Infrastructure implements it with EF Core (TR-03).
/// </summary>
public interface IProductQueries
{
    /// <summary>Returns the active product with this id, or null when there is none.</summary>
    public Task<ProductDto?> GetByIdAsync(Guid productId, CancellationToken cancellationToken);
}
