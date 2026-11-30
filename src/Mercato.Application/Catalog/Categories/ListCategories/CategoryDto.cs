namespace Mercato.Application.Catalog.Categories.ListCategories;

/// <summary>
/// One category as the API returns it in a list.
/// </summary>
public sealed record CategoryDto(Guid Id, string Name);
