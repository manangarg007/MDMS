using MDMS.Application.Common.Audit;
using MDMS.Application.Common.Exceptions;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Security;
using MDMS.Application.DTOs;
using MDMS.Domain.Common;
using MDMS.Domain.Enums;

namespace MDMS.Application.UseCases.Alerts;

public sealed class AlertService : IAlertService
{
    private readonly IApplicationDbContext _db;
    private readonly IAsyncQueryableExecutor _executor;
    private readonly ICurrentUser _currentUser;

    public AlertService(
        IApplicationDbContext db,
        IAsyncQueryableExecutor executor,
        ICurrentUser currentUser)
    {
        _db = db;
        _executor = executor;
        _currentUser = currentUser;
    }

    public async Task<AlertDto> SetAlertStatusAsync(
        Guid id,
        SetAlertStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUser.IsAuthenticated ||
            (_currentUser.Role != UserRole.ZoneAdmin && _currentUser.Role != UserRole.EnterpriseAdmin))
        {
            throw new ForbiddenAccessException("Only Zone or Enterprise administrators can update alert status.");
        }

        if (!Enum.IsDefined(request.Status))
        {
            throw new DomainValidationException(
                "Invalid alert status.",
                new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
                {
                    ["status"] = ["Alert status must be Pending, Acknowledged, or Resolved."]
                });
        }

        var alert = await _executor.FirstOrDefaultAsync(
            _db.Alerts.Where(a => a.Id == id),
            cancellationToken);

        if (alert is null)
        {
            throw new ResourceNotFoundException($"Alert '{id}' was not found.");
        }

        ConcurrencyGuard.EnsureCurrent(alert.ConcurrencyToken, request.ConcurrencyToken, "Alert");

        if (_currentUser.Role == UserRole.ZoneAdmin &&
            (!_currentUser.ZoneId.HasValue || alert.ZoneId != _currentUser.ZoneId.Value))
        {
            throw new ForbiddenAccessException("Zone administrators can only update alerts in their assigned zone.");
        }

        var now = DateTimeOffset.UtcNow;
        alert.Status = request.Status;

        if (request.Status == AlertStatus.Acknowledged)
        {
            alert.AcknowledgedAtUtc ??= now;
            alert.ResolvedAtUtc = null;
        }
        else if (request.Status == AlertStatus.Resolved)
        {
            alert.AcknowledgedAtUtc ??= now;
            alert.ResolvedAtUtc = now;
        }
        else
        {
            alert.AcknowledgedAtUtc = null;
            alert.ResolvedAtUtc = null;
        }

        var zoneName = await _executor.FirstOrDefaultAsync(
            _db.Zones.Where(z => z.Id == alert.ZoneId).Select(z => z.Name),
            cancellationToken) ?? string.Empty;

        string? meterNumber = null;
        if (alert.MeterId.HasValue)
        {
            var meterId = alert.MeterId.Value;
            meterNumber = await _executor.FirstOrDefaultAsync(
                _db.Meters.Where(m => m.Id == meterId).Select(m => m.MeterNumber),
                cancellationToken);
        }

        var action = request.Status switch
        {
            AlertStatus.Acknowledged => "AcknowledgeAlert",
            AlertStatus.Resolved => "ResolveAlert",
            _ => "UpdateAlertStatus"
        };

        var auditLog = AuditLogFactory.Create(
            _currentUser,
            action,
            "Alert",
            alert.Code,
            $"Changed alert {alert.Code} status to {alert.Status}.");

        _db.UpdateEntity(alert);
        _db.AddEntity(auditLog);
        await _db.SaveChangesAsync(cancellationToken);

        return new AlertDto(
            alert.Id,
            alert.Code,
            alert.ZoneId,
            zoneName,
            alert.MeterId,
            meterNumber,
            alert.Title,
            alert.Message,
            alert.Severity,
            alert.Status,
            alert.CreatedAtUtc,
            alert.AcknowledgedAtUtc,
            alert.ResolvedAtUtc,
            alert.ConcurrencyToken);
    }
}
