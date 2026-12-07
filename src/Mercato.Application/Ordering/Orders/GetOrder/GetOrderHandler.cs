using MediatR;
using Mercato.Application.Common.Exceptions;

namespace Mercato.Application.Ordering.Orders.GetOrder;

/// <summary>
/// Handles <see cref="GetOrderQuery"/>.
/// </summary>
public sealed class GetOrderHandler : IRequestHandler<GetOrderQuery, OrderDto>
{
    private readonly IOrderQueries orderQueries;

    public GetOrderHandler(IOrderQueries orderQueries)
    {
        this.orderQueries = orderQueries;
    }

    public async Task<OrderDto> Handle(GetOrderQuery request, CancellationToken cancellationToken)
    {
        OrderDto? order = await orderQueries
            .GetByIdForCustomerAsync(request.CustomerId, request.OrderId, cancellationToken)
            .ConfigureAwait(false);

        // "Does not exist" and "belongs to another customer" give the same 404, so the answer
        // does not reveal that somebody else's order exists.
        return order ?? throw new NotFoundException("Order", request.OrderId);
    }
}
