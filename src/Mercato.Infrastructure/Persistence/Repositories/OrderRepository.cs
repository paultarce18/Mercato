using Mercato.Application.Ordering.Orders;
using Mercato.Domain.Ordering;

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
}
