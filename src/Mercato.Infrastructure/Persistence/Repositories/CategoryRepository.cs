using Mercato.Application.Catalog.Categories;
using Mercato.Domain.Catalog;

namespace Mercato.Infrastructure.Persistence.Repositories;

/// <summary>
/// Adapter for <see cref="ICategoryRepository"/>: stores categories through EF Core.
/// </summary>
internal sealed class CategoryRepository : ICategoryRepository
{
    private readonly MercatoDbContext dbContext;

    public CategoryRepository(MercatoDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public void Add(Category category)
    {
        // Starts tracking the category as "new". Nothing is written until SaveChangesAsync.
        dbContext.Categories.Add(category);
    }
}
