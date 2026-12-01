namespace Mercato.Application.Ordering.Carts.GetCart;

/// <summary>
/// One line of the cart as the API returns it. LineTotal and IsHoldExpired are calculated when
/// the cart is read; neither is stored.
/// </summary>
public sealed record CartItemDto(
    Guid ProductId,
    string ProductName,
    decimal UnitPrice,
    int Quantity,
    decimal LineTotal,
    DateTimeOffset HoldExpiresAt,
    bool IsHoldExpired);
