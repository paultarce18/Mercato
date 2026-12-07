using Mercato.Application.Ordering;
using Mercato.Domain.Common;
using Mercato.Domain.Payments;

namespace Mercato.Application.Payments;

/// <summary>
/// The Payments module's answer to <see cref="IPaymentService"/>: records a payment, asks the
/// provider and stores the outcome on the payment. It never saves; the checkout handler does.
/// </summary>
internal sealed class PaymentService : IPaymentService
{
    private readonly IPaymentRepository paymentRepository;
    private readonly IPaymentGateway paymentGateway;

    public PaymentService(IPaymentRepository paymentRepository, IPaymentGateway paymentGateway)
    {
        this.paymentRepository = paymentRepository;
        this.paymentGateway = paymentGateway;
    }

    public async Task<bool> ChargeAsync(
        Guid orderId,
        decimal amount,
        string currency,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        // The payment starts as Pending, exactly as it will when the answer arrives later (Phase 8).
        Payment payment = Payment.Create(orderId, new Money(amount, currency), now);
        paymentRepository.Add(payment);

        PaymentGatewayResult result = await paymentGateway.ChargeAsync(orderId, amount, currency, cancellationToken).ConfigureAwait(false);

        if (result.Succeeded)
        {
            // A provider that reports success must name its transaction; anything else is a broken adapter.
            payment.MarkSucceeded(result.ProviderReference
                ?? throw new InvalidOperationException("The payment gateway reported success without a provider reference."));
        }
        else
        {
            payment.MarkDeclined(result.FailureReason ?? "Declined by the payment provider.");
        }

        return result.Succeeded;
    }
}
