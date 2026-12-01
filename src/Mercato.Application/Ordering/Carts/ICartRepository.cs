using Mercato.Domain.Ordering;

namespace Mercato.Application.Ordering.Carts;

/// <summary>
/// Port for loading and storing carts (TR-13: one repository per aggregate root).
/// </summary>
public interface ICartRepository
{
    /// <summary>
    /// Returns the customer's active cart together with its items, or null when the customer has
    /// none. The cart is tracked: changes are written at the next save.
    /// </summary>
    public Task<Cart?> GetActiveByCustomerIdAsync(Guid customerId, CancellationToken cancellationToken);

    /// <summary>Marks a new cart, with the items it already holds, to be inserted at the next save.</summary>
    public void Add(Cart cart);
}
