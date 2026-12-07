using Asp.Versioning;
using MediatR;
using Mercato.Application.Catalog.Categories.CreateCategory;
using Mercato.Application.Catalog.Categories.ListCategories;
using Microsoft.AspNetCore.Mvc;

namespace Mercato.Api.Controllers;

/// <summary>
/// HTTP entry point for categories (FR-CT-06).
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/categories")] // {version:apiVersion} is filled from the URL: /api/v1/categories.
public sealed class CategoriesController : ControllerBase
{
    private readonly ISender sender;

    public CategoriesController(ISender sender)
    {
        this.sender = sender;
    }

    /// <summary>Returns all active categories, sorted by name.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<CategoryDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CategoryDto>>> ListAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<CategoryDto> categories = await sender.Send(new ListCategoriesQuery(), cancellationToken)
            .ConfigureAwait(false);

        // An empty list is still a successful answer: 200 with [], never 404.
        return Ok(categories);
    }

    /// <summary>Creates a category and returns its id.</summary>
    /// POST /api/v1/categories
    ///    { "name": "Electronics" }
    [HttpPost]
    [ProducesResponseType<Guid>(StatusCodes.Status201Created)]
    public async Task<ActionResult<Guid>> CreateAsync(CreateCategoryRequest request, CancellationToken cancellationToken) // - The request body is JSON, and [ApiController] fills the parameter from it.
    {
        // [ApiController] fills "request" from the JSON body because it is a complex type.
        Guid categoryId = await sender.Send(new CreateCategoryCommand(request.Name), cancellationToken)
            .ConfigureAwait(false);

        // 201 Created, with the address of the new resource in the Location header.
        // (The GET for one category is added in step 8.)
        return Created($"/api/v1/categories/{categoryId}", categoryId);
    }
}
