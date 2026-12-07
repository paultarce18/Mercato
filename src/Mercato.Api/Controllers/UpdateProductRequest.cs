namespace Mercato.Api.Controllers;

/// <summary>
/// The JSON body of PUT api/v1/products/{productId}. The product id is not in the body:
/// it comes from the URL, which is what identifies the resource.
/// </summary>
public sealed record UpdateProductRequest(Guid CategoryId, string Name, string Description, string? ImageUrl);
