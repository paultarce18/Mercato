using MediatR;

namespace Mercato.Application.Ordering.Carts.Checkout;

/// <summary>
/// The message "turn this customer's cart into an order and ship it to this address"
/// (FR-OR-01, FR-OR-02). The payment method is implicit in V1: a simulated card.
/// </summary>
public sealed record CheckoutCommand(
    Guid CustomerId,
    string Recipient,
    string Street,
    string PostalCode,
    string City,
    string Country) : IRequest<CheckoutResult>;
