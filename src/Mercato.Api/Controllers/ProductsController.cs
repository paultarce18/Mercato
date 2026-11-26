using MediatR;
using Mercato.Application.Catalog.Products.GetProductById;
using Microsoft.AspNetCore.Mvc;

namespace Mercato.Api.Controllers;

/// <summary>
/// HTTP entry point for products. It only translates HTTP to a message and back;
/// the work happens in the handlers (TR-05).
/// </summary>
[ApiController]
[Route("api/v1/products")]
public sealed class ProductsController : ControllerBase
{
    private readonly ISender sender;

    public ProductsController(ISender sender)
    {
        this.sender = sender;
    }

    /// <summary>Returns one active product.</summary>
    [HttpGet("{productId:guid}")]
    [ProducesResponseType<ProductDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductDto>> GetByIdAsync(Guid productId, CancellationToken cancellationToken)
    {
        // The controller does not know which class handles the query; MediatR finds it.
        ProductDto? product = await sender.Send(new GetProductByIdQuery(productId), cancellationToken)
            .ConfigureAwait(false);

        if (product is null)
        {
            return NotFound();
        }

        return Ok(product);
    }
}
