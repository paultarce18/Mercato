using FluentValidation;
using Mercato.Application.Common.Behaviours;
using Mercato.Application.Inventory;
using Mercato.Application.Ordering;
using Mercato.Application.Payments;
using Mercato.Application.Shipping;
using Microsoft.Extensions.DependencyInjection;

namespace Mercato.Application;

/// <summary>
/// Registers everything the Application layer provides. Each composition root (Api, Worker)
/// calls it once (TR-05).
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services, string? mediatRLicenseKey)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddMediatR(configuration =>
        {
            // Scan this project for IRequestHandler classes and register them,
            // so a new use case needs no registration line.
            configuration.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly);

            // Behaviours wrap every handler, in the order they are added: logging is the outer layer,
            // then validation, and the concurrency retry sits directly around the handler, so a retry
            // repeats only the handler. <,> means "for any request and response type".
            configuration.AddOpenBehavior(typeof(LoggingBehaviour<,>));
            configuration.AddOpenBehavior(typeof(ValidationBehaviour<,>));
            configuration.AddOpenBehavior(typeof(ConcurrencyRetryBehaviour<,>));

            // The key comes from user-secrets or an environment variable, never from Git (GR-31).
            // Without a key MediatR still works but logs a licence warning.
            if (!string.IsNullOrWhiteSpace(mediatRLicenseKey))
            {
                configuration.LicenseKey = mediatRLicenseKey;
            }
        });

        // Find every AbstractValidator class in this project and register it.
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);

        // The clock every class asks for instead of calling DateTime.UtcNow (GeneralRules §6, BR-14).
        services.AddSingleton(TimeProvider.System);

        // Cross-module ports implemented inside the Application layer: Ordering asks; Inventory, Payments and Shipping answer (TR-12).
        services.AddScoped<IStockReservation, StockReservation>();
        services.AddScoped<IPaymentService, PaymentService>();
        services.AddScoped<IShippingService, ShippingService>();

        return services;
    }
}
