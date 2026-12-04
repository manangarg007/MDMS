using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;

namespace MDMS.Application.Common.Interfaces;

public interface IMeterReadService
{
    Task<PagedResult<MeterDto>> GetMetersAsync(
        MeterQueryParams query,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MeterDto>> GetMetersForExportAsync(
        MeterQueryParams query,
        CancellationToken cancellationToken = default);

    Task<MeterDetailsDto?> GetMeterByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<PagedResult<MeterReadingDto>> GetMeterReadingsAsync(
        Guid meterId,
        MeterReadingQueryParams query,
        CancellationToken cancellationToken = default);

    Task<bool> MeterExistsAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}
