namespace Mercato.Application.Ordering.Carts.Checkout;

/// <summary>
/// What the customer gets back after checkout: the id for later requests and the number to show.
/// </summary>
public sealed record CheckoutResult(Guid OrderId, string OrderNumber);
