namespace Mercato.Application.Ordering;

/// <summary>
/// What the Ordering module needs to know about a product: plain values, copied into the cart
/// item so that Ordering never has to read the Catalog again (TR-12).
/// </summary>
public sealed record CatalogProduct(Guid ProductId, Guid VendorId, string Name, decimal PriceAmount, string PriceCurrency);
