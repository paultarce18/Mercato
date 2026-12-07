using MediatR;
using Mercato.Application.Common.Abstractions;
using Mercato.Domain.Catalog;
using Microsoft.Extensions.Logging;

namespace Mercato.Application.Catalog.Vendors.CreateVendor;

/// <summary>
/// Handles <see cref="CreateVendorCommand"/>: create through the domain, add, save.
/// </summary>
public sealed class CreateVendorHandler : IRequestHandler<CreateVendorCommand, Guid>
{
    private readonly ILogger<CreateVendorHandler> logger;

    private readonly IVendorRepository vendorRepository;
    private readonly IUnitOfWork unitOfWork;

    public CreateVendorHandler(IVendorRepository vendorRepository, IUnitOfWork unitOfWork, ILogger<CreateVendorHandler> logger)
    {
        this.vendorRepository = vendorRepository;
        this.unitOfWork = unitOfWork;
        this.logger = logger;
    }

    public async Task<Guid> Handle(CreateVendorCommand request, CancellationToken cancellationToken)
    {
        // 1. The domain creates the object and checks its rules (name not empty, max length).
        Vendor vendor = Vendor.Create(request.Name, request.ContactEmail);

        // 2. Still only in memory: EF Core now knows this vendor must be inserted.
        vendorRepository.Add(vendor);

        // 3. The INSERT is sent here, in one transaction (ADR-029: the handler saves explicitly).
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // A business event worth finding later: Information level, identifiers as named values.
        logger.LogInformation("Vendor {VendorId} created", vendor.Id);

        return vendor.Id;
    }
}
