using MediatR;

namespace Mercato.Application.Catalog.Products.SetProductActive;

/// <summary>
/// The message "show or hide this product" (FR-CT-01). Deactivating hides the product from the
/// shop and is reversible; products are never deleted (BR-12). Returns nothing.
/// </summary>
public sealed record SetProductActiveCommand(Guid ProductId, bool IsActive) : IRequest;
