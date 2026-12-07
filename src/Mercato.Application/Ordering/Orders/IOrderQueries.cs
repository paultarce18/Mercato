using Mercato.Application.Common.Models;
using Mercato.Application.Ordering.Orders.GetOrder;
using Mercato.Application.Ordering.Orders.ListOrders;

namespace Mercato.Application.Ordering.Orders;

/// <summary>
/// Port for reading orders; implemented in Infrastructure with EF Core (ADR-028).
/// Every method takes the customer id: orders are only ever read for their owner (BR-02).
/// </summary>
public interface IOrderQueries
{
    /// <summary>Returns one page of the customer's orders, newest first.</summary>
    public Task<PagedResult<OrderListItemDto>> ListByCustomerAsync(Guid customerId, int page, int pageSize, CancellationToken cancellationToken);

    /// <summary>
    /// Returns the order with its vendor orders and items, or null when it does not exist
    /// or belongs to another customer.
    /// </summary>
    public Task<OrderDto?> GetByIdForCustomerAsync(Guid customerId, Guid orderId, CancellationToken cancellationToken);
}
