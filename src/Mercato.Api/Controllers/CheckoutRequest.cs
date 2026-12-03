namespace Mercato.Api.Controllers;

/// <summary>
/// The JSON body of POST api/v1/customers/{customerId}/cart/checkout: the shipping address.
/// What is bought and at which price is not in the body; the server takes both from the cart.
/// </summary>
public sealed record CheckoutRequest(string Recipient, string Street, string PostalCode, string City, string Country);
