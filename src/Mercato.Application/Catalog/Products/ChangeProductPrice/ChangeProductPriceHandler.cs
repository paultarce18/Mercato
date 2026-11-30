using MediatR;
using Mercato.Application.Common.Abstractions;
using Mercato.Application.Common.Exceptions;
using Mercato.Domain.Catalog;
using Mercato.Domain.Common;
using Microsoft.Extensions.Logging;

namespace Mercato.Application.Catalog.Products.ChangeProductPrice;

/// <summary>
/// Handles <see cref="ChangeProductPriceCommand"/>: load, change through the domain, save.
/// </summary>
public sealed class ChangeProductPriceHandler : IRequestHandler<ChangeProductPriceCommand>
{
    private readonly IProductRepository productRepository;
    private readonly IUnitOfWork unitOfWork;
    private readonly ILogger<ChangeProductPriceHandler> logger;

    public ChangeProductPriceHandler(
        IProductRepository productRepository,
        IUnitOfWork unitOfWork,
        ILogger<ChangeProductPriceHandler> logger)
    {
        this.productRepository = productRepository;
        this.unitOfWork = unitOfWork;
        this.logger = logger;
    }

    public async Task Handle(ChangeProductPriceCommand request, CancellationToken cancellationToken)
    {
        // 1. Load; an unknown id is a 404.
        Product product = await productRepository.GetByIdAsync(request.ProductId, cancellationToken).ConfigureAwait(false)
            ?? throw new NotFoundException(nameof(Product), request.ProductId);

        // 2. The request carries a plain number; the domain works with Money (V1: always EUR, BR-13).
        product.ChangePrice(Money.Euro(request.Price));

        // 3. Save (ADR-029).
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        logger.LogInformation("Price of product {ProductId} changed", product.Id);
    }
}
