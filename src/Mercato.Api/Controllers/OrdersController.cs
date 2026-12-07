using Asp.Versioning;
using MediatR;
using Mercato.Application.Common.Models;
using Mercato.Application.Ordering.Orders.GetOrder;
using Mercato.Application.Ordering.Orders.ListOrders;
using Microsoft.AspNetCore.Mvc;

namespace Mercato.Api.Controllers;

/// <summary>
/// HTTP entry point for a customer's order history (FR-OR-04). Like the cart, the customer is
/// named in the URL until login exists (ADR-032).
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/customers/{customerId:guid}/orders")]
public sealed class OrdersController : ControllerBase
{
    private readonly ISender sender;

    public OrdersController(ISender sender)
    {
        this.sender = sender;
    }

    /// <summary>Returns one page of the customer's orders, newest first.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<OrderListItemDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<OrderListItemDto>>> ListAsync(
        Guid customerId,
        CancellationToken cancellationToken,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        PagedResult<OrderListItemDto> result = await sender
            .Send(new ListOrdersQuery(customerId, page, pageSize), cancellationToken)
            .ConfigureAwait(false);

        return Ok(result);
    }

    /// <summary>Returns one order with its vendor orders and items.</summary>
    [HttpGet("{orderId:guid}")]
    [ProducesResponseType<OrderDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OrderDto>> GetByIdAsync(Guid customerId, Guid orderId, CancellationToken cancellationToken)
    {
        // Both ids go into the query: an order is only found for the customer it belongs to.
        OrderDto order = await sender.Send(new GetOrderQuery(customerId, orderId), cancellationToken).ConfigureAwait(false);

        return Ok(order);
    }
}
