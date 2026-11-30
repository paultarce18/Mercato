using MediatR;

namespace Mercato.Application.Catalog.Categories.ListCategories;

/// <summary>
/// Handles <see cref="ListCategoriesQuery"/>. A read without rules, so it only passes the question on.
/// </summary>
public sealed class ListCategoriesHandler : IRequestHandler<ListCategoriesQuery, IReadOnlyList<CategoryDto>>
{
    private readonly ICategoryQueries categoryQueries;

    // The container passes in the Infrastructure class that implements ICategoryQueries.
    public ListCategoriesHandler(ICategoryQueries categoryQueries)
    {
        this.categoryQueries = categoryQueries;
    }

    public Task<IReadOnlyList<CategoryDto>> Handle(ListCategoriesQuery request, CancellationToken cancellationToken)
    {
        return categoryQueries.ListActiveAsync(cancellationToken);
    }
}
