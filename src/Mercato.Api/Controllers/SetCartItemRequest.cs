namespace Mercato.Api.Controllers;

/// <summary>
/// The JSON body of PUT api/v1/customers/{customerId}/cart/items/{productId}: the quantity the
/// cart should contain. Customer and product come from the URL; the price is never sent by the client.
/// </summary>
public sealed record SetCartItemRequest(int Quantity);
