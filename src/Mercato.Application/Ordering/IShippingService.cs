namespace Mercato.Application.Ordering;

/// <summary>
/// The Ordering module's request to the Shipping module. Owned by Ordering (the caller) and
/// implemented by Shipping (TR-12). It does no I/O, so it is not asynchronous: it creates a
/// tracked object, and the calling handler saves it together with the order.
/// </summary>
public interface IShippingService
{
    /// <summary>Creates the shipment for a vendor order with a newly generated tracking number (FR-SH-02).</summary>
    public ShipmentInfo CreateShipment(Guid vendorOrderId, Guid vendorId, DateTimeOffset shippedAt);
}
