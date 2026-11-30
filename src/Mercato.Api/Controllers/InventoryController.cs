using Asp.Versioning;
using MediatR;
using Mercato.Application.Inventory.SetStock;
using Microsoft.AspNetCore.Mvc;

namespace Mercato.Api.Controllers;

/// <summary>
/// HTTP entry point for stock (FR-IN-01). Stock is addressed as a sub-resource of a product,
/// but it belongs to the Inventory module, so it has its own controller.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/products/{productId:guid}/stock")]
public sealed class InventoryController : ControllerBase
{
    private readonly ISender sender;

    public InventoryController(ISender sender)
    {
        this.sender = sender;
    }

    /// <summary>Sets the number of units on hand for a product.</summary>
    [HttpPut]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> SetAsync(Guid productId, SetStockRequest request, CancellationToken cancellationToken)
    {
        // The product id comes from the route template on the controller, the quantity from the body.
        await sender.Send(new SetStockCommand(productId, request.Quantity), cancellationToken).ConfigureAwait(false);

        return NoContent();
    }
}
