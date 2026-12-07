using MediatR;
using Mercato.Application.Common.Models;

namespace Mercato.Application.Ordering.Orders.ListOrders;

/// <summary>
/// The message "give me one page of this customer's orders, newest first" (FR-OR-04).
/// </summary>
public sealed record ListOrdersQuery(Guid CustomerId, int Page, int PageSize) : IRequest<PagedResult<OrderListItemDto>>;
