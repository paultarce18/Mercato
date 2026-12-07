using MediatR;

namespace Mercato.Application.Ordering.Carts.RemoveCartItem;

/// <summary>
/// The message "this product should not be in this customer's cart" (FR-CA-01). Returns nothing.
/// It states the wanted end result, so it succeeds also when the product is not in the cart.
/// </summary>
public sealed record RemoveCartItemCommand(Guid CustomerId, Guid ProductId) : IRequest;
