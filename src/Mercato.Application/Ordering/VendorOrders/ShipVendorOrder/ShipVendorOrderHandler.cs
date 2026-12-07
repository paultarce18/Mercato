using MediatR;
using Mercato.Application.Common.Abstractions;
using Mercato.Application.Common.Exceptions;
using Mercato.Application.Ordering.Orders;
using Mercato.Domain.Ordering;
using Microsoft.Extensions.Logging;

namespace Mercato.Application.Ordering.VendorOrders.ShipVendorOrder;

/// <summary>
/// Handles <see cref="ShipVendorOrderCommand"/>. The order changes state (Ordering), the units
/// leave the warehouse (Inventory) and a shipment is created (Shipping); one save writes all
/// three. It has no validator: both ids come from the route, which only matches GUIDs, and
/// everything else is a rule of the order's state machine.
/// </summary>
public sealed class ShipVendorOrderHandler : IRequestHandler<ShipVendorOrderCommand, ShipVendorOrderResult>
{
    private readonly IOrderRepository orderRepository;
    private readonly IStockReservation stockReservation;
    private readonly IShippingService shippingService;
    private readonly IUnitOfWork unitOfWork;
    private readonly TimeProvider timeProvider;
    private readonly ILogger<ShipVendorOrderHandler> logger;

    public ShipVendorOrderHandler(
        IOrderRepository orderRepository,
        IStockReservation stockReservation,
        IShippingService shippingService,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider,
        ILogger<ShipVendorOrderHandler> logger)
    {
        this.orderRepository = orderRepository;
        this.stockReservation = stockReservation;
        this.shippingService = shippingService;
        this.unitOfWork = unitOfWork;
        this.timeProvider = timeProvider;
        this.logger = logger;
    }

    public async Task<ShipVendorOrderResult> Handle(ShipVendorOrderCommand request, CancellationToken cancellationToken)
    {
        // 1. The URL names a vendor order, but the aggregate root is the order: load the order
        //    that contains it (TR-13).
        Order order = await orderRepository.GetByVendorOrderIdAsync(request.VendorOrderId, cancellationToken).ConfigureAwait(false)
            ?? throw new NotFoundException("Vendor order", request.VendorOrderId);

        VendorOrder vendorOrder = order.VendorOrders.First(candidate => candidate.Id == request.VendorOrderId);

        // 2. A vendor may only ship its own part (BR-02). Another vendor's id gets the same 404
        //    as an unknown one, so the answer does not reveal that the vendor order exists.
        if (vendorOrder.VendorId != request.VendorId)
        {
            throw new NotFoundException("Vendor order", request.VendorOrderId);
        }

        // 3. The state machine decides: only a Paid order, only Pending -> Shipped. Anything else
        //    throws InvalidOrderTransitionException (409). It also raises the order's Version,
        //    so two vendors shipping at the same instant cannot both save unnoticed (TR-43).
        order.MarkVendorOrderShipped(request.VendorOrderId);

        // 4. The units leave the warehouse: Reserved and OnHand go down (FR-IN-05).
        foreach (OrderItem item in vendorOrder.Items)
        {
            await stockReservation.ShipAsync(item.ProductId, item.Quantity, cancellationToken).ConfigureAwait(false);
        }

        // 5. The Shipping module creates the shipment and its tracking number.
        ShipmentInfo shipment = shippingService.CreateShipment(request.VendorOrderId, request.VendorId, timeProvider.GetUtcNow());

        // 6. One save, one transaction: ordering, inventory and shipping change together (ADR-029).
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        logger.LogInformation(
            "Vendor order {VendorOrderId} of order {OrderId} shipped by vendor {VendorId} as shipment {ShipmentId}",
            request.VendorOrderId,
            order.Id,
            request.VendorId,
            shipment.ShipmentId);

        return new ShipVendorOrderResult(shipment.ShipmentId, shipment.TrackingNumber);
    }
}
