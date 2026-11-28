namespace Mercato.Api.Controllers;

/// <summary>
/// The JSON body of POST api/v1/categories. Kept separate from the command so that
/// the HTTP contract and the application message can change independently.
/// </summary>
public sealed record CreateCategoryRequest(string Name);
