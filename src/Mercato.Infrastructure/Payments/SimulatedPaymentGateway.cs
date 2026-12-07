using System.Globalization;
using Mercato.Application.Payments;
using Microsoft.Extensions.Logging;

namespace Mercato.Infrastructure.Payments;

/// <summary>
/// Stands in for a real payment provider (PLAN.md: external systems are simulated). It accepts
/// every charge at once and invents a transaction reference. No money moves and no network call
/// is made. From Phase 8 the Simulator tool answers asynchronously through a webhook instead
/// (FR-PA-04), and "declined" becomes possible.
/// </summary>
internal sealed class SimulatedPaymentGateway : IPaymentGateway
{
    private readonly ILogger<SimulatedPaymentGateway> logger;

    public SimulatedPaymentGateway(ILogger<SimulatedPaymentGateway> logger)
    {
        this.logger = logger;
    }

    public Task<PaymentGatewayResult> ChargeAsync(Guid orderId, decimal amount, string currency, CancellationToken cancellationToken)
    {
        string providerReference = "SIM-" + Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture)[..12].ToUpperInvariant();

        logger.LogInformation(
            "Simulated payment provider accepted the charge for order {OrderId}, reference {ProviderReference}",
            orderId,
            providerReference);

        // Nothing to wait for, so the finished result is wrapped in a completed task.
        return Task.FromResult(new PaymentGatewayResult(true, providerReference, null));
    }
}
