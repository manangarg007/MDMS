namespace MDMS.Web.Models.Api;

/// <summary>
/// Matches GET /api/zones' PagedResult contract: items, totalCount, page, pageSize, plus the computed totalPages.
/// The response shape is confirmed by the Backend source; a live response was not available to verify in this workspace.
/// </summary>
public sealed record PagedResultDto<T>
{
    public IReadOnlyList<T> Items { get; init; } = [];
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
       

    public int TotalPages => PageSize > 0
        ? (int)Math.Ceiling(TotalCount / (double)PageSize)
        : 0;

    public static PagedResultDto<T> Empty(int page = 1, int pageSize = 10) =>
        new()
        {
            Items = [],
            TotalCount = 0,
            Page = page,
            PageSize = pageSize
        };
}
