using MediatR;

namespace Mercato.Application.Catalog.Products.GetProductById;

/// <summary>
/// The message "give me the active product with this id" (FR-CT-03).
/// Returns null when no such product exists or it is deactivated.
/// </summary>
public sealed record GetProductByIdQuery(Guid ProductId) : IRequest<ProductDto?>;
