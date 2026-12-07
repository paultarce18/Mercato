using Mercato.Application.Ordering.Carts.GetCart;

namespace Mercato.Application.Ordering.Carts;

/// <summary>
/// Port for reading carts; implemented in Infrastructure with EF Core (ADR-028).
/// </summary>
public interface ICartQueries
{
    /// <summary>
    /// Returns the customer's active cart grouped by vendor, or null when the customer has none.
    /// <paramref name="now"/> decides which items are flagged as expired.
    /// </summary>
    public Task<CartDto?> GetActiveByCustomerIdAsync(Guid customerId, DateTimeOffset now, CancellationToken cancellationToken);
}
