using Mercato.Domain.Payments;

namespace Mercato.Application.Payments;

/// <summary>
/// Port for storing payments (TR-13: one repository per aggregate root).
/// </summary>
public interface IPaymentRepository
{
    /// <summary>Marks a new payment to be inserted at the next save.</summary>
    public void Add(Payment payment);
}
