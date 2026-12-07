using Mercato.Application.Catalog.Products;
using Mercato.Application.Catalog.Products.GetProductById;
using Mercato.Application.Catalog.Products.ListProducts;
using Mercato.Application.Common.Models;
using Mercato.Domain.Catalog;
using Microsoft.EntityFrameworkCore;

namespace Mercato.Infrastructure.Persistence.Queries;

/// <summary>
/// Adapter for <see cref="IProductQueries"/>: reads products with EF Core projections.
/// </summary>
internal sealed class ProductQueries : IProductQueries
{
    private readonly MercatoDbContext dbContext;

    public ProductQueries(MercatoDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public Task<ProductDto?> GetByIdAsync(Guid productId, CancellationToken cancellationToken)
    {
        // Select(...) makes EF read only these columns and build the DTO directly.
        // No Product object is created, so nothing is tracked for saving.
        return dbContext.Products
            .Where(product => product.Id == productId && product.IsActive)
            .Select(product => new ProductDto(
                product.Id,
                product.VendorId,
                product.CategoryId,
                product.Name,
                product.Description,
                product.Sku,
                product.Price.Amount,
                product.Price.Currency,
                product.ImageUrl))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<PagedResult<ProductListItemDto>> ListAsync(
        string? search,
        Guid? categoryId,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        // Start with the base query. Nothing is sent to the database yet: an IQueryable is a description.
        IQueryable<Product> query = dbContext.Products.Where(product => product.IsActive);

        // Add each filter only when the client asked for it.
        if (!string.IsNullOrWhiteSpace(search))
        {
            // Becomes: WHERE Name LIKE '%search%', sent as a parameter.
            query = query.Where(product => product.Name.Contains(search));
        }

        if (categoryId is not null)
        {
            query = query.Where(product => product.CategoryId == categoryId);
        }

        // First statement: how many rows match in total, for the paging controls.
        int totalCount = await query.CountAsync(cancellationToken).ConfigureAwait(false);

        // Second statement: only the rows of the requested page.
        // The order must be complete (name, then id), otherwise rows could move between pages.
        List<ProductListItemDto> items = await query
            .OrderBy(product => product.Name)
            .ThenBy(product => product.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(product => new ProductListItemDto(
                product.Id,
                product.VendorId,
                product.CategoryId,
                product.Name,
                product.Price.Amount,
                product.Price.Currency,
                product.ImageUrl))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new PagedResult<ProductListItemDto>(items, page, pageSize, totalCount);
    }

    public Task<bool> SkuExistsAsync(Guid vendorId, string sku, CancellationToken cancellationToken)
    {
        // Uses the unique index on (VendorId, Sku), so this is an index seek.
        return dbContext.Products.AnyAsync(product => product.VendorId == vendorId && product.Sku == sku, cancellationToken);
    }
}
