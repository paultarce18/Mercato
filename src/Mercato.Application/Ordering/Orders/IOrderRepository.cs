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
}
