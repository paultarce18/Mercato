using MediatR;
using Mercato.Application.Common.Models;

namespace Mercato.Application.Catalog.Products.ListProducts;

/// <summary>
/// The message "give me one page of active products" (FR-CT-04).
/// Search and CategoryId are optional filters; null means "do not filter by this".
/// </summary>
public sealed record ListProductsQuery(string? Search, Guid? CategoryId, int Page, int PageSize)
    : IRequest<PagedResult<ProductListItemDto>>;
