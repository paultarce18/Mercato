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
}
