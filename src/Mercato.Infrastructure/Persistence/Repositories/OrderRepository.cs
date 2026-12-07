using Mercato.Application.Ordering.Orders;
using Mercato.Domain.Ordering;
using Microsoft.EntityFrameworkCore;

namespace Mercato.Infrastructure.Persistence.Repositories;

/// <summary>
/// Adapter for <see cref="IOrderRepository"/>: stores orders through EF Core.
/// </summary>
internal sealed class OrderRepository : IOrderRepository
{
    private readonly MercatoDbContext dbContext;

    public OrderRepository(MercatoDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public void Add(Order order)
    {
        // Starts tracking the order, its vendor orders and their items as "new": one Add for the whole aggregate.
        dbContext.Orders.Add(order);
    }

    public Task<Order?> GetByVendorOrderIdAsync(Guid vendorOrderId, CancellationToken cancellationToken)
    {
        // The whole aggregate, three levels deep, tracked. The condition looks into the children:
        // "the order that has a vendor order with this id" becomes WHERE EXISTS (...) in SQL.
        return dbContext.Orders
            .Include(order => order.VendorOrders)
            .ThenInclude(vendorOrder => vendorOrder.Items)
            .FirstOrDefaultAsync(order => order.VendorOrders.Any(vendorOrder => vendorOrder.Id == vendorOrderId), cancellationToken);
    }
}
