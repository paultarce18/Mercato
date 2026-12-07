using Mercato.Domain.Ordering.Enums;

namespace Mercato.Application.Ordering.Orders.ListOrders;

/// <summary>
/// One order as shown in the customer's order history: a summary line, no items.
/// The status is an enum here and leaves the API as text ("Paid"), see Program.cs.
/// </summary>
public sealed record OrderListItemDto(
    Guid OrderId,
    string OrderNumber,
    OrderStatus Status,
    decimal Total,
    string Currency,
    DateTimeOffset PlacedAt,
    int VendorOrderCount);
