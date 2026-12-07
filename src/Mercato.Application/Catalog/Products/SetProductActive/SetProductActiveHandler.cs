using MediatR;
using Mercato.Application.Common.Abstractions;
using Mercato.Application.Common.Exceptions;
using Mercato.Domain.Catalog;
using Microsoft.Extensions.Logging;

namespace Mercato.Application.Catalog.Products.SetProductActive;

/// <summary>
/// Handles <see cref="SetProductActiveCommand"/>: load, activate or deactivate, save.
/// It has no validator: the command has nothing to check besides the id, which the handler does.
/// </summary>
public sealed class SetProductActiveHandler : IRequestHandler<SetProductActiveCommand>
{
    private readonly IProductRepository productRepository;
    private readonly IUnitOfWork unitOfWork;
    private readonly ILogger<SetProductActiveHandler> logger;

    public SetProductActiveHandler(
        IProductRepository productRepository,
        IUnitOfWork unitOfWork,
        ILogger<SetProductActiveHandler> logger)
    {
        this.productRepository = productRepository;
        this.unitOfWork = unitOfWork;
        this.logger = logger;
    }

    public async Task Handle(SetProductActiveCommand request, CancellationToken cancellationToken)
    {
        // The repository returns inactive products too, otherwise a hidden product could never be shown again.
        Product product = await productRepository.GetByIdAsync(request.ProductId, cancellationToken).ConfigureAwait(false)
            ?? throw new NotFoundException(nameof(Product), request.ProductId);

        if (request.IsActive)
        {
            product.Activate();
        }
        else
        {
            product.Deactivate();
        }

        // If the product already was in the requested state, nothing changed and no UPDATE is sent.
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        logger.LogInformation("Product {ProductId} active flag set to {IsActive}", product.Id, request.IsActive);
    }
}
