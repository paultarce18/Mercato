using Mercato.Application.Catalog.Products;
using Mercato.Application.Catalog.Products.GetProductById;
using Microsoft.EntityFrameworkCore;

namespace Mercato.Infrastructure.Persistence.Queries;

/// <summary>
/// Adapter for <see cref="IProductQueries"/>: reads products with EF Core projections.
/// </summary>
internal sealed class ProductQueries : IProductQueries
{
    private readonly MercatoDbContext dbContext;

    public ProductQueries(MercatoDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public Task<ProductDto?> GetByIdAsync(Guid productId, CancellationToken cancellationToken)
    {
        // Select(...) makes EF read only these columns and build the DTO directly.
        // No Product object is created, so nothing is tracked for saving.
        return dbContext.Products
            .Where(product => product.Id == productId && product.IsActive)
            .Select(product => new ProductDto(
                product.Id,
                product.VendorId,
                product.CategoryId,
                product.Name,
                product.Description,
                product.Sku,
                product.Price.Amount,
                product.Price.Currency,
                product.ImageUrl))
            .FirstOrDefaultAsync(cancellationToken);
    }
}
