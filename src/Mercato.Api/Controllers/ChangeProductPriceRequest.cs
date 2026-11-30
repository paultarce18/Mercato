namespace Mercato.Api.Controllers;

/// <summary>
/// The JSON body of PUT api/v1/products/{productId}/price.
/// </summary>
public sealed record ChangeProductPriceRequest(decimal Price);
