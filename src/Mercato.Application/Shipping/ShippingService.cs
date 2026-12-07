using System.Globalization;
using Mercato.Application.Ordering;
using Mercato.Domain.Shipping;

namespace Mercato.Application.Shipping;

/// <summary>
/// The Shipping module's answer to <see cref="IShippingService"/>: creates the shipment and its
/// tracking number. It never saves; the calling handler does. A second shipment for the same
/// vendor order is impossible: the state machine refuses it, and a unique index backs that up (ADR-021).
/// </summary>
internal sealed class ShippingService : IShippingService
{
    private const int TrackingNumberRandomLength = 12;

    private readonly IShipmentRepository shipmentRepository;

    public ShippingService(IShipmentRepository shipmentRepository)
    {
        this.shipmentRepository = shipmentRepository;
    }

    public ShipmentInfo CreateShipment(Guid vendorOrderId, Guid vendorId, DateTimeOffset shippedAt)
    {
        // A real courier would issue this number; V1 invents one (external systems are simulated).
        string trackingNumber = "TRK-" + Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture)[..TrackingNumberRandomLength].ToUpperInvariant();

        Shipment shipment = Shipment.Create(vendorOrderId, vendorId, trackingNumber, shippedAt);
        shipmentRepository.Add(shipment);

        return new ShipmentInfo(shipment.Id, shipment.TrackingNumber);
    }
}
