using Mercato.Domain.Shipping;

namespace Mercato.Application.Shipping;

/// <summary>
/// Port for storing shipments (TR-13: one repository per aggregate root).
/// </summary>
public interface IShipmentRepository
{
    /// <summary>Marks a new shipment to be inserted at the next save.</summary>
    public void Add(Shipment shipment);
}
