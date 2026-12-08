using Mercato.Application.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Mercato.Infrastructure.Identity;

/// <summary>
/// Creates Mercato's access tokens: JSON Web Tokens signed with HMAC-SHA256 (ADR-036).
/// A JWT is three Base64Url parts, header.payload.signature. The payload holds the claims and
/// can be read by anyone; the signature proves that this API wrote it and nobody changed it.
/// Registered as a singleton: it keeps no state per request.
/// </summary>
internal sealed class JwtTokenService : ITokenService
{
    private readonly JwtOptions options;
    private readonly TimeProvider timeProvider;
    private readonly SigningCredentials signingCredentials;
    private readonly JsonWebTokenHandler tokenHandler = new();

    public JwtTokenService(IOptions<JwtOptions> jwtOptions, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(jwtOptions);

        options = jwtOptions.Value;
        this.timeProvider = timeProvider;

        // "Symmetric": the same secret key signs the token here and checks it in Program.cs.
        // That is fine while this API is the only one that does both.
        SymmetricSecurityKey key = new(Convert.FromBase64String(options.SigningKey));
        signingCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
    }

    public AccessToken CreateAccessToken(Guid userId, string role, Guid? vendorId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(role);

        // The clock is injected (BR-14), so a test can create a token "in the past".
        DateTimeOffset now = timeProvider.GetUtcNow();
        DateTimeOffset expiresAt = now.AddMinutes(options.AccessTokenMinutes);

        // Our own claims. No e-mail and no name: the payload is readable by whoever holds the token.
        Dictionary<string, object> claims = new()
        {
            [ClaimNames.Subject] = userId.ToString(),
            [ClaimNames.Role] = role,

            // "JWT id": makes every token unique, even two issued to one user in the same second.
            [JwtRegisteredClaimNames.Jti] = Guid.CreateVersion7().ToString(),
        };

        // Only vendor users have a vendor; other tokens simply do not carry the claim.
        if (vendorId is Guid vendorIdValue)
        {
            claims[ClaimNames.VendorId] = vendorIdValue.ToString();
        }

        // The descriptor is the content of the token; the handler adds the standard claims from it:
        // iss (issuer), aud (audience), iat (issued at), nbf (not valid before), exp (expires).
        SecurityTokenDescriptor descriptor = new()
        {
            Issuer = options.Issuer,
            Audience = options.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            Claims = claims,
            SigningCredentials = signingCredentials,
        };

        // Serialises header and payload, computes the signature and joins the three parts with dots.
        string token = tokenHandler.CreateToken(descriptor);

        return new AccessToken(token, expiresAt);
    }
}
