using Asp.Versioning;
using MediatR;
using Mercato.Application.Catalog.Vendors.CreateVendor;
using Microsoft.AspNetCore.Mvc;

namespace Mercato.Api.Controllers;

/// <summary>
/// HTTP entry point for vendors (FR-VN-01).
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/vendors")]
public sealed class VendorsController : ControllerBase
{
    private readonly ISender sender;

    public VendorsController(ISender sender)
    {
        this.sender = sender;
    }

    /// <summary>Creates a vendor and returns its id.</summary>
    [HttpPost]
    [ProducesResponseType<Guid>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<Guid>> CreateAsync(CreateVendorRequest request, CancellationToken cancellationToken)
    {
        // Translate the HTTP body into the application message and send it.
        Guid vendorId = await sender
            .Send(new CreateVendorCommand(request.Name, request.ContactEmail), cancellationToken)
            .ConfigureAwait(false);

        // 201 Created, with the address of the new resource in the Location header.
        return Created($"/api/v1/vendors/{vendorId}", vendorId);
    }
}
