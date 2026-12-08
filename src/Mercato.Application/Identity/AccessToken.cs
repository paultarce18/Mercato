namespace Mercato.Application.Identity;

/// <summary>
/// What <see cref="ITokenService"/> hands back: the token as text, ready to be sent to the
/// client, and the moment it stops being valid, so the client knows when to ask for a new one.
/// </summary>
public sealed record AccessToken(string Value, DateTimeOffset ExpiresAt);
