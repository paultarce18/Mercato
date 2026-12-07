using MediatR;

namespace Mercato.Application.Catalog.Products.UpdateProduct;

/// <summary>
/// The message "change the descriptive data of this product" (FR-CT-01). Returns nothing.
/// Vendor, SKU and price are not part of it: the first two never change, the price has its own use case.
/// </summary>
public sealed record UpdateProductCommand(
    Guid ProductId,
    Guid CategoryId,
    string Name,
    string Description,
    string? ImageUrl) : IRequest;
