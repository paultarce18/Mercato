namespace Mercato.Application.Payments;

/// <summary>
/// Port to the external payment provider (TR-03). In V1 it is implemented by a simulation in
/// Infrastructure; a real provider would be another adapter behind the same interface.
/// </summary>
public interface IPaymentGateway
{
    /// <summary>Asks the provider to charge the amount for the order (V1: authorise and capture in one step).</summary>
    public Task<PaymentGatewayResult> ChargeAsync(Guid orderId, decimal amount, string currency, CancellationToken cancellationToken);
}
