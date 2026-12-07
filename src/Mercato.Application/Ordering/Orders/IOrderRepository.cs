using Mercato.Domain.Ordering;

namespace Mercato.Application.Ordering.Orders;

/// <summary>
/// Port for storing orders (TR-13: one repository per aggregate root; vendor orders and order
/// items are reached through their order).
/// </summary>
public interface IOrderRepository
{
    /// <summary>Marks a new order, with its vendor orders and items, to be inserted at the next save.</summary>
    public void Add(Order order);

    /// <summary>
    /// Returns the order that contains this vendor order, with all its vendor orders and items,
    /// or null when there is none. A vendor order is a child and has no repository of its own:
    /// it is loaded and changed through its order. The order is tracked.
    /// </summary>
    public Task<Order?> GetByVendorOrderIdAsync(Guid vendorOrderId, CancellationToken cancellationToken);
}
