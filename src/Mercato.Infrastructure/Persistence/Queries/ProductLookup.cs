using Mercato.Application.Inventory;
using Microsoft.EntityFrameworkCore;

namespace Mercato.Infrastructure.Persistence.Queries;

/// <summary>
/// Adapter for <see cref="IProductLookup"/>: answers the Inventory module's questions about
/// products with a query on the catalog tables. Only plain values cross the module boundary.
/// </summary>
internal sealed class ProductLookup : IProductLookup
{
    private readonly MercatoDbContext dbContext;

    public ProductLookup(MercatoDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public Task<Guid?> FindVendorIdAsync(Guid productId, CancellationToken cancellationToken)
    {
        // The cast to Guid? makes "no row" come back as null instead of an empty Guid.
        return dbContext.Products
            .Where(product => product.Id == productId)
            .Select(product => (Guid?)product.VendorId)
            .FirstOrDefaultAsync(cancellationToken);
    }
}
