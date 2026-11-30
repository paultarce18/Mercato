using Mercato.Application.Catalog.Categories;
using Mercato.Application.Catalog.Categories.ListCategories;
using Microsoft.EntityFrameworkCore;

namespace Mercato.Infrastructure.Persistence.Queries;

/// <summary>
/// Adapter for <see cref="ICategoryQueries"/>: reads categories with EF Core projections.
/// </summary>
internal sealed class CategoryQueries : ICategoryQueries
{
    private readonly MercatoDbContext dbContext;

    public CategoryQueries(MercatoDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task<IReadOnlyList<CategoryDto>> ListActiveAsync(CancellationToken cancellationToken)
    {
        // Where, OrderBy and Select all become SQL; ToListAsync is the point where the query is sent.
        // await is needed here: a Task<List<T>> cannot be returned as a Task<IReadOnlyList<T>> directly.
        return await dbContext.Categories
            .Where(category => category.IsActive)
            .OrderBy(category => category.Name)
            .Select(category => new CategoryDto(category.Id, category.Name))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public Task<bool> ExistsActiveAsync(Guid categoryId, CancellationToken cancellationToken)
    {
        return dbContext.Categories.AnyAsync(category => category.Id == categoryId && category.IsActive, cancellationToken);
    }
}
