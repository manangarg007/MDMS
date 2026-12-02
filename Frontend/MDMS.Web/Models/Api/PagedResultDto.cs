namespace MDMS.Web.Models.Api;

public sealed record PagedResultDto<T>(
    IReadOnlyList<T> Items,
    int TotalCount,
    int Page,
    int PageSize)
{
    public int TotalPages => PageSize > 0
        ? (int)Math.Ceiling(TotalCount / (double)PageSize)
        : 0;

    public static PagedResultDto<T> Empty(int page = 1, int pageSize = 10) =>
        new([], 0, page, pageSize);
}
