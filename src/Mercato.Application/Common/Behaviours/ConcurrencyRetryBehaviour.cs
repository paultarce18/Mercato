using MediatR;
using Mercato.Application.Common.Abstractions;
using Mercato.Application.Common.Exceptions;
using Microsoft.Extensions.Logging;

namespace Mercato.Application.Common.Behaviours;

/// <summary>
/// Runs directly around the handler. When a save fails because another request changed the same
/// data first (FR-IN-04, TR-43), it discards what was loaded and runs the handler again, a
/// limited number of times. The second run reads the current data, so the domain rules decide
/// on the real state: the buyer who lost the race for the last unit gets "not enough stock"
/// instead of a technical error.
/// </summary>
public sealed class ConcurrencyRetryBehaviour<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    // Bounded on purpose: endless retries would turn heavy contention into an outage.
    private const int MaxAttempts = 3;

    private readonly IUnitOfWork unitOfWork;
    private readonly ILogger<ConcurrencyRetryBehaviour<TRequest, TResponse>> logger;

    public ConcurrencyRetryBehaviour(
        IUnitOfWork unitOfWork,
        ILogger<ConcurrencyRetryBehaviour<TRequest, TResponse>> logger)
    {
        this.unitOfWork = unitOfWork;
        this.logger = logger;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        int attempt = 1;

        while (true)
        {
            try
            {
                // "next" is the handler; calling it again runs the whole use case from the top.
                return await next(cancellationToken).ConfigureAwait(false);
            }
            catch (ConcurrencyConflictException exception) when (attempt < MaxAttempts)
            {
                // Not rethrown, which is safe here: the failed save wrote nothing (one transaction),
                // and the use case is repeated as a whole. On the last attempt the filter above no
                // longer matches, so the exception travels on to the global handler (409).
                logger.LogWarning(
                    exception,
                    "Concurrency conflict in {RequestName}, attempt {Attempt} of {MaxAttempts}; running it again",
                    typeof(TRequest).Name,
                    attempt,
                    MaxAttempts);

                // The DbContext still holds the stale objects of the failed attempt. Without this,
                // the repositories would hand the same objects back and the retry would fail again.
                unitOfWork.DiscardChanges();
                attempt++;
            }
        }
    }
}
