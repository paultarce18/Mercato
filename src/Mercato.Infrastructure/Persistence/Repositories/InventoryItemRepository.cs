using Mercato.Application.Inventory;
using Mercato.Domain.Inventory;
using Microsoft.EntityFrameworkCore;

namespace Mercato.Infrastructure.Persistence.Repositories;

/// <summary>
/// Adapter for <see cref="IInventoryItemRepository"/>: loads and stores stock records through EF Core.
/// </summary>
internal sealed class InventoryItemRepository : IInventoryItemRepository
{
    private readonly MercatoDbContext dbContext;

    public InventoryItemRepository(MercatoDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public Task<InventoryItem?> GetByProductIdAsync(Guid productId, CancellationToken cancellationToken)
    {
        // Include loads the child rows too: the aggregate needs its holds to calculate what is
        // available. This is "the repository returns the whole aggregate" (TR-13) in practice.
        return dbContext.InventoryItems
            .Include(item => item.Holds)
            .FirstOrDefaultAsync(item => item.ProductId == productId, cancellationToken);
    }

    public void Add(InventoryItem inventoryItem)
    {
        // Starts tracking the item as "new". Nothing is written until SaveChangesAsync.
        dbContext.InventoryItems.Add(inventoryItem);
    }
}
