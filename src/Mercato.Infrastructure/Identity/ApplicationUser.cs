using Microsoft.AspNetCore.Identity;

namespace Mercato.Infrastructure.Identity;

/// <summary>
/// A person who can log in to Mercato (ADR-035). The base class <see cref="IdentityUser{TKey}"/>
/// comes from ASP.NET Core Identity and already has everything about logging in: user name,
/// e-mail, password hash, lockout counters, security stamp. This class only adds what Mercato
/// itself needs to know about a user.
/// It lives in Infrastructure, not in the Domain, because it derives from a framework type; the
/// Application layer never sees it and works with ports and plain ids instead (TR-03).
/// The key is a <see cref="Guid"/> (not Identity's default string), like every other id in the
/// database, so a customer id in the ordering tables is simply this user's id.
/// </summary>
public sealed class ApplicationUser : IdentityUser<Guid>
{
    /// <summary>
    /// Creates a user with a new id. Identity does not create Guid keys itself, and every other
    /// row in Mercato gets a time-ordered version-7 id from code, never from the database (TR-45).
    /// When EF Core loads a user it also calls this constructor and then overwrites the id with
    /// the stored one.
    /// </summary>
    public ApplicationUser()
    {
        Id = Guid.CreateVersion7();
    }

    /// <summary>
    /// The vendor this user works for; null for customers and admins (BR-01). A plain id without
    /// a foreign key, because the vendor belongs to another module (ADR-017). From step 2 on it is
    /// copied into the token, and that is where the API takes "which vendor is calling" from.
    /// </summary>
    public Guid? VendorId { get; set; }
}
