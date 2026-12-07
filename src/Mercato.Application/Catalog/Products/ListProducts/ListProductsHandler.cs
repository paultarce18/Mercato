using MediatR;
using Mercato.Application.Common.Models;

namespace Mercato.Application.Catalog.Products.ListProducts;

/// <summary>
/// Handles <see cref="ListProductsQuery"/>. By the time it runs, the validation behaviour
/// has already checked page and page size.
/// </summary>
public sealed class ListProductsHandler : IRequestHandler<ListProductsQuery, PagedResult<ProductListItemDto>>
{
    private readonly IProductQueries productQueries;

    public ListProductsHandler(IProductQueries productQueries)
    {
        this.productQueries = productQueries;
    }

    public Task<PagedResult<ProductListItemDto>> Handle(ListProductsQuery request, CancellationToken cancellationToken)
    {
        return productQueries.ListAsync(
            request.Search,
            request.CategoryId,
            request.Page,
            request.PageSize,
            cancellationToken);
    }
}
