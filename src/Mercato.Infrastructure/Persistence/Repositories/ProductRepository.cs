using Mercato.Application.Catalog.Products;
using Mercato.Domain.Catalog;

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
}
