using MediatR;
using Mercato.Application.Common.Abstractions;
using Mercato.Domain.Catalog;
using Mercato.Domain.Common;
using Microsoft.Extensions.Logging;

namespace Mercato.Application.Catalog.Products.CreateProduct;

/// <summary>
/// Handles <see cref="CreateProductCommand"/>: create through the domain, add, save.
/// The validator has already checked that the vendor and category exist and the SKU is free.
/// </summary>
public sealed class CreateProductHandler : IRequestHandler<CreateProductCommand, Guid>
{
    private readonly IProductRepository productRepository;
    private readonly IUnitOfWork unitOfWork;
    private readonly ILogger<CreateProductHandler> logger;

    public CreateProductHandler(
        IProductRepository productRepository,
        IUnitOfWork unitOfWork,
        ILogger<CreateProductHandler> logger)
    {
        this.productRepository = productRepository;
        this.unitOfWork = unitOfWork;
        this.logger = logger;
    }

    public async Task<Guid> Handle(CreateProductCommand request, CancellationToken cancellationToken)
    {
        // 1. The request carries a plain number; the domain works with Money (V1: always EUR, BR-13).
        Product product = Product.Create(
            request.VendorId,
            request.CategoryId,
            request.Name,
            request.Description,
            request.Sku,
            Money.Euro(request.Price),
            request.ImageUrl);

        // 2. Still only in memory: EF Core now knows this product must be inserted.
        productRepository.Add(product);

        // 3. The INSERT is sent here, in one transaction (ADR-029: the handler saves explicitly).
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // A business event: identifiers only (GeneralRules §8).
        logger.LogInformation("Product {ProductId} created for vendor {VendorId}", product.Id, product.VendorId);

        return product.Id;
    }
}
