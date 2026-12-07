using Mercato.Domain.Ordering.Enums;

namespace Mercato.Application.Ordering.Orders.GetOrder;

/// <summary>
/// One vendor's part of an order (FR-OR-03): its own status, items and subtotal.
/// Each vendor ships independently, so the customer sees a status per vendor order.
/// </summary>
public sealed record OrderVendorOrderDto(
    Guid VendorOrderId,
    Guid VendorId,
    VendorOrderStatus Status,
    decimal Subtotal,
    IReadOnlyList<OrderItemDto> Items);
