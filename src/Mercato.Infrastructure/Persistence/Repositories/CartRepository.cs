using Mercato.Application.Ordering.Carts;
using Mercato.Domain.Ordering;
using Mercato.Domain.Ordering.Enums;
using Microsoft.EntityFrameworkCore;

namespace Mercato.Infrastructure.Persistence.Repositories;

/// <summary>
/// Adapter for <see cref="ICartRepository"/>: loads and stores carts through EF Core.
/// </summary>
internal sealed class CartRepository : ICartRepository
{
    private readonly MercatoDbContext dbContext;

    public CartRepository(MercatoDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public Task<Cart?> GetActiveByCustomerIdAsync(Guid customerId, CancellationToken cancellationToken)
    {
        // Include loads the items too: the aggregate is only complete with its children (TR-13).
        // The filtered unique index guarantees there is at most one active cart per customer.
        return dbContext.Carts
            .Include(cart => cart.Items)
            .FirstOrDefaultAsync(cart => cart.CustomerId == customerId && cart.Status == CartStatus.Active, cancellationToken);
    }

    public void Add(Cart cart)
    {
        // Starts tracking the cart and the items it already contains as "new".
        dbContext.Carts.Add(cart);
    }
}
