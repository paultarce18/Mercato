using MediatR;

namespace Mercato.Application.Catalog.Categories.CreateCategory;

/// <summary>
/// The message "create a category with this name" (FR-CT-06). Returns the id of the new category.
/// </summary>
public sealed record CreateCategoryCommand(string Name) : IRequest<Guid>;
