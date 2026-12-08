using System.Globalization;
using Asp.Versioning;
using Mercato.Application.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Mercato.Api.Controllers;

/// <summary>
/// HTTP entry point for authentication. Step 2 of Phase 4 only has "who am I"; register, log in,
/// refresh and log out follow in steps 3 and 4.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/auth")]
public sealed class AuthController : ControllerBase
{
    /// <summary>Returns the caller's id, role and vendor, as stated in the access token.</summary>
    [HttpGet("me")]
    [Authorize] // No valid token: the request never reaches this method and the answer is 401.
    [ProducesResponseType<CurrentUserResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public ActionResult<CurrentUserResponse> GetMe()
    {
        // "User" is filled by the authentication middleware from the validated token: one Claim
        // object per entry of the payload. Nothing is read from the database here.
        // No MediatR message either: there is no use case, only a look at the token. From step 5
        // the claims are read in one place (ICurrentUser) instead of in controllers.
        string? subject = User.FindFirst(ClaimNames.Subject)?.Value;
        string? role = User.FindFirst(ClaimNames.Role)?.Value;

        // Cannot happen with a token this API issued; a token without them is treated as no token.
        if (!Guid.TryParse(subject, CultureInfo.InvariantCulture, out Guid userId) || string.IsNullOrEmpty(role))
        {
            return Unauthorized();
        }

        string? vendor = User.FindFirst(ClaimNames.VendorId)?.Value;
        Guid? vendorId = Guid.TryParse(vendor, CultureInfo.InvariantCulture, out Guid parsedVendorId) ? parsedVendorId : null;

        return Ok(new CurrentUserResponse(userId, role, vendorId));
    }
}
