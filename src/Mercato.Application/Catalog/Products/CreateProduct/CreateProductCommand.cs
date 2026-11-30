using MediatR;

namespace Mercato.Application.Catalog.Products.CreateProduct;

/// <summary>
/// The message "create a product for this vendor" (FR-CT-01, FR-CT-02). Returns the id of the new product.
/// The price is a plain amount; V1 is single-currency, so the handler turns it into EUR (BR-13).
/// </summary>
public sealed record CreateProductCommand(
    Guid VendorId,
    Guid CategoryId,
    string Name,
    string Description,
    string Sku,
    decimal Price,
    string? ImageUrl) : IRequest<Guid>;
