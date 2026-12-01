namespace Mercato.Application.Ordering;

/// <summary>
/// The Ordering module's request to the Inventory module. Owned by Ordering (the caller) and
/// implemented by Inventory, so Ordering never touches <c>InventoryItem</c> (TR-12).
/// The methods change tracked objects only; the caller saves, so the stock change and the cart
/// change are written in one transaction.
/// </summary>
public interface IStockReservation
{
    /// <summary>
    /// Makes the cart's hold on this product exactly <paramref name="quantity"/> units (FR-IN-02).
    /// An earlier hold of the same cart on the same product is replaced.
    /// </summary>
    /// <returns>The moment the hold expires.</returns>
    /// <exception cref="Mercato.Domain.Inventory.InsufficientStockException">
    /// Not enough stock is available, or the product has no stock record yet. Mapped to HTTP 409.
    /// </exception>
    public Task<DateTimeOffset> HoldAsync(
        Guid productId,
        Guid cartId,
        int quantity,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    /// <summary>
    /// Drops the cart's hold on this product, so the units are available to others at once.
    /// Does nothing when there is no such hold or the product has no stock record.
    /// </summary>
    public Task ReleaseHoldAsync(Guid productId, Guid cartId, CancellationToken cancellationToken);
}
