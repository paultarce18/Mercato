namespace Mercato.Infrastructure.Identity;

/// <summary>
/// The settings for Mercato's own access tokens, filled from the "Jwt" section of the
/// configuration (the options pattern: one class per group of settings, bound once and injected
/// as IOptions&lt;JwtOptions&gt;). Issuer, audience and lifetime are in appsettings.json; the signing
/// key is a secret and comes from user-secrets or an environment variable, never from Git (GR-31).
/// </summary>
public sealed class JwtOptions
{
    /// <summary>Name of the configuration section.</summary>
    public const string SectionName = "Jwt";

    /// <summary>HS256 needs a key of at least 256 bits; shorter keys are rejected at start-up.</summary>
    public const int MinimumSigningKeyBytes = 32;

    /// <summary>Who issued the token ("iss"). The API accepts only tokens that carry this value.</summary>
    public string Issuer { get; set; } = string.Empty;

    /// <summary>Who the token is meant for ("aud"). A token issued for another API is refused.</summary>
    public string Audience { get; set; } = string.Empty;

    /// <summary>
    /// Lifetime of an access token. Short on purpose: a signed token cannot be taken back, so
    /// the damage of a stolen one is limited by how soon it expires (ARCHITECTURE.md §9).
    /// </summary>
    public int AccessTokenMinutes { get; set; } = 15;

    /// <summary>The secret key, Base64 text. The same key signs a token and checks its signature (HS256).</summary>
    public string SigningKey { get; set; } = string.Empty;

    /// <summary>True when <see cref="SigningKey"/> is Base64 text of at least <see cref="MinimumSigningKeyBytes"/> bytes.</summary>
    public bool HasUsableSigningKey()
    {
        if (string.IsNullOrWhiteSpace(SigningKey))
        {
            return false;
        }

        // Base64 text is always longer than the bytes it stands for, so this buffer is large enough.
        byte[] buffer = new byte[SigningKey.Length];

        return Convert.TryFromBase64String(SigningKey, buffer, out int bytesWritten)
               && bytesWritten >= MinimumSigningKeyBytes;
    }
}
