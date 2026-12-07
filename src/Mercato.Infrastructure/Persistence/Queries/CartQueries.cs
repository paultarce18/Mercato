using Mercato.Application.Ordering.Carts;
using Mercato.Application.Ordering.Carts.GetCart;
using Mercato.Domain.Common;
using Mercato.Domain.Ordering;
using Mercato.Domain.Ordering.Enums;
using Microsoft.EntityFrameworkCore;

namespace Mercato.Infrastructure.Persistence.Queries;

/// <summary>
/// Adapter for <see cref="ICartQueries"/>.
/// <para>
/// Unlike the other query classes it does not project straight from SQL into the DTO. Line
/// totals, the cart total and "is the hold expired" are rules of the Cart aggregate, so the cart
/// is loaded without tracking and those rules are asked, instead of repeating them here. A cart
/// has a handful of rows, so loading it whole costs nothing.
/// </para>
/// </summary>
internal sealed class CartQueries : ICartQueries
{
    private readonly MercatoDbContext dbContext;

    public CartQueries(MercatoDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task<CartDto?> GetActiveByCustomerIdAsync(Guid customerId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        // AsNoTracking: this is a read, nothing will be saved, so EF Core keeps no snapshot of the objects.
        Cart? cart = await dbContext.Carts
            .AsNoTracking()
            .Include(candidate => candidate.Items)
            .FirstOrDefaultAsync(candidate => candidate.CustomerId == customerId && candidate.Status == CartStatus.Active, cancellationToken)
            .ConfigureAwait(false);

        if (cart is null)
        {
            return null;
        }

        // Grouping happens here, in memory: SQL's GROUP BY collapses rows into totals and cannot
        // return groups that still contain their rows. Sorted, so the response is stable.
        List<CartVendorGroupDto> vendors = cart.Items
            .GroupBy(item => item.VendorId)
            .OrderBy(vendorItems => vendorItems.Key)
            .Select(vendorItems => new CartVendorGroupDto(
                vendorItems.Key,
                vendorItems
                    .OrderBy(item => item.ProductName, StringComparer.Ordinal)
                    .Select(item => ToItemDto(item, now))
                    .ToList(),
                vendorItems.Sum(item => item.LineTotal.Amount)))
            .ToList();

        return new CartDto(
            cart.Id,
            vendors,
            cart.GetTotal().Amount,
            Money.DefaultCurrency,
            cart.Items.Any(item => item.IsHoldExpiredAt(now)));
    }

    private static CartItemDto ToItemDto(CartItem item, DateTimeOffset now)
    {
        // LineTotal and IsHoldExpiredAt are the aggregate's own rules (FR-CA-04: an expired item is flagged).
        return new CartItemDto(
            item.ProductId,
            item.ProductName,
            item.UnitPrice.Amount,
            item.Quantity,
            item.LineTotal.Amount,
            item.HoldExpiresAt,
            item.IsHoldExpiredAt(now));
    }
}
