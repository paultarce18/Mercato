using System.Globalization;

namespace Mercato.Application.Ordering.Orders;

/// <summary>
/// Creates the number a customer sees instead of the order's Guid (TR-45), for example
/// MER-20261203-4F7A2C1B: prefix, date, eight random hexadecimal characters (ADR-034).
/// Uniqueness is guaranteed by the unique index on Orders.OrderNumber, not by this class;
/// a collision would be rejected by the database and reported as a conflict.
/// </summary>
public static class OrderNumberGenerator
{
    private const int RandomPartLength = 8;

    public static string Generate(DateTimeOffset now)
    {
        // Invariant culture: the number must look the same on every server, whatever its regional settings.
        string datePart = now.UtcDateTime.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        string randomPart = Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture)[..RandomPartLength].ToUpperInvariant();

        return $"MER-{datePart}-{randomPart}";
    }
}
