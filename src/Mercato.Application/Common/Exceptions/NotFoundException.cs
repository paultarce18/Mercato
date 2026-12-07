using Mercato.Domain.Common;

namespace Mercato.Application.Common.Exceptions;

/// <summary>
/// The resource a request refers to does not exist. Mapped to HTTP 404 by the API.
/// Thrown by handlers when a load by id returns nothing.
/// </summary>
public sealed class NotFoundException : MercatoException
{
    public NotFoundException(string resourceName, Guid id)
        : base($"{resourceName} {id} was not found.")
    {
        ResourceName = resourceName;
        Id = id;
    }

    public string ResourceName { get; }

    public Guid Id { get; }
}
