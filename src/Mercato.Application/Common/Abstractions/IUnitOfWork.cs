namespace Mercato.Application.Common.Abstractions;

/// <summary>
/// Port for saving. Writes every change made in the current request to the database
/// in one transaction: all of them or none.
/// </summary>
public interface IUnitOfWork
{
    /// <summary>Saves all pending changes and returns the number of rows written.</summary>
    public Task<int> SaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Forgets every object loaded or changed in this request without saving anything.
    /// Used before a use case is run again after a concurrency conflict, so that the second
    /// attempt reads fresh data instead of the stale objects of the first.
    /// </summary>
    public void DiscardChanges();
}
