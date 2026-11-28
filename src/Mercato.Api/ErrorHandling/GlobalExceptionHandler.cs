using Mercato.Domain.Common;
using Mercato.Domain.Inventory;
using Mercato.Domain.Ordering.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Mercato.Api.ErrorHandling;

/// <summary>
/// The single place where exceptions become HTTP error responses (TR-22, EXC-12).
/// ASP.NET Core calls it for every exception that no other code handled.
/// </summary>
internal sealed class GlobalExceptionHandler : IExceptionHandler
{
    private readonly IProblemDetailsService problemDetailsService;
    private readonly ILogger<GlobalExceptionHandler> logger;

    public GlobalExceptionHandler(
        IProblemDetailsService problemDetailsService,
        ILogger<GlobalExceptionHandler> logger)
    {
        this.problemDetailsService = problemDetailsService;
        this.logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        // Decide the status code from the exception type (ARCHITECTURE.md §9).
        int statusCode = exception switch
        {
            VendorOrderNotFoundException or StockHoldNotFoundException => StatusCodes.Status404NotFound,
            MercatoException => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status500InternalServerError,
        };

        bool isServerError = statusCode == StatusCodes.Status500InternalServerError;

        if (isServerError)
        {
            // A bug or an infrastructure failure: log the whole exception object (EXC-09).
            logger.LogError(exception, "Unhandled exception while processing {RequestPath}", httpContext.Request.Path);
        }
        else
        {
            // Expected and handled: a business rule said no (GeneralRules §8, Warning).
            logger.LogWarning(exception, "Business rule violation while processing {RequestPath}", httpContext.Request.Path);
        }

        httpContext.Response.StatusCode = statusCode;

        ProblemDetails problemDetails = new()
        {
            Status = statusCode,

            // A domain message is written for users and safe to show.
            // Anything else may reveal internals, so the client gets a neutral text.
            Detail = isServerError ? "An unexpected error occurred." : exception.Message,
        };

        // Writes the JSON response; the title, type and traceId are filled in by the framework.
        // Returning true tells ASP.NET Core "handled, nothing more to do".
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problemDetails,
            Exception = exception,
        }).ConfigureAwait(false);
    }
}
