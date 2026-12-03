using Mercato.Domain.Common;

namespace Mercato.Application.Common.Exceptions;

/// <summary>
/// A save failed because another request changed the same data after this request had read it
/// (optimistic concurrency, TR-43). Infrastructure throws it in place of the EF Core exception,
/// so the Application layer does not need to know EF Core. The retry behaviour catches it and
/// runs the use case again; if it still fails after the last attempt it is mapped to HTTP 409.
/// </summary>
public sealed class ConcurrencyConflictException : MercatoException
{
    public ConcurrencyConflictException(Exception innerException)
        : base("The data was changed by another request at the same time. Please try again.", innerException)
    {
    }
}
