using Mercato.Application.Common.Models;
using Mercato.Application.Ordering.Orders;
using Mercato.Application.Ordering.Orders.GetOrder;
using Mercato.Application.Ordering.Orders.ListOrders;
using Mercato.Domain.Ordering;
using Microsoft.EntityFrameworkCore;

namespace Mercato.Infrastructure.Persistence.Queries;

/// <summary>
/// Adapter for <see cref="IOrderQueries"/>. It shows both read styles next to each other:
/// the list is a projection (few columns of many rows, computed by the database), the detail
/// loads the aggregate without tracking and asks it for its calculated values, like the cart.
/// </summary>
internal sealed class OrderQueries : IOrderQueries
{
    private readonly MercatoDbContext dbContext;

    public OrderQueries(MercatoDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task<PagedResult<OrderListItemDto>> ListByCustomerAsync(Guid customerId, int page, int pageSize, CancellationToken cancellationToken)
    {
        // Uses the index on Orders.CustomerId from Phase 2: this is the query it was created for.
        IQueryable<Order> query = dbContext.Orders.Where(order => order.CustomerId == customerId);

        int totalCount = await query.CountAsync(cancellationToken).ConfigureAwait(false);

        // order.VendorOrders.Count becomes a COUNT subquery: the database counts,
        // no vendor order row is loaded.
        List<OrderListItemDto> items = await query
            .OrderByDescending(order => order.PlacedAt)
            .ThenByDescending(order => order.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(order => new OrderListItemDto(
                order.Id,
                order.OrderNumber,
                order.Status,
                order.Total.Amount,
                order.Total.Currency,
                order.PlacedAt,
                order.VendorOrders.Count))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new PagedResult<OrderListItemDto>(items, page, pageSize, totalCount);
    }

    public async Task<OrderDto?> GetByIdForCustomerAsync(Guid customerId, Guid orderId, CancellationToken cancellationToken)
    {
        // Three levels: order -> vendor orders -> items. Include loads the first collection,
        // ThenInclude the collection inside it. The WHERE names both ids: the owner check is
        // part of the query, not an afterthought in C#.
        Order? order = await dbContext.Orders
            .AsNoTracking()
            .Include(candidate => candidate.VendorOrders)
            .ThenInclude(vendorOrder => vendorOrder.Items)
            .FirstOrDefaultAsync(candidate => candidate.Id == orderId && candidate.CustomerId == customerId, cancellationToken)
            .ConfigureAwait(false);

        if (order is null)
        {
            return null;
        }

        // Subtotal and LineTotal are calculated by the aggregate; they have no columns.
        List<OrderVendorOrderDto> vendorOrders = order.VendorOrders
            .OrderBy(vendorOrder => vendorOrder.VendorId)
            .Select(vendorOrder => new OrderVendorOrderDto(
                vendorOrder.Id,
                vendorOrder.VendorId,
                vendorOrder.Status,
                vendorOrder.Subtotal.Amount,
                vendorOrder.Items
                    .OrderBy(item => item.ProductName, StringComparer.Ordinal)
                    .Select(item => new OrderItemDto(
                        item.ProductId,
                        item.ProductName,
                        item.UnitPrice.Amount,
                        item.Quantity,
                        item.LineTotal.Amount))
                    .ToList()))
            .ToList();

        return new OrderDto(
            order.Id,
            order.OrderNumber,
            order.Status,
            order.Total.Amount,
            order.Total.Currency,
            order.PlacedAt,
            new ShippingAddressDto(
                order.ShippingAddress.Recipient,
                order.ShippingAddress.Street,
                order.ShippingAddress.PostalCode,
                order.ShippingAddress.City,
                order.ShippingAddress.Country),
            vendorOrders);
    }
}
