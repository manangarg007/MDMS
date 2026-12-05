using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;

namespace MDMS.Application.Common.Interfaces;

public interface IAuditLogReadService
{
    Task<PagedResult<AuditLogDto>> GetAuditLogsAsync(
        AuditLogQueryParams query,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AuditLogDto>> GetAuditLogExportAsync(
        AuditLogQueryParams query, CancellationToken cancellationToken = default);
}
