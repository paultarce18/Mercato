namespace Mercato.Application.Common.Abstractions;

/// <summary>
/// Port for saving. Writes every change made in the current request to the database
/// in one transaction: all of them or none.
/// </summary>
public interface IUnitOfWork
{
    /// <summary>Saves all pending changes and returns the number of rows written.</summary>
    public Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
