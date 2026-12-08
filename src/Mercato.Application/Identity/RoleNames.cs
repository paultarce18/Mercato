namespace Mercato.Application.Identity;

/// <summary>
/// The names of the roles used in V1 (REQUIREMENTS-V1 §2). A user has exactly one of them (BR-01).
/// They are constants because a role name is needed in places that only accept constants, such as
/// <c>[Authorize(Roles = RoleNames.Admin)]</c> on a controller (Phase 4, step 5), and because a
/// typing mistake in a role name would otherwise only show up as a 403 at run time.
/// </summary>
public static class RoleNames
{
    /// <summary>Runs the marketplace: creates vendors, vendor users and categories.</summary>
    public const string Admin = "Admin";

    /// <summary>Works for exactly one vendor: manages its products, stock and vendor orders.</summary>
    public const string Vendor = "Vendor";

    /// <summary>Shops: has a cart, checks out and sees their own orders.</summary>
    public const string Customer = "Customer";

    /// <summary>All role names, for code that has to treat every role the same way (seeding).</summary>
    public static IReadOnlyList<string> All { get; } = [Admin, Vendor, Customer];
}
