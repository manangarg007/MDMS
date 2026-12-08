using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;

namespace MDMS.Application.Common.Interfaces;

public interface IBulkCommandReadService
{
    Task<PagedResult<BulkCommandRequestSummaryDto>> GetBulkCommandRequestsAsync(
        BulkCommandRequestQueryParams query,
        CancellationToken cancellationToken = default);

    Task<BulkCommandRequestSummaryDto?> GetBulkCommandRequestByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<PagedResult<MeterCommandDto>> GetMeterCommandsAsync(
        Guid bulkCommandRequestId,
        MeterCommandQueryParams query,
        CancellationToken cancellationToken = default);
}
