using MediatR;

namespace Mercato.Application.Ordering.Carts.SetCartItem;

/// <summary>
/// The message "this customer's cart should contain exactly this many units of this product"
/// (FR-CA-01). It covers both adding a product and changing its quantity. Returns nothing.
/// </summary>
public sealed record SetCartItemCommand(Guid CustomerId, Guid ProductId, int Quantity) : IRequest;
