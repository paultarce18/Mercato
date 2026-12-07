namespace Mercato.Application.Common.Models;

/// <summary>
/// One page of a larger list, with what a client needs to show paging controls (TR-23).
/// </summary>
public sealed record PagedResult<TItem>(IReadOnlyList<TItem> Items, int Page, int PageSize, int TotalCount)
{
    /// <summary>How many pages exist for this page size; 0 when nothing matched.</summary>
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
}
