using Mercato.Application.Catalog.Vendors;
using Mercato.Domain.Catalog;

namespace Mercato.Infrastructure.Persistence.Repositories;

/// <summary>
/// Adapter for <see cref="IVendorRepository"/>: stores vendors through EF Core.
/// </summary>
internal sealed class VendorRepository : IVendorRepository
{
    private readonly MercatoDbContext dbContext;

    public VendorRepository(MercatoDbContext dbContext) // MercatoDbContext is the unit of work. It is injected by DI, and it is scoped to the request. The same instance is injected into all repositories and the handler, so they all share the same unit of work. Is is created by DI in Program.cs, and disposed at the end of the request.
    {
        this.dbContext = dbContext;
    }

    public void Add(Vendor vendor)
    {
        // Starts tracking the vendor as "new". Nothing is written until SaveChangesAsync.
        dbContext.Vendors.Add(vendor);
    }
}
