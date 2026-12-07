namespace Mercato.Application.Ordering.VendorOrders.ShipVendorOrder;

/// <summary>
/// What the vendor gets back: the shipment and the tracking number to hand to the customer.
/// </summary>
public sealed record ShipVendorOrderResult(Guid ShipmentId, string TrackingNumber);
