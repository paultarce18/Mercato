using MediatR;
using Mercato.Application.Common.Models;

namespace Mercato.Application.Ordering.Orders.ListOrders;

/// <summary>
/// Handles <see cref="ListOrdersQuery"/>. A read without rules, so it only passes the question on.
/// </summary>
public sealed class ListOrdersHandler : IRequestHandler<ListOrdersQuery, PagedResult<OrderListItemDto>>
{
    private readonly IOrderQueries orderQueries;

    public ListOrdersHandler(IOrderQueries orderQueries)
    {
        this.orderQueries = orderQueries;
    }

    public Task<PagedResult<OrderListItemDto>> Handle(ListOrdersQuery request, CancellationToken cancellationToken)
    {
        return orderQueries.ListByCustomerAsync(request.CustomerId, request.Page, request.PageSize, cancellationToken);
    }
}
