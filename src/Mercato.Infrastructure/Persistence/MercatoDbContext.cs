using Mercato.Application.Common.Abstractions;
using Mercato.Application.Common.Exceptions;
using Mercato.Domain.Catalog;
using Mercato.Domain.Common;
using Mercato.Domain.Inventory;
using Mercato.Domain.Notifications;
using Mercato.Domain.Ordering;
using Mercato.Domain.Payments;
using Mercato.Domain.Shipping;
using Mercato.Infrastructure.Identity;
using Mercato.Infrastructure.Persistence.Configurations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Mercato.Infrastructure.Persistence;

/// <summary>
/// The EF Core entry point to the database: one instance is one unit of work. Load aggregates,
/// change them through their methods, call SaveChangesAsync, and EF writes everything that changed
/// in one transaction. It exposes one <see cref="DbSet{TEntity}"/> per aggregate root (TR-13);
/// child entities such as cart items are reached through their root and have no DbSet of their own.
/// The base class is Identity's own DbContext (ADR-035): it is a normal <see cref="DbContext"/> that
/// additionally brings the DbSets and the mapping for users and roles (Users, Roles, UserRoles, ...),
/// so users are saved through this same context and in the same database. The three type arguments
/// say: our user class, Identity's role class, and Guid as the key type of both.
/// </summary>
public sealed class MercatoDbContext : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>, IUnitOfWork
{
    // SQL Server error numbers for "this value already exists".
    private const int DuplicateKeyInUniqueIndex = 2601;
    private const int UniqueConstraintViolation = 2627;

    /// <summary>
    /// The options carry the connection string and the SQL Server provider. They are supplied by
    /// dependency injection when the context is registered in the Api project, never set here.
    /// </summary>
    public MercatoDbContext(DbContextOptions<MercatoDbContext> options)
        : base(options)
    {
    }

    // Catalog module
    public DbSet<Vendor> Vendors => Set<Vendor>();

    public DbSet<Category> Categories => Set<Category>();

    public DbSet<Product> Products => Set<Product>();

    // Inventory module
    public DbSet<InventoryItem> InventoryItems => Set<InventoryItem>();

    // Ordering module
    public DbSet<Cart> Carts => Set<Cart>();

    public DbSet<Order> Orders => Set<Order>();

    // Payments, Shipping and Notifications modules
    public DbSet<Payment> Payments => Set<Payment>();

    public DbSet<Shipment> Shipments => Set<Shipment>();

    public DbSet<Notification> Notifications => Set<Notification>();

    /// <summary>
    /// The one place every save goes through. Database exceptions that the application can react
    /// to are translated here into application exceptions, so that handlers and behaviours do
    /// not need to know EF Core or SQL Server (TR-03). Everything else travels on unchanged.
    /// </summary>
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        try
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            // An UPDATE or DELETE with "WHERE RowVersion = @read" matched no row: another request
            // changed the row first (TR-43). Must be caught before DbUpdateException, its base type.
            throw new ConcurrencyConflictException(exception);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: DuplicateKeyInUniqueIndex or UniqueConstraintViolation })
        {
            // A unique index or constraint rejected the row: it exists already.
            throw new DuplicateException(exception);
        }
    }

    /// <summary>Forgets everything this context has loaded or changed, without saving (see IUnitOfWork).</summary>
    public void DiscardChanges() => ChangeTracker.Clear();

    /// <summary>
    /// Called once by EF when it builds its model of tables, columns and keys.
    /// The parameter is named "builder" because that is its name in the Identity base class.
    /// </summary>
    protected override void OnModelCreating(ModelBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        // First: Identity defines its seven entity types here (keys, column lengths, indexes).
        // Leaving this call out fails at start-up with "the entity type IdentityUserLogin<Guid>
        // requires a primary key to be defined".
        base.OnModelCreating(builder);

        // Then move those tables into the "identity" schema; it changes what the base call set up,
        // so it must come after it.
        IdentityConfiguration.Apply(builder);

        // Domain events live only in memory (they are dispatched after saving, TR-24),
        // so EF must not try to map them to tables.
        builder.Ignore<DomainEvent>();

        // Finds every IEntityTypeConfiguration<T> class in this assembly and applies it, so adding
        // a new aggregate means adding a configuration class and nothing else here.
        builder.ApplyConfigurationsFromAssembly(typeof(MercatoDbContext).Assembly);
    }
}
