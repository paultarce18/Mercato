using Mercato.Application.Ordering;
using Microsoft.EntityFrameworkCore;

namespace Mercato.Infrastructure.Persistence.Queries;

/// <summary>
/// Adapter for <see cref="IProductCatalog"/>: answers the Ordering module's question about a
/// product with a query on the catalog tables. Only plain values cross the module boundary.
/// </summary>
internal sealed class ProductCatalog : IProductCatalog
{
    private readonly MercatoDbContext dbContext;

    public ProductCatalog(MercatoDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public Task<CatalogProduct?> FindActiveAsync(Guid productId, CancellationToken cancellationToken)
    {
        // A deactivated product cannot be put in a cart, so it is treated like a missing one.
        return dbContext.Products
            .Where(product => product.Id == productId && product.IsActive)
            .Select(product => new CatalogProduct(
                product.Id,
                product.VendorId,
                product.Name,
                product.Price.Amount,
                product.Price.Currency))
            .FirstOrDefaultAsync(cancellationToken);
    }
}
