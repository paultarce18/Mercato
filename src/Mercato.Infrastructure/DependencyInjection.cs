using Mercato.Application.Catalog.Categories;
using Mercato.Application.Catalog.Products;
using Mercato.Application.Catalog.Vendors;
using Mercato.Application.Common.Abstractions;
using Mercato.Application.Identity;
using Mercato.Application.Inventory;
using Mercato.Application.Ordering;
using Mercato.Application.Ordering.Carts;
using Mercato.Application.Ordering.Orders;
using Mercato.Application.Payments;
using Mercato.Application.Shipping;
using Mercato.Infrastructure.Identity;
using Mercato.Infrastructure.Payments;
using Mercato.Infrastructure.Persistence;
using Mercato.Infrastructure.Persistence.Queries;
using Mercato.Infrastructure.Persistence.Repositories;
using Microsoft.AspNetCore.Identity;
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

        // ASP.NET Core Identity (ADR-035). AddIdentityCore registers the services that manage users:
        // UserManager (create a user, hash and check a password), the password hasher and the
        // validators. It is the "core" variant on purpose: AddIdentity would also set up cookie
        // login and redirects to a login page, which an API that works with tokens does not want.
        // AddRoles adds RoleManager; AddEntityFrameworkStores tells both managers to load and save
        // through MercatoDbContext, the same scoped instance the repositories use.
        // Password and lockout rules stay at Identity's defaults until login is built (step 3).
        services
            .AddIdentityCore<ApplicationUser>()
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<MercatoDbContext>();

        // Access tokens (ADR-036). The options pattern: bind the "Jwt" configuration section to a
        // class once, check it, and let any class ask for IOptions<JwtOptions>.
        // ValidateOnStart runs the checks when the application starts, so a missing signing key
        // stops the start with a clear message instead of failing at the first login.
        services
            .AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .Validate(options => !string.IsNullOrWhiteSpace(options.Issuer), "Jwt:Issuer is not configured.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.Audience), "Jwt:Audience is not configured.")
            .Validate(options => options.AccessTokenMinutes > 0, "Jwt:AccessTokenMinutes must be greater than zero.")
            .Validate(
                options => options.HasUsableSigningKey(),
                "Jwt:SigningKey is missing or too short. It must be Base64 text of at least 32 bytes, stored in user-secrets (never in appsettings).")
            .ValidateOnStart();

        // Stateless, so one instance serves the whole application.
        services.AddSingleton<ITokenService, JwtTokenService>();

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
