namespace Mercato.Api.Controllers;

/// <summary>
/// The JSON body of PUT api/v1/products/{productId}/stock: the absolute number of units on hand.
/// </summary>
public sealed record SetStockRequest(int Quantity);
