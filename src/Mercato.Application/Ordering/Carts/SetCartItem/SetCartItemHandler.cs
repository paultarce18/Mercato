using MediatR;
using Mercato.Application.Common.Abstractions;
using Mercato.Application.Common.Exceptions;
using Mercato.Domain.Common;
using Mercato.Domain.Ordering;
using Microsoft.Extensions.Logging;

namespace Mercato.Application.Ordering.Carts.SetCartItem;

/// <summary>
/// Handles <see cref="SetCartItemCommand"/>. The first use case that changes two modules in one
/// request: the cart (Ordering) and the stock hold (Inventory). Both changes are made on tracked
/// objects and written by a single save, so either both are stored or neither (ADR-029).
/// </summary>
public sealed class SetCartItemHandler : IRequestHandler<SetCartItemCommand>
{
    private readonly ICartRepository cartRepository;
    private readonly IProductCatalog productCatalog;
    private readonly IStockReservation stockReservation;
    private readonly IUnitOfWork unitOfWork;
    private readonly TimeProvider timeProvider;
    private readonly ILogger<SetCartItemHandler> logger;

    public SetCartItemHandler(
        ICartRepository cartRepository,
        IProductCatalog productCatalog,
        IStockReservation stockReservation,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider,
        ILogger<SetCartItemHandler> logger)
    {
        this.cartRepository = cartRepository;
        this.productCatalog = productCatalog;
        this.stockReservation = stockReservation;
        this.unitOfWork = unitOfWork;
        this.timeProvider = timeProvider;
        this.logger = logger;
    }

    public async Task Handle(SetCartItemCommand request, CancellationToken cancellationToken)
    {
        // 1. Ask the Catalog: does the product exist, who sells it, what does it cost?
        //    The price is looked up here, never taken from the client.
        CatalogProduct product = await productCatalog.FindActiveAsync(request.ProductId, cancellationToken).ConfigureAwait(false)
            ?? throw new NotFoundException("Product", request.ProductId);

        // 2. Load the customer's active cart, or start a new one. A new cart already has its id,
        //    which the stock hold needs; it is handed to the repository in step 5.
        Cart? existingCart = await cartRepository.GetActiveByCustomerIdAsync(request.CustomerId, cancellationToken).ConfigureAwait(false);
        Cart cart = existingCart ?? Cart.Create(request.CustomerId);

        // 3. Ask Inventory to hold the units for this cart. Not enough stock: InsufficientStockException
        //    (409), thrown before the cart is touched, so nothing is half done.
        DateTimeOffset now = timeProvider.GetUtcNow();
        DateTimeOffset holdExpiresAt = await stockReservation
            .HoldAsync(request.ProductId, cart.Id, request.Quantity, now, cancellationToken)
            .ConfigureAwait(false);

        // 4. Put the item in the cart. Name and price are copied in, so the cart can be shown
        //    and checked out without reading the Catalog again (TR-12).
        cart.SetItem(
            request.ProductId,
            product.VendorId,
            product.Name,
            new Money(product.PriceAmount, product.PriceCurrency),
            request.Quantity,
            holdExpiresAt);

        if (existingCart is null)
        {
            cartRepository.Add(cart);
        }

        // 5. One save, one transaction: the hold in the inventory schema and the item in the
        //    ordering schema are written together (ADR-029).
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        logger.LogInformation(
            "Cart {CartId} of customer {CustomerId} now holds {Quantity} of product {ProductId}",
            cart.Id,
            request.CustomerId,
            request.Quantity,
            request.ProductId);
    }
}
