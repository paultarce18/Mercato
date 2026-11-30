using Mercato.Application.Catalog.Products;
using Mercato.Domain.Catalog;
using Microsoft.EntityFrameworkCore;

namespace Mercato.Infrastructure.Persistence.Repositories;

/// <summary>
/// Adapter for <see cref="IProductRepository"/>: stores products through EF Core.
/// </summary>
internal sealed class ProductRepository : IProductRepository
{
    private readonly MercatoDbContext dbContext;

    public ProductRepository(MercatoDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public void Add(Product product)
    {
        // Starts tracking the product as "new". Nothing is written until SaveChangesAsync.
        dbContext.Products.Add(product);
    }

    public Task<Product?> GetByIdAsync(Guid productId, CancellationToken cancellationToken)
    {
        // No Select and no IsActive filter: the whole aggregate is loaded and tracked,
        // because the caller is about to change it. A vendor must be able to edit a deactivated product.
        return dbContext.Products.FirstOrDefaultAsync(product => product.Id == productId, cancellationToken);
    }
}
