namespace Mercato.Application.Ordering;

/// <summary>
/// The Ordering module's request to the Payments module: charge an order (FR-PA-01). Owned by
/// Ordering (the caller) and implemented by Payments (TR-12). Like the other ports it changes
/// tracked objects only; the checkout handler saves, so the payment row is written in the same
/// transaction as the order.
/// </summary>
public interface IPaymentService
{
    /// <summary>
    /// Charges the amount for the order with the payment provider and records the payment.
    /// </summary>
    /// <returns>True when the provider accepted the charge, false when it declined.</returns>
    public Task<bool> ChargeAsync(
        Guid orderId,
        decimal amount,
        string currency,
        DateTimeOffset now,
        CancellationToken cancellationToken);
}
