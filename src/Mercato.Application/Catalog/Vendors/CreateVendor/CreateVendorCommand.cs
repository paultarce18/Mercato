using MediatR;

namespace Mercato.Application.Catalog.Vendors.CreateVendor;

/// <summary>
/// The message "create a vendor with this name and contact email" (FR-VN-01). Returns the id of the new vendor.
/// </summary>
public sealed record CreateVendorCommand(string Name, string ContactEmail) : IRequest<Guid>;

