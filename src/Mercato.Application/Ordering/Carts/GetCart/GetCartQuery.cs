using MediatR;

namespace Mercato.Application.Ordering.Carts.GetCart;

/// <summary>
/// The message "show this customer's active cart" (FR-CA-02, FR-CA-04). Always returns a cart:
/// an empty one when the customer has none.
/// </summary>
public sealed record GetCartQuery(Guid CustomerId) : IRequest<CartDto>;
