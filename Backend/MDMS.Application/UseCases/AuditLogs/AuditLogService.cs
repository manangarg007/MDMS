using MDMS.Application.Common.Audit;
using MDMS.Application.Common.Interfaces;
using MDMS.Domain.Enums;

namespace MDMS.Application.UseCases.AuditLogs;

public sealed class AuditLogService : IAuditLogService
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUser _currentUser;

    public AuditLogService(IApplicationDbContext db, ICurrentUser currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    public async Task RecordAsync(
        string action,
        string resource,
        string? resourceId,
        string? details,
        AuditLogStatus status = AuditLogStatus.Success,
        CancellationToken cancellationToken = default)
    {
        var auditLog = AuditLogFactory.Create(_currentUser, action, resource, resourceId, details, status);
        _db.AddEntity(auditLog);
        await _db.SaveChangesAsync(cancellationToken);
    }
}
