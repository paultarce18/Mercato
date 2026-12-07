using Asp.Versioning;
using MediatR;
using Mercato.Application.Ordering.Carts.Checkout;
using Mercato.Application.Ordering.Carts.GetCart;
using Mercato.Application.Ordering.Carts.RemoveCartItem;
using Mercato.Application.Ordering.Carts.SetCartItem;
using Microsoft.AspNetCore.Mvc;

namespace Mercato.Api.Controllers;

/// <summary>
/// HTTP entry point for a customer's cart (FR-CA-01). Until login exists (Phase 4) the customer
/// is named in the URL (ADR-032); afterwards the id comes from the token and the route becomes
/// api/v1/cart.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
//Nesting shows ownership. The cart belongs to a customer, an item belongs to the cart. Reading the URL left to right goes from owner to owned.
[Route("api/v{version:apiVersion}/customers/{customerId:guid}/cart")]
public sealed class CartController : ControllerBase
{
    private readonly ISender sender;

    public CartController(ISender sender)
    {
        this.sender = sender;
    }

    /// <summary>Returns the customer's cart grouped by vendor, with subtotals, total and expired holds flagged.</summary>
    [HttpGet]
    [ProducesResponseType<CartDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<CartDto>> GetAsync(Guid customerId, CancellationToken cancellationToken)
    {
        // Always 200: a customer who has added nothing gets an empty cart, never a 404.
        CartDto cart = await sender.Send(new GetCartQuery(customerId), cancellationToken).ConfigureAwait(false);

        return Ok(cart);
    }

    /// <summary>Puts a product in the cart, or changes its quantity. Holds the stock for 15 minutes.</summary>
    [HttpPut("items/{productId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> SetItemAsync(
        Guid customerId,
        Guid productId,
        SetCartItemRequest request,
        CancellationToken cancellationToken)
    {
        // PUT, because the request states the final quantity: sending it twice leaves the same cart.
        // Three sources become one command: customer and product from the URL, quantity from the body.
        await sender
            .Send(new SetCartItemCommand(customerId, productId, request.Quantity), cancellationToken)
            .ConfigureAwait(false);

        return NoContent();
    }

    /// <summary>Removes a product from the cart and releases its stock hold.</summary>
    [HttpDelete("items/{productId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RemoveItemAsync(Guid customerId, Guid productId, CancellationToken cancellationToken)
    {
        // DELETE has no body: everything needed is in the URL.
        await sender.Send(new RemoveCartItemCommand(customerId, productId), cancellationToken).ConfigureAwait(false);

        // 204 also when the product was not in the cart: the caller wanted it gone, and it is.
        return NoContent();
    }

    /// <summary>Turns the cart into a paid order, split per vendor, and empties the cart.</summary>
    [HttpPost("checkout")]
    [ProducesResponseType<CheckoutResult>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CheckoutResult>> CheckoutAsync(
        Guid customerId,
        CheckoutRequest request,
        CancellationToken cancellationToken)
    {
        // POST, not PUT: checkout is an action that creates something new each time it succeeds.
        CheckoutCommand command = new(
            customerId,
            request.Recipient,
            request.Street,
            request.PostalCode,
            request.City,
            request.Country);

        CheckoutResult result = await sender.Send(command, cancellationToken).ConfigureAwait(false);

        // 201 Created: the new resource is the order; its address goes into the Location header.
        return Created($"/api/v1/customers/{customerId}/orders/{result.OrderId}", result);
    }
}
