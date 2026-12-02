namespace MDMS.Application.Common.Models;

public static class PaginationBounds
{
    public const int DefaultPage = 1;
    public const int DefaultPageSize = 10;
    public const int MaxPageSize = 100;

    public static (int Page, int PageSize) Clamp(int page, int pageSize)
    {
        var safePage = page < 1 ? DefaultPage : page;
        var safeSize = pageSize < 1 ? DefaultPageSize : Math.Min(pageSize, MaxPageSize);
        return (safePage, safeSize);
    }

    public static bool IsDescending(string? sortDirection) =>
        string.Equals(sortDirection?.Trim(), "desc", StringComparison.OrdinalIgnoreCase);
}
