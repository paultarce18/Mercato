namespace Mercato.Application.Identity;

/// <summary>
/// The names of the claims Mercato puts into its access token (ADR-036). A claim is one
/// statement about the caller, a name with a value. The names are constants because two places
/// must agree on them exactly: the code that writes the token and the code that reads it.
/// </summary>
public static class ClaimNames
{
    /// <summary>"Subject": the id of the user the token was issued to. A standard JWT claim.</summary>
    public const string Subject = "sub";

    /// <summary>The user's role, one of <see cref="RoleNames"/>.</summary>
    public const string Role = "role";

    /// <summary>The vendor a vendor user works for. Only present in tokens of vendor users.</summary>
    public const string VendorId = "vendor_id";
}
