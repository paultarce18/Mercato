namespace Mercato.Application.Ordering.Orders.GetOrder;

/// <summary>
/// Where the order is shipped to, as the API returns it.
/// </summary>
public sealed record ShippingAddressDto(string Recipient, string Street, string PostalCode, string City, string Country);
