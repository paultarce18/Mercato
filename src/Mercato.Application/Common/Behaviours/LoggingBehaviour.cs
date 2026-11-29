using MediatR;
using Microsoft.Extensions.Logging;

namespace Mercato.Application.Common.Behaviours;

/// <summary>
/// Runs around every handler (TR-21) and logs which use case ran and how long it took.
/// Failures are not logged here: the exception travels on to the global handler, which logs it once.
/// </summary>
public sealed class LoggingBehaviour<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly ILogger<LoggingBehaviour<TRequest, TResponse>> logger;

    // The clock is injected, never read from a static API, so tests can replace it (GeneralRules §6).
    private readonly TimeProvider timeProvider;

    public LoggingBehaviour(ILogger<LoggingBehaviour<TRequest, TResponse>> logger, TimeProvider timeProvider)
    {
        this.logger = logger;
        this.timeProvider = timeProvider;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        // Only the name of the message is logged, never its content: it may hold personal data (GeneralRules §8).
        string requestName = typeof(TRequest).Name;
        long startTimestamp = timeProvider.GetTimestamp();

        logger.LogDebug("Handling {RequestName}", requestName);

        // The rest of the chain: validation, then the handler.
        TResponse response = await next(cancellationToken).ConfigureAwait(false);

        double elapsedMilliseconds = timeProvider.GetElapsedTime(startTimestamp).TotalMilliseconds;
        logger.LogDebug("Handled {RequestName} in {ElapsedMilliseconds:0.0} ms", requestName, elapsedMilliseconds);

        return response;
    }
}
