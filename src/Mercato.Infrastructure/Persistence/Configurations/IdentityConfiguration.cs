using Mercato.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Mercato.Infrastructure.Persistence.Configurations;

/// <summary>
/// Places the tables of ASP.NET Core Identity in the "identity" schema, one schema per module
/// like the rest of the database (TR-41, ADR-035). Identity has already defined the columns, keys
/// and indexes of these tables in its own base class; this class only changes where they live
/// and what they are called. Without it they would be dbo.AspNetUsers, dbo.AspNetRoles and so on.
/// It is a static helper and not an IEntityTypeConfiguration class, because it touches seven
/// entity types and one file per type would be seven files with one line each.
/// </summary>
internal static class IdentityConfiguration
{
    private const string Schema = "identity";

    /// <summary>Must be called after the base class has built the Identity model.</summary>
    public static void Apply(ModelBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        // Used in V1: the users, the three roles, and which user has which role.
        builder.Entity<ApplicationUser>(user =>
        {
            user.ToTable("Users", Schema);

            // Our code creates the id (see ApplicationUser); the database must never generate it.
            user.Property(candidate => candidate.Id).ValueGeneratedNever();
        });

        builder.Entity<IdentityRole<Guid>>(role =>
        {
            role.ToTable("Roles", Schema);
            role.Property(candidate => candidate.Id).ValueGeneratedNever();
        });

        builder.Entity<IdentityUserRole<Guid>>().ToTable("UserRoles", Schema);

        // Part of Identity's model but not used in V1. They stay empty:
        // extra claims per user or per role, logins through external providers (Google, ...),
        // and tokens Identity stores for a user (for example authenticator keys).
        builder.Entity<IdentityUserClaim<Guid>>().ToTable("UserClaims", Schema);
        builder.Entity<IdentityRoleClaim<Guid>>().ToTable("RoleClaims", Schema);
        builder.Entity<IdentityUserLogin<Guid>>().ToTable("UserLogins", Schema);
        builder.Entity<IdentityUserToken<Guid>>().ToTable("UserTokens", Schema);
    }
}
