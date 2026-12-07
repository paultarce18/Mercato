using MediatR;

namespace Mercato.Application.Ordering.Orders.GetOrder;

/// <summary>
/// The message "show this order of this customer" (FR-OR-04). The customer id is part of the
/// question on purpose: an order id alone must not be enough to read somebody else's order.
/// </summary>
public sealed record GetOrderQuery(Guid CustomerId, Guid OrderId) : IRequest<OrderDto>;
