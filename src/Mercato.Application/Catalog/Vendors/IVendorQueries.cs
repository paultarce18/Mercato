namespace Mercato.Application.Catalog.Vendors;

/// <summary>
/// Port for reading vendors; implemented in Infrastructure with EF Core (ADR-028).
/// </summary>
public interface IVendorQueries
{
    /// <summary>True when a vendor with this id exists and is active.</summary>
    public Task<bool> ExistsActiveAsync(Guid vendorId, CancellationToken cancellationToken);
}
