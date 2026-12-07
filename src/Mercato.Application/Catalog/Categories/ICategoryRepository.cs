using Mercato.Domain.Catalog;

namespace Mercato.Application.Catalog.Categories;

/// <summary>
/// Port for storing categories (TR-13: one repository per aggregate root).
/// It only has the methods a handler really calls; more are added when a use case needs them.
/// </summary>
public interface ICategoryRepository
{
    /// <summary>Marks a new category to be inserted at the next save. Does not touch the database itself.</summary>
    public void Add(Category category);
}
