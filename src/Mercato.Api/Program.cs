using System.Text.Json.Serialization;
using Asp.Versioning;
using Mercato.Api.ErrorHandling;
using Mercato.Api.Middleware;
using Mercato.Application;
using Mercato.Infrastructure;
using Mercato.Infrastructure.Persistence;
using Mercato.Infrastructure.Persistence.Seeding;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;
using Serilog;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// Services (Phase 3 adds Application/Infrastructure registrations, versioning, middleware).
// API versioning (TR-23): the version is part of the URL, e.g. /api/v1/products.
builder.Services
    .AddApiVersioning(options =>
    {
        //options.DefaultApiVersion = new ApiVersion(1, 0);
        options.ApiVersionReader = new UrlSegmentApiVersionReader(); // Read the version from the URL path.
        options.ReportApiVersions = true; // Response header "api-supported-versions" tells clients what exists.
    })
    .AddMvc() // Versioning support for controllers.
    .AddApiExplorer(options =>
    {
        options.GroupNameFormat = "'v'VVV"; // Version 1.0 is named "v1": the OpenAPI document name.
        options.SubstituteApiVersionInUrl = true; // Show /api/v1/... in the document, not the placeholder.
    })
    .AddOpenApi(); // One OpenAPI document per API version (replaces the plain AddOpenApi()).

builder.Services.AddProblemDetails(); // The standard JSON error format (RFC 9457).
builder.Services.AddExceptionHandler<GlobalExceptionHandler>(); // Our class that maps exceptions to it (TR-22).
builder.Services.AddInfrastructure(builder.Configuration);
// Finds the controller classes in this project. Enums are written to JSON as their names ("Paid"),
// not as numbers, so the API contract does not depend on the order of the enum members.
builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// The same setting for the OpenAPI document, which reads its JSON options from here.
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
// Application layer: MediatR and (later) validators and behaviours.
builder.Services.AddApplication(builder.Configuration["MediatR:LicenseKey"]);

// Logging: Serilog becomes the engine behind ILogger<T>; sinks and levels come from appsettings (GeneralRules §8).
builder.Services.AddSerilog((services, loggerConfiguration) => loggerConfiguration
    .ReadFrom.Configuration(builder.Configuration)
    .ReadFrom.Services(services));

WebApplication app = builder.Build();

// First of all: every log line of the request, including the summary line, gets the correlation id.
app.UseMiddleware<CorrelationIdMiddleware>();

// One summary line per request: method, path, status code, duration.
// Outermost, so it sees the final status code, including the ones GlobalExceptionHandler sets.
app.UseSerilogRequestLogging();

// HTTP request pipeline.
// Wraps everything below - order matters for this - strategic placement here. it wraps everything below, so any exception thrown later ends up in GlobalExceptionHandler.
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().WithDocumentPerVersion(); // /openapi/v1.json, later also /openapi/v2.json.
    app.MapScalarApiReference(); // A web page at /scalar that displays that document and can send requests.
}

app.UseHttpsRedirection();
app.MapControllers();

// Development only (TR-42): apply pending EF migrations, then insert demo data.
// In production, migrations are applied by the deployment pipeline, never by the app itself.
if (app.Environment.IsDevelopment())
{
    // Startup code runs outside any request, so there is no scope yet; create one to resolve the scoped DbContext.
    using IServiceScope scope = app.Services.CreateScope(); // The scope only guarantees that two requests never share the same DbContext object in memory
    MercatoDbContext db = scope.ServiceProvider.GetRequiredService<MercatoDbContext>();
    await db.Database.MigrateAsync().ConfigureAwait(false); // Creates the database if missing, then runs any migrations not yet applied.
    // RoleManager is Identity's service for roles; it was registered by AddInfrastructure and is scoped like the DbContext it saves through.
    RoleManager<IdentityRole<Guid>> roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
    await DevelopmentDataSeeder.SeedAsync(db, roleManager).ConfigureAwait(false); // Inserts the roles, then demo vendors, categories, products and stock (each skipped if already there).
}

app.Run();
