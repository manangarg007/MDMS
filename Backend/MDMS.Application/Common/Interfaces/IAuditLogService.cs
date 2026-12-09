using MDMS.Domain.Enums;

namespace MDMS.Application.Common.Interfaces;

public interface IAuditLogService
{
    Task RecordAsync(
        string action,
        string resource,
        string? resourceId,
        string? details,
        AuditLogStatus status = AuditLogStatus.Success,
        CancellationToken cancellationToken = default);
}
