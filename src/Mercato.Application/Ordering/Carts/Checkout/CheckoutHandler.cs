using MediatR;
using Mercato.Application.Common.Abstractions;
using Mercato.Application.Common.Exceptions;
using Mercato.Application.Ordering.Orders;
using Mercato.Domain.Ordering;
using Microsoft.Extensions.Logging;

namespace Mercato.Application.Ordering.Carts.Checkout;

/// <summary>
/// Handles <see cref="CheckoutCommand"/>: the use case that touches the most modules. The cart
/// and the order (Ordering), the stock (Inventory) and the payment (Payments) all change, and a
/// single save writes them in one transaction: there is never an order without reserved stock
/// or a payment without an order (ADR-029). The rules themselves live in the aggregates; this
/// class only puts the steps in order.
/// </summary>
public sealed class CheckoutHandler : IRequestHandler<CheckoutCommand, CheckoutResult>
{
    private readonly ICartRepository cartRepository;
    private readonly IOrderRepository orderRepository;
    private readonly IStockReservation stockReservation;
    private readonly IPaymentService paymentService;
    private readonly IUnitOfWork unitOfWork;
    private readonly TimeProvider timeProvider;
    private readonly ILogger<CheckoutHandler> logger;

    public CheckoutHandler(
        ICartRepository cartRepository,
        IOrderRepository orderRepository,
        IStockReservation stockReservation,
        IPaymentService paymentService,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider,
        ILogger<CheckoutHandler> logger)
    {
        this.cartRepository = cartRepository;
        this.orderRepository = orderRepository;
        this.stockReservation = stockReservation;
        this.paymentService = paymentService;
        this.unitOfWork = unitOfWork;
        this.timeProvider = timeProvider;
        this.logger = logger;
    }

    public async Task<CheckoutResult> Handle(CheckoutCommand request, CancellationToken cancellationToken)
    {
        // 1. Load the cart. A customer who never added anything has none: 404.
        Cart cart = await cartRepository.GetActiveByCustomerIdAsync(request.CustomerId, cancellationToken).ConfigureAwait(false)
            ?? throw new NotFoundException("Active cart of customer", request.CustomerId);

        DateTimeOffset now = timeProvider.GetUtcNow();
        ShippingAddress shippingAddress = new(request.Recipient, request.Street, request.PostalCode, request.City, request.Country);

        // 2. The cart turns itself into an order: it refuses when it is empty or a hold has expired
        //    (409), splits the lines into one vendor order per vendor (FR-OR-03), copies names and
        //    prices so they are frozen (BR-04), and becomes CheckedOut.
        Order order = cart.Checkout(OrderNumberGenerator.Generate(now), shippingAddress, now);

        // 3. Each 15-minute hold becomes a reservation for the order (FR-IN-05).
        foreach (CartItem item in cart.Items)
        {
            await stockReservation.ConfirmAsync(item.ProductId, cart.Id, now, cancellationToken).ConfigureAwait(false);
        }

        orderRepository.Add(order);

        // 4. Charge the total (FR-PA-01). In Phase 3 the provider is simulated and answers at once
        //    (ADR-034); from Phase 8 the answer arrives later through an event and a saga.
        bool charged = await paymentService
            .ChargeAsync(order.Id, order.Total.Amount, order.Total.Currency, now, cancellationToken)
            .ConfigureAwait(false);

        if (charged)
        {
            order.MarkPaid();
        }

        // A declined charge leaves the order Placed. Rejecting it and releasing the reservations
        // (FR-PA-05) is built in Phase 8; the simulated provider never declines.

        // 5. One save, one transaction, four schemas: ordering, inventory, payments.
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // Identifiers only: the shipping address is personal data and never logged (GeneralRules §8).
        logger.LogInformation(
            "Order {OrderId} placed by customer {CustomerId} from cart {CartId}; paid: {IsPaid}",
            order.Id,
            request.CustomerId,
            cart.Id,
            charged);

        return new CheckoutResult(order.Id, order.OrderNumber);
    }
}
