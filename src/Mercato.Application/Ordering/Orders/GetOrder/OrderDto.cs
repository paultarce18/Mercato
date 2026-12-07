using Mercato.Domain.Ordering.Enums;

namespace Mercato.Application.Ordering.Orders.GetOrder;

/// <summary>
/// One order in full: header, shipping address and the vendor orders with their items (FR-OR-04).
/// </summary>
public sealed record OrderDto(
    Guid OrderId,
    string OrderNumber,
    OrderStatus Status,
    decimal Total,
    string Currency,
    DateTimeOffset PlacedAt,
    ShippingAddressDto ShippingAddress,
    IReadOnlyList<OrderVendorOrderDto> VendorOrders);
