using Mercato.Domain.Catalog;

namespace Mercato.Application.Catalog.Products;

/// <summary>
/// Port for storing products (TR-13: one repository per aggregate root).
/// It only has the methods a handler really calls; more are added when a use case needs them.
/// </summary>
public interface IProductRepository
{
    /// <summary>Marks a new product to be inserted at the next save. Does not touch the database itself.</summary>
    public void Add(Product product);

    /// <summary>
    /// Returns the product with this id, active or not, or null when there is none.
    /// The product is tracked: changes made to it are written at the next save.
    /// </summary>
    public Task<Product?> GetByIdAsync(Guid productId, CancellationToken cancellationToken);
}
