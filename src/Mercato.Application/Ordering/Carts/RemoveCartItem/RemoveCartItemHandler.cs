using MediatR;
using Mercato.Application.Common.Abstractions;
using Mercato.Domain.Ordering;
using Microsoft.Extensions.Logging;

namespace Mercato.Application.Ordering.Carts.RemoveCartItem;

/// <summary>
/// Handles <see cref="RemoveCartItemCommand"/>: takes the item out of the cart and releases its
/// stock hold, saved together like in SetCartItemHandler. It has no validator: both ids come
/// from the route, which only matches well-formed GUIDs.
/// </summary>
public sealed class RemoveCartItemHandler : IRequestHandler<RemoveCartItemCommand>
{
    private readonly ICartRepository cartRepository;
    private readonly IStockReservation stockReservation;
    private readonly IUnitOfWork unitOfWork;
    private readonly ILogger<RemoveCartItemHandler> logger;

    public RemoveCartItemHandler(
        ICartRepository cartRepository,
        IStockReservation stockReservation,
        IUnitOfWork unitOfWork,
        ILogger<RemoveCartItemHandler> logger)
    {
        this.cartRepository = cartRepository;
        this.stockReservation = stockReservation;
        this.unitOfWork = unitOfWork;
        this.logger = logger;
    }

    public async Task Handle(RemoveCartItemCommand request, CancellationToken cancellationToken)
    {
        Cart? cart = await cartRepository.GetActiveByCustomerIdAsync(request.CustomerId, cancellationToken).ConfigureAwait(false);

        // No cart: the product is certainly not in it. The wanted end state already holds,
        // so this is a success, not a 404. That keeps DELETE idempotent: a retry does no harm.
        if (cart is null)
        {
            return;
        }

        // 1. Remove through the aggregate root. There is no "delete" call for the child: EF Core
        //    sees that the item left the cart's list and deletes its row at the save.
        //    A no-op when the product is not in the cart.
        cart.RemoveItem(request.ProductId);

        // 2. Give the units back to the pool now instead of waiting for the hold to expire.
        await stockReservation.ReleaseHoldAsync(request.ProductId, cart.Id, cancellationToken).ConfigureAwait(false);

        // 3. One save, one transaction: the cart item and the stock hold disappear together (ADR-029).
        //    If nothing changed, no SQL is sent.
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        logger.LogInformation(
            "Product {ProductId} removed from cart {CartId} of customer {CustomerId}",
            request.ProductId,
            cart.Id,
            request.CustomerId);
    }
}
