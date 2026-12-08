namespace Mercato.Application.Identity;

/// <summary>
/// Port for issuing access tokens; implemented in Infrastructure with a JWT library (ADR-036).
/// The Application layer only knows "give me a token for this user"; that the token is a JWT and
/// how it is signed is a detail of the adapter, the same split as with IPaymentGateway.
/// It takes plain values, not a user object, so it does not depend on ASP.NET Core Identity.
/// </summary>
public interface ITokenService
{
    /// <summary>
    /// Creates a signed access token for the given user.
    /// <paramref name="vendorId"/> is null for customers and admins.
    /// </summary>
    public AccessToken CreateAccessToken(Guid userId, string role, Guid? vendorId);
}
