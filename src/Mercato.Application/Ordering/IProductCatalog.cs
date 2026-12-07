namespace Mercato.Application.Ordering;

/// <summary>
/// The Ordering module's question to the Catalog module. Owned by Ordering (the caller) and
/// implemented in Infrastructure with a query, so Ordering never touches Catalog's types (ADR-031).
/// </summary>
public interface IProductCatalog
{
    /// <summary>Returns the active product with this id, or null when it does not exist or is deactivated.</summary>
    public Task<CatalogProduct?> FindActiveAsync(Guid productId, CancellationToken cancellationToken);
}
