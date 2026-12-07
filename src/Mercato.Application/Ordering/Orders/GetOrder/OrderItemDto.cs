namespace Mercato.Application.Ordering.Orders.GetOrder;

/// <summary>
/// One purchased product. Name and unit price are the values frozen at checkout (BR-04),
/// not the product's current ones.
/// </summary>
public sealed record OrderItemDto(Guid ProductId, string ProductName, decimal UnitPrice, int Quantity, decimal LineTotal);
