using Mercato.Application.Shipping;
using Mercato.Domain.Shipping;

namespace Mercato.Infrastructure.Persistence.Repositories;

/// <summary>
/// Adapter for <see cref="IShipmentRepository"/>: stores shipments through EF Core.
/// </summary>
internal sealed class ShipmentRepository : IShipmentRepository
{
    private readonly MercatoDbContext dbContext;

    public ShipmentRepository(MercatoDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public void Add(Shipment shipment)
    {
        // Starts tracking the shipment as "new". Nothing is written until SaveChangesAsync.
        dbContext.Shipments.Add(shipment);
    }
}
