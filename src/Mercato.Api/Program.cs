using System.Text.Json.Serialization;
using Asp.Versioning;
using Mercato.Api.ErrorHandling;
using Mercato.Api.Middleware;
using Mercato.Application;
using Mercato.Application.Identity;
using Mercato.Infrastructure;
using Mercato.Infrastructure.Identity;
using Mercato.Infrastructure.Persistence;
using Mercato.Infrastructure.Persistence.Seeding;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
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

// Authentication (ADR-036): "who is calling?". The JWT bearer handler reads the header
// "Authorization: Bearer <token>" of every request and validates the token. "Bearer" means:
// whoever carries (bears) the token is accepted as its owner, so it must travel over HTTPS only.
// Naming the scheme as the default makes [Authorize] use it without saying so on every controller.
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer();

// What "valid" means. Configured this way (and not inside AddJwtBearer) because the values come
// from JwtOptions, which exists only once the container is built; Configure<T> hands it in then.
builder.Services
    .AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtOptions>>((bearerOptions, jwtOptions) =>
    {
        JwtOptions jwt = jwtOptions.Value;

        // By default .NET renames incoming claims to long legacy names ("role" becomes
        // "http://schemas.microsoft.com/ws/2008/06/identity/claims/role"). Off: a claim keeps the name it has in the token.
        bearerOptions.MapInboundClaims = false;

        bearerOptions.TokenValidationParameters = new TokenValidationParameters
        {
            // 1. Signature: was the token signed with our key, and is it unchanged since?
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Convert.FromBase64String(jwt.SigningKey)),

            // 2. Issuer: did this API issue it?
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,

            // 3. Audience: was it issued for this API? Without this check a token made for
            //    another application that trusts the same issuer would be accepted here.
            ValidateAudience = true,
            ValidAudience = jwt.Audience,

            // 4. Lifetime: not expired. The default tolerance for clock differences is 5 minutes,
            //    which would turn a 15-minute token into a 20-minute one; 30 seconds is enough.
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),

            // Which claims ASP.NET Core treats as "the name" and "the roles" of the caller.
            // [Authorize(Roles = "Admin")] compares against the claim named here.
            NameClaimType = ClaimNames.Subject,
            RoleClaimType = ClaimNames.Role,
        };
    });

// Authorisation: "may this caller do this?". Needed for [Authorize]; roles and policies follow in step 5.
builder.Services.AddAuthorization();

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

// Order matters: first find out who is calling (fills HttpContext.User from the token), then
// decide whether they may ([Authorize]), and only then run the controller action.
// A request without a token still passes UseAuthentication, as an anonymous caller; it is
// UseAuthorization that answers 401 when the endpoint requires a logged-in user.
app.UseAuthentication();
app.UseAuthorization();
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
