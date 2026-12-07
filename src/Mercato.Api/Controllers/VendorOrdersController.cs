using Asp.Versioning;
using MediatR;
using Mercato.Application.Ordering.VendorOrders.ShipVendorOrder;
using Microsoft.AspNetCore.Mvc;

namespace Mercato.Api.Controllers;

/// <summary>
/// HTTP entry point for a vendor's parts of orders (FR-SH-02). Until login exists (Phase 4) the
/// vendor is named in the URL, like the customer in the cart and order endpoints (ADR-032).
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/vendors/{vendorId:guid}/vendor-orders")]
public sealed class VendorOrdersController : ControllerBase
{
    private readonly ISender sender;

    public VendorOrdersController(ISender sender)
    {
        this.sender = sender;
    }

    /// <summary>Marks the vendor's part of an order as shipped and creates the shipment with its tracking number.</summary>
    [HttpPost("{vendorOrderId:guid}/ship")]
    [ProducesResponseType<ShipVendorOrderResult>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ShipVendorOrderResult>> ShipAsync(Guid vendorId, Guid vendorOrderId, CancellationToken cancellationToken)
    {
        // POST with no body: "ship" is an action on the vendor order, and everything it needs is in the URL.
        ShipVendorOrderResult result = await sender
            .Send(new ShipVendorOrderCommand(vendorId, vendorOrderId), cancellationToken)
            .ConfigureAwait(false);

        // 201: a shipment was created. There is no endpoint for a single shipment yet, so no Location header.
        return StatusCode(StatusCodes.Status201Created, result);
    }
}
