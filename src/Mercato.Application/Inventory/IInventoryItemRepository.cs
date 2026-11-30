using Mercato.Domain.Inventory;

namespace Mercato.Application.Inventory;

/// <summary>
/// Port for loading and storing stock records (TR-13: one repository per aggregate root).
/// </summary>
public interface IInventoryItemRepository
{
    /// <summary>
    /// Returns the stock record of this product together with its holds, or null when the product
    /// has none yet. The item is tracked: changes are written at the next save.
    /// </summary>
    public Task<InventoryItem?> GetByProductIdAsync(Guid productId, CancellationToken cancellationToken);

    /// <summary>Marks a new stock record to be inserted at the next save.</summary>
    public void Add(InventoryItem inventoryItem);
}
