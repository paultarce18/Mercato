using Mercato.Application.Catalog.Categories;
using Mercato.Application.Catalog.Products;
using Mercato.Application.Catalog.Vendors;
using Mercato.Application.Common.Abstractions;
using Mercato.Application.Inventory;
using Mercato.Application.Ordering;
using Mercato.Application.Ordering.Carts;
using Mercato.Application.Ordering.Orders;
using Mercato.Application.Payments;
using Mercato.Application.Shipping;
using Mercato.Infrastructure.Payments;
using Mercato.Infrastructure.Persistence;
using Mercato.Infrastructure.Persistence.Queries;
using Mercato.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Mercato.Infrastructure;

/// <summary>
/// Registers everything Infrastructure provides. Each composition root (Api, Worker) calls it
/// once, so the host projects never need to know how persistence is built (TR-05).
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        // In Development the value comes from user-secrets, elsewhere from an environment
        // variable; it is never committed (GR-31).
        string connectionString = configuration.GetConnectionString("Mercato")
                                  ?? throw new InvalidOperationException("Connection string 'Mercato' is not configured.");

        services.AddDbContext<MercatoDbContext>(options => options.UseSqlServer(connectionString));
        services.AddScoped<IProductQueries, ProductQueries>();
        services.AddScoped<ICategoryQueries, CategoryQueries>();
        services.AddScoped<IVendorQueries, VendorQueries>();
        services.AddScoped<IProductLookup, ProductLookup>(); // Inventory's view on products (TR-12).
        services.AddScoped<IProductCatalog, ProductCatalog>(); // Ordering's view on products (TR-12).
        services.AddScoped<ICartQueries, CartQueries>();
        services.AddScoped<IOrderQueries, OrderQueries>();
        // Write side: repositories, and the unit of work that saves their changes.
        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<IVendorRepository, VendorRepository>();
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IInventoryItemRepository, InventoryItemRepository>();
        services.AddScoped<ICartRepository, CartRepository>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IPaymentRepository, PaymentRepository>();
        services.AddScoped<IShipmentRepository, ShipmentRepository>();

        // External systems (simulated in V1). Stateless, so one instance serves the whole application.
        services.AddSingleton<IPaymentGateway, SimulatedPaymentGateway>();

        // The unit of work IS the request's DbContext: the same object the repositories use,
        // so one save writes everything they changed.
        services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<MercatoDbContext>());

        return services;
    }
}
