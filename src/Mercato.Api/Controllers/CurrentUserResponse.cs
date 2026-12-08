namespace Mercato.Api.Controllers;

/// <summary>
/// The JSON answer of GET api/v1/auth/me: who the API thinks the caller is, read from the token.
/// <paramref name="VendorId"/> is null for customers and admins.
/// </summary>
public sealed record CurrentUserResponse(Guid UserId, string Role, Guid? VendorId);
