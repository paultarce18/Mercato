using MediatR;

namespace Mercato.Application.Catalog.Products.ChangeProductPrice;

/// <summary>
/// The message "set a new price for this product" (FR-CT-01). Returns nothing.
/// The new price applies to future carts and orders only; placed orders keep theirs (BR-04).
/// </summary>
public sealed record ChangeProductPriceCommand(Guid ProductId, decimal Price) : IRequest;
