using MDMS.Application.Common.Interfaces;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;

namespace MDMS.Application.Common.Audit;

public static class AuditLogFactory
{
    public static AuditLog Create(
        ICurrentUser currentUser,
        string action,
        string resource,
        string? resourceId,
        string? details,
        AuditLogStatus status = AuditLogStatus.Success)
    {
        var now = DateTimeOffset.UtcNow;
        var userName = !string.IsNullOrWhiteSpace(currentUser.UserName)
            ? currentUser.UserName
            : currentUser.UserId?.ToString() ?? "System";

        return new AuditLog(Guid.NewGuid())
        {
            TimestampUtc = now,
            UserId = currentUser.UserId,
            UserName = userName,
            Action = action,
            Resource = resource,
            ResourceId = resourceId,
            Status = status,
            Details = details
        };
    }
}
