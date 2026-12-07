using Asp.Versioning;
using MediatR;
using Mercato.Application.Catalog.Products.ChangeProductPrice;
using Mercato.Application.Catalog.Products.CreateProduct;
using Mercato.Application.Catalog.Products.GetProductById;
using Mercato.Application.Catalog.Products.ListProducts;
using Mercato.Application.Catalog.Products.SetProductActive;
using Mercato.Application.Catalog.Products.UpdateProduct;
using Mercato.Application.Common.Models;
using Microsoft.AspNetCore.Mvc;

namespace Mercato.Api.Controllers;

/// <summary>
/// HTTP entry point for products. It only translates HTTP to a message and back;
/// the work happens in the handlers (TR-05).
/// </summary>
[ApiController]
[ApiVersion("1.0")] // This controller belongs to version 1.
[Route("api/v{version:apiVersion}/products")] // {version:apiVersion} is filled from the URL: /api/v1/products.
public sealed class ProductsController : ControllerBase
{
    private readonly ISender sender;

    public ProductsController(ISender sender)
    {
        this.sender = sender;
    }
    //Asynchronous waiter: takes your order, hands the kitchen a ticket and goes to serve other tables. When the kitchen rings the bell, any free waiter picks up the plate and brings it to you. Five waiters handle 100 tables.
    //await means "continue here when the ticket is done; meanwhile, free the thread." This is the moment the waiter walks away from the kitchen. The line ProductDto? product = await ... unwraps the ticket: when the task completes, product receives the value.
    //Task<T> is the kitchen ticket. It is a promise: "a T will arrive later." sender.Send(...) does not return a product; it returns a Task<ProductDto?> immediately, while the work is still running. Task without <T> means "this will finish later, with no result".
    //Async only makes the waiting cheap. The multithreading that does exist is in the server: many requests are handled at once by the pool's threads, and async lets a few threads be enough.
    //CancellationToken - In the restaurant: the customer leaves before the food is ready, so the waiter tells the kitchen to stop cooking. If the browser closes the connection, the framework cancels the token, it travels through Send down to EF Core, and the SQL query is aborted instead of running for nobody. That is why we pass it along at every level
    /// <summary>Returns one active product.</summary>
    [HttpGet("{productId:guid}")]
    [ProducesResponseType<ProductDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductDto>> GetByIdAsync(Guid productId, CancellationToken cancellationToken)
    {
        // The controller does not know which class handles the query; MediatR finds it.
        ProductDto? product = await sender.Send(new GetProductByIdQuery(productId), cancellationToken)
            .ConfigureAwait(false);  //says: "I don't need that; continue on any free thread." It avoids an unnecessary hop and prevents a classic deadlock in older frameworks.

        if (product is null)
        {
            return NotFound();
        }

        return Ok(product);
    }


    /// <summary>Returns one page of active products, optionally filtered by name and category.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<ProductListItemDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<ProductListItemDto>>> ListAsync(
        [FromQuery] string? search,
        [FromQuery] Guid? categoryId,
        CancellationToken cancellationToken,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        // [FromQuery] fills each parameter from the query string; page and pageSize have defaults.
        PagedResult<ProductListItemDto> result = await sender
            .Send(new ListProductsQuery(search, categoryId, page, pageSize), cancellationToken)
            .ConfigureAwait(false);

        return Ok(result);
    }

    /// <summary>Creates a product for a vendor and returns its id.</summary>
    [HttpPost]
    [ProducesResponseType<Guid>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<Guid>> CreateAsync(CreateProductRequest request, CancellationToken cancellationToken)
    {
        // Translate the HTTP body into the application message. In Phase 4 the vendor id
        // will be taken from the logged-in user instead of the body (ADR-030).
        CreateProductCommand command = new(
            request.VendorId,
            request.CategoryId,
            request.Name,
            request.Description,
            request.Sku,
            request.Price,
            request.ImageUrl);

        Guid productId = await sender.Send(command, cancellationToken).ConfigureAwait(false);

        // 201 Created, with the address of the new resource in the Location header.
        return Created($"/api/v1/products/{productId}", productId);
    }

    /// <summary>Replaces the descriptive data of a product.</summary>
    [HttpPut("{productId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateAsync(
        Guid productId,
        UpdateProductRequest request,
        CancellationToken cancellationToken)
    {
        // Two sources are combined into one command: the id from the URL, the data from the body.
        UpdateProductCommand command = new(
            productId,
            request.CategoryId,
            request.Name,
            request.Description,
            request.ImageUrl);

        await sender.Send(command, cancellationToken).ConfigureAwait(false);

        // 204 No Content: it worked and there is nothing to send back.
        return NoContent();
    }

    /// <summary>Sets a new price for a product.</summary>
    [HttpPut("{productId:guid}/price")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ChangePriceAsync(
        Guid productId,
        ChangeProductPriceRequest request,
        CancellationToken cancellationToken)
    {
        await sender.Send(new ChangeProductPriceCommand(productId, request.Price), cancellationToken).ConfigureAwait(false);

        return NoContent();
    }

    /// <summary>Makes a product visible in the shop again.</summary>
    [HttpPost("{productId:guid}/activate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ActivateAsync(Guid productId, CancellationToken cancellationToken)
    {
        // POST, not PUT: this is an action on the product, not a replacement of its data. No body is needed.
        await sender.Send(new SetProductActiveCommand(productId, IsActive: true), cancellationToken).ConfigureAwait(false);

        return NoContent();
    }

    /// <summary>Hides a product from the shop without deleting it (BR-12).</summary>
    [HttpPost("{productId:guid}/deactivate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeactivateAsync(Guid productId, CancellationToken cancellationToken)
    {
        await sender.Send(new SetProductActiveCommand(productId, IsActive: false), cancellationToken).ConfigureAwait(false);

        return NoContent();
    }
}
