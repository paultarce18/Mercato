namespace Mercato.Api.Controllers;

/// <summary>
/// The JSON body of POST api/v1/vendors. Kept separate from the command so that
/// the HTTP contract and the application message can change independently.
/// </summary>
public sealed record CreateVendorRequest(string Name, string ContactEmail);
