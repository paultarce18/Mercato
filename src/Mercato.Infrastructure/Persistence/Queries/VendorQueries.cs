using Mercato.Application.Catalog.Vendors;
using Microsoft.EntityFrameworkCore;

namespace Mercato.Infrastructure.Persistence.Queries;

/// <summary>
/// Adapter for <see cref="IVendorQueries"/>: reads vendors with EF Core.
/// </summary>
internal sealed class VendorQueries : IVendorQueries
{
    private readonly MercatoDbContext dbContext;

    public VendorQueries(MercatoDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public Task<bool> ExistsActiveAsync(Guid vendorId, CancellationToken cancellationToken)
    {
        // AnyAsync becomes "SELECT CASE WHEN EXISTS (...)": the database stops at the first match
        // and returns one bit, not a row.
        return dbContext.Vendors.AnyAsync(vendor => vendor.Id == vendorId && vendor.IsActive, cancellationToken);
    }
}
