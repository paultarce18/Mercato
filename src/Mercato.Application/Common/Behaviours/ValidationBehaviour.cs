using FluentValidation;
using FluentValidation.Results;
using MediatR;

namespace Mercato.Application.Common.Behaviours;

/// <summary>
/// Runs before every handler (TR-21): validates the message with all validators registered
/// for its type and stops the request when a rule fails. Written once, applies to every use case.
/// </summary>
public sealed class ValidationBehaviour<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    // All validators for this message type; empty when the message has none (queries, for example).
    private readonly IEnumerable<IValidator<TRequest>> validators;

    public ValidationBehaviour(IEnumerable<IValidator<TRequest>> validators)
    {
        this.validators = validators;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        List<ValidationFailure> failures = [];

        foreach (IValidator<TRequest> validator in validators)
        {
            ValidationResult result = await validator.ValidateAsync(request, cancellationToken).ConfigureAwait(false);
            failures.AddRange(result.Errors);
        }

        if (failures.Count > 0)
        {
            // Caught by GlobalExceptionHandler and turned into a 400 response.
            throw new ValidationException(failures);
        }

        // "next" is the rest of the chain: the next behaviour, or the handler itself.
        return await next(cancellationToken).ConfigureAwait(false);
    }
}
