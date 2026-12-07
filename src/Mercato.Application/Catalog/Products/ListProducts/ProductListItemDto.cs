namespace Mercato.Application.Catalog.Products.ListProducts;

/// <summary>
/// A product as shown in a list: fewer fields than <c>ProductDto</c>, because a list
/// does not need the description. Each read gets the shape it needs.
/// </summary>
public sealed record ProductListItemDto(
    Guid Id,
    Guid VendorId,
    Guid CategoryId,
    string Name,
    decimal Price,
    string Currency,
    string? ImageUrl);
