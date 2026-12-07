using MediatR;

namespace Mercato.Application.Ordering.VendorOrders.ShipVendorOrder;

/// <summary>
/// The message "this vendor has shipped its part of an order" (FR-SH-02). V1 has no pick and
/// pack steps: one action takes the vendor order from Pending to Shipped.
/// </summary>
public sealed record ShipVendorOrderCommand(Guid VendorId, Guid VendorOrderId) : IRequest<ShipVendorOrderResult>;
