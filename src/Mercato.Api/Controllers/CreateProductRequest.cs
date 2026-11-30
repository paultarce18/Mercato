namespace Mercato.Api.Controllers;

/// <summary>
/// The JSON body of POST api/v1/products. Until login exists (Phase 4) the vendor is named in
/// the body (ADR-030); afterwards it comes from the token and this field goes away.
/// </summary>
public sealed record CreateProductRequest(
    Guid VendorId,
    Guid CategoryId,
    string Name,
    string Description,
    string Sku,
    decimal Price,
    string? ImageUrl);
