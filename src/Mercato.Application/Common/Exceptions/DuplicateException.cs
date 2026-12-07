using Mercato.Domain.Common;

namespace Mercato.Application.Common.Exceptions;

/// <summary>
/// A save failed because it would have created something that must exist only once: a unique
/// index in the database rejected it (the same SKU twice for one vendor, a second active cart
/// from a double click). The index is the guard that also holds when two requests race past
/// the check in the validator. Mapped to HTTP 409.
/// </summary>
public sealed class DuplicateException : MercatoException
{
    public DuplicateException(Exception innerException)
        : base("This already exists, or another request created it at the same time.", innerException)
    {
    }
}
