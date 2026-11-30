using MediatR;

namespace Mercato.Application.Catalog.Categories.ListCategories;

/// <summary>
/// The message "give me all active categories" (FR-CT-06). It has no parameters, so the record is empty.
/// </summary>
public sealed record ListCategoriesQuery : IRequest<IReadOnlyList<CategoryDto>>;
