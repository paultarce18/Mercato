using MediatR;

namespace Mercato.Application.Inventory.SetStock;

/// <summary>
/// The message "this product now has this many units on hand" (FR-IN-01). Returns nothing.
/// It sets the absolute number; it does not add to the current one.
/// </summary>
public sealed record SetStockCommand(Guid ProductId, int Quantity) : IRequest;
