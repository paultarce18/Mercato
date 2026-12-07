namespace Mercato.Application.Catalog.Products.GetProductById;

/// <summary>
/// What the API returns for one product. A plain data shape: the Product aggregate itself
/// never leaves the application (LearningProcess §7.1).
/// </summary>
public sealed record ProductDto(
    Guid Id,
    Guid VendorId,
    Guid CategoryId,
    string Name,
    string Description,
    string Sku,
    decimal Price,
    string Currency,
    string? ImageUrl);
