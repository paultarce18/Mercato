namespace Mercato.Application.Ordering.Carts.GetCart;

/// <summary>
/// The cart lines of one vendor with their subtotal (FR-CA-02). At checkout each of these
/// groups becomes one vendor order.
/// </summary>
public sealed record CartVendorGroupDto(Guid VendorId, IReadOnlyList<CartItemDto> Items, decimal Subtotal);
