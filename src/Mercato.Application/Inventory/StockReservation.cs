using Mercato.Application.Ordering;
using Mercato.Domain.Inventory;

namespace Mercato.Application.Inventory;

/// <summary>
/// The Inventory module's answer to <see cref="IStockReservation"/>: it loads its own aggregate
/// and calls the domain method that holds the rule. Ordering sees only the interface (TR-12).
/// It never saves; the calling handler does, so both modules' changes share one transaction.
/// </summary>
internal sealed class StockReservation : IStockReservation
{
    private readonly IInventoryItemRepository inventoryItemRepository;

    public StockReservation(IInventoryItemRepository inventoryItemRepository)
    {
        this.inventoryItemRepository = inventoryItemRepository;
    }

    public async Task<DateTimeOffset> HoldAsync(
        Guid productId,
        Guid cartId,
        int quantity,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        // A product whose vendor never set any stock has no record: nothing is available.
        InventoryItem inventoryItem = await inventoryItemRepository.GetByProductIdAsync(productId, cancellationToken).ConfigureAwait(false)
            ?? throw new InsufficientStockException(productId, quantity, 0);

        // The rule lives in the aggregate: available = on hand - reserved - active holds of other carts.
        // Throws InsufficientStockException when the quantity does not fit.
        inventoryItem.Hold(cartId, quantity, now);

        return now + InventoryItem.HoldDuration;
    }

    public async Task ReleaseHoldAsync(Guid productId, Guid cartId, CancellationToken cancellationToken)
    {
        InventoryItem? inventoryItem = await inventoryItemRepository.GetByProductIdAsync(productId, cancellationToken).ConfigureAwait(false);

        // No stock record means there can be no hold: nothing to release.
        // ReleaseHold itself is a no-op when this cart holds nothing, so the caller need not check.
        inventoryItem?.ReleaseHold(cartId);
    }

    public async Task ConfirmAsync(Guid productId, Guid cartId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        // Without a stock record there can be no hold to confirm.
        InventoryItem inventoryItem = await inventoryItemRepository.GetByProductIdAsync(productId, cancellationToken).ConfigureAwait(false)
            ?? throw new StockHoldNotFoundException(productId, cartId);

        // Removes the hold and adds its quantity to Reserved. Throws StockHoldNotFoundException
        // when the hold has expired in the meantime (BR-06).
        inventoryItem.ConvertHoldToReservation(cartId, now);
    }

    public async Task ShipAsync(Guid productId, int quantity, CancellationToken cancellationToken)
    {
        // An ordered product always has a stock record: its units were reserved at checkout.
        // A missing record is therefore corrupt data, not a user error.
        InventoryItem inventoryItem = await inventoryItemRepository.GetByProductIdAsync(productId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Product {productId} has reserved units but no stock record.");

        inventoryItem.Ship(quantity);
    }
}
