using Mercato.Domain.Common;

namespace Mercato.Application.Ordering.Carts.GetCart;

/// <summary>
/// A customer's cart shaped for the screen: lines grouped by vendor, with subtotals and a grand
/// total (FR-CA-02). The tables are flat; this nested shape exists only in the response.
/// </summary>
public sealed record CartDto(
    Guid? CartId,
    IReadOnlyList<CartVendorGroupDto> Vendors,
    decimal Total,
    string Currency,
    bool HasExpiredItems)
{
    /// <summary>
    /// What a customer without a cart sees: an empty cart, not an error. CartId is null because
    /// no cart row exists yet; it is created when the first item is added.
    /// </summary>
    public static CartDto Empty { get; } = new(null, [], 0m, Money.DefaultCurrency, false);
}
