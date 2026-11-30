namespace Mercato.Application.Inventory;

/// <summary>
/// What the Inventory module needs to know about products, which belong to the Catalog module.
/// Modules do not use each other's domain types (TR-12): Inventory owns this small port and
/// receives plain values. In the monolith it is implemented with a query; after an extraction
/// it could be an API call or a local copy fed by events, without changing the handlers.
/// </summary>
public interface IProductLookup
{
    /// <summary>Returns the vendor that owns this product, or null when the product does not exist.</summary>
    public Task<Guid?> FindVendorIdAsync(Guid productId, CancellationToken cancellationToken);
}
