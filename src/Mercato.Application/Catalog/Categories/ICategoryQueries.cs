using Mercato.Application.Catalog.Categories.ListCategories;

namespace Mercato.Application.Catalog.Categories;

/// <summary>
/// Port for reading categories; implemented in Infrastructure with EF Core projections (ADR-028).
/// </summary>
public interface ICategoryQueries
{
    /// <summary>Returns all active categories, sorted by name. Empty when there are none.</summary>
    public Task<IReadOnlyList<CategoryDto>> ListActiveAsync(CancellationToken cancellationToken);

    /// <summary>True when a category with this id exists and is active.</summary>
    public Task<bool> ExistsActiveAsync(Guid categoryId, CancellationToken cancellationToken);
}
