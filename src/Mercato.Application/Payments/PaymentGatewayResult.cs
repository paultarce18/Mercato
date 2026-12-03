namespace Mercato.Application.Payments;

/// <summary>
/// The payment provider's answer to a charge: accepted with its reference, or declined with a reason.
/// </summary>
public sealed record PaymentGatewayResult(bool Succeeded, string? ProviderReference, string? FailureReason);
