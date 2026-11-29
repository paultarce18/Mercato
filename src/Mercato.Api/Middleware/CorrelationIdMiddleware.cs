namespace Mercato.Api.Middleware;

/// <summary>
/// Gives every request one id and attaches it to all log lines written while the request runs (TR-22).
/// A client may send its own id in the X-Correlation-ID header; otherwise one is generated.
/// </summary>
internal sealed class CorrelationIdMiddleware
{
    private const string HeaderName = "X-Correlation-ID";

    // The header comes from outside, so it is untrusted: cap its length before it reaches the logs.
    private const int MaxLength = 64;

    // The rest of the pipeline: calling it passes the request on to the next middleware.
    private readonly RequestDelegate next;
    private readonly ILogger<CorrelationIdMiddleware> logger;

    public CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
    {
        this.next = next;
        this.logger = logger;
    }

    public async Task InvokeAsync(HttpContext httpContext)
    {
        // On the way in: take the caller's id if it is usable, otherwise create one.
        string? incomingId = httpContext.Request.Headers[HeaderName].FirstOrDefault();
        string correlationId = !string.IsNullOrWhiteSpace(incomingId) && incomingId.Length <= MaxLength
            ? incomingId
            : Guid.NewGuid().ToString();

        // Send it back, so the caller can quote it when reporting a problem.
        httpContext.Response.Headers[HeaderName] = correlationId;

        // Everything logged inside this block, by any class, carries the CorrelationId property.
        using (logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId }))
        {
            await next(httpContext).ConfigureAwait(false);
        }
    }
}
