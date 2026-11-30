using MediatR;
using Mercato.Application.Common.Abstractions;
using Mercato.Application.Common.Exceptions;
using Mercato.Domain.Inventory;
using Microsoft.Extensions.Logging;

namespace Mercato.Application.Inventory.SetStock;

/// <summary>
/// Handles <see cref="SetStockCommand"/>. A product created through the API has no stock record
/// yet, so the first call creates it and later calls change it.
/// </summary>
public sealed class SetStockHandler : IRequestHandler<SetStockCommand>
{
    private readonly IInventoryItemRepository inventoryItemRepository;
    private readonly IProductLookup productLookup;
    private readonly IUnitOfWork unitOfWork;
    private readonly TimeProvider timeProvider;
    private readonly ILogger<SetStockHandler> logger;

    public SetStockHandler(
        IInventoryItemRepository inventoryItemRepository,
        IProductLookup productLookup,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider,
        ILogger<SetStockHandler> logger)
    {
        this.inventoryItemRepository = inventoryItemRepository;
        this.productLookup = productLookup;
        this.unitOfWork = unitOfWork;
        this.timeProvider = timeProvider;
        this.logger = logger;
    }

    public async Task Handle(SetStockCommand request, CancellationToken cancellationToken)
    {
        InventoryItem? inventoryItem = await inventoryItemRepository
            .GetByProductIdAsync(request.ProductId, cancellationToken)
            .ConfigureAwait(false);

        if (inventoryItem is null)
        {
            // First stock entry for this product. The stock record carries the owning vendor (TR-15),
            // which only the Catalog module knows; an unknown product is a 404.
            Guid vendorId = await productLookup.FindVendorIdAsync(request.ProductId, cancellationToken).ConfigureAwait(false)
                ?? throw new NotFoundException("Product", request.ProductId);

            inventoryItem = InventoryItem.Create(request.ProductId, vendorId, request.Quantity);
            inventoryItemRepository.Add(inventoryItem);
        }
        else
        {
            // The domain refuses a number below what is already reserved or held (BR-05):
            // StockBelowCommitmentException, mapped to 409. The current time comes from the injected clock.
            inventoryItem.SetOnHand(request.Quantity, timeProvider.GetUtcNow());
        }

        // Save (ADR-029). For an existing record the UPDATE includes "WHERE RowVersion = ...".
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        logger.LogInformation("Stock of product {ProductId} set to {Quantity}", request.ProductId, request.Quantity);
    }
}
