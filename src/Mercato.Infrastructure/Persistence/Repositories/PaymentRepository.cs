using Mercato.Application.Payments;
using Mercato.Domain.Payments;

namespace Mercato.Infrastructure.Persistence.Repositories;

/// <summary>
/// Adapter for <see cref="IPaymentRepository"/>: stores payments through EF Core.
/// </summary>
internal sealed class PaymentRepository : IPaymentRepository
{
    private readonly MercatoDbContext dbContext;

    public PaymentRepository(MercatoDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public void Add(Payment payment)
    {
        // Starts tracking the payment as "new". Nothing is written until SaveChangesAsync.
        dbContext.Payments.Add(payment);
    }
}
