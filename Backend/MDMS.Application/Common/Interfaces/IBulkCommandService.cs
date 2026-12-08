using MDMS.Application.DTOs;

namespace MDMS.Application.Common.Interfaces;

public interface IBulkCommandService
{
    Task<BulkCommandRequestSummaryDto> CreateBulkCommandAsync(
        CreateBulkCommandRequest request,
        CancellationToken cancellationToken = default);
}
