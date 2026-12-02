namespace MDMS.Application.Common.Models;

public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int TotalCount,
    int Page,
    int PageSize)
{
    public int TotalPages => PageSize > 0
        ? (int)Math.Ceiling(TotalCount / (double)PageSize)
        : 0;
}

public sealed record ListQueryParams(
    int Page = 1,
    int PageSize = 10,
    string? Search = null,
    string? SortBy = null,
    string SortDirection = "asc");

public enum ChartTimeRange
{
    Day = 1,
    Week = 2,
    Month = 3,
    Year = 4
}

public sealed record ChartSeriesPointDto(
    string Label,
    decimal Value,
    decimal? PreviousValue = null);
