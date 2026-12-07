using MediatR;
using Mercato.Application.Common.Abstractions;
using Mercato.Application.Common.Exceptions;
using Mercato.Domain.Catalog;
using Microsoft.Extensions.Logging;

namespace Mercato.Application.Catalog.Products.UpdateProduct;

/// <summary>
/// Handles <see cref="UpdateProductCommand"/>: load the aggregate, change it through its own
/// method, save. IRequestHandler with one type argument is the form for commands without a result.
/// </summary>
public sealed class UpdateProductHandler : IRequestHandler<UpdateProductCommand>
{
    private readonly IProductRepository productRepository;
    private readonly IUnitOfWork unitOfWork;
    private readonly ILogger<UpdateProductHandler> logger;

    public UpdateProductHandler(
        IProductRepository productRepository,
        IUnitOfWork unitOfWork,
        ILogger<UpdateProductHandler> logger)
    {
        this.productRepository = productRepository;
        this.unitOfWork = unitOfWork;
        this.logger = logger;
    }

    public async Task Handle(UpdateProductCommand request, CancellationToken cancellationToken)
    {
        // 1. Load. No product with this id means the URL points at nothing: 404.
        Product product = await productRepository.GetByIdAsync(request.ProductId, cancellationToken).ConfigureAwait(false)
            ?? throw new NotFoundException(nameof(Product), request.ProductId);

        // 2. Change through the domain method, which checks the rules again.
        product.Update(request.CategoryId, request.Name, request.Description, request.ImageUrl);

        // 3. Save. EF Core compares the product with what it loaded and updates only the changed columns
        //    (ADR-029: the handler saves explicitly).
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // A business event: identifier only (GeneralRules §8).
        logger.LogInformation("Product {ProductId} updated", product.Id);
    }
}
