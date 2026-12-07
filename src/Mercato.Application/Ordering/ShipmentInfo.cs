namespace Mercato.Application.Ordering;

/// <summary>
/// What the Ordering module gets back when a shipment was created: plain values, no Shipping type (TR-12).
/// </summary>
public sealed record ShipmentInfo(Guid ShipmentId, string TrackingNumber);
