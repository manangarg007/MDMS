using MDMS.Application.Common.Audit;
using MDMS.Application.Common.Exceptions;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Security;
using MDMS.Application.DTOs;
using MDMS.Domain.Common;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;

namespace MDMS.Application.UseCases.Alerts;

public sealed class AlertService : IAlertService
{
    private readonly IApplicationDbContext _db;
    private readonly IAsyncQueryableExecutor _executor;
    private readonly ICurrentUser _currentUser;
    private readonly IOpenAlertStore _openAlerts;
    private readonly IAuditLogService? _auditLogs;

    public AlertService(
        IApplicationDbContext db,
        IAsyncQueryableExecutor executor,
        ICurrentUser currentUser,
        IOpenAlertStore openAlerts,
        IAuditLogService? auditLogs = null)
    {
        _db = db;
        _executor = executor;
        _currentUser = currentUser;
        _openAlerts = openAlerts;
        _auditLogs = auditLogs;
    }

    public async Task<Alert?> CreateHighConsumptionAlertAsync(
        Guid meterId,
        decimal consumption,
        CancellationToken cancellationToken = default)
    {
        var meter = await _executor.FirstOrDefaultAsync(
            _db.Meters.Where(m => m.Id == meterId),
            cancellationToken)
            ?? throw new ResourceNotFoundException($"Meter '{meterId}' was not found.");

        if (meter.Status != MeterStatus.Active)
            return null;

        var threshold = await _executor.FirstOrDefaultAsync(
            _db.ZoneSettings.Where(s => s.ZoneId == meter.ZoneId)
                .Select(s => (decimal?)s.HighConsumptionThreshold),
            cancellationToken);

        if (threshold is null || !AlertRuleEvaluator.ShouldCreateAlert(consumption, threshold.Value))
            return null;

        const AlertRuleType rule = AlertRuleType.HighConsumption;
        var alreadyOpen = await _executor.AnyAsync(
            _db.Alerts.Where(a => a.MeterId == meterId && a.RuleType == rule &&
                (a.Status == AlertStatus.Open || a.Status == AlertStatus.Acknowledged)),
            cancellationToken);

        if (alreadyOpen)
            return null;

        var alert = new Alert
        {
            MeterId = meter.Id,
            CustomerId = meter.OwnerId,
            ZoneId = meter.ZoneId,
            RuleType = rule,
            Severity = AlertSeverity.Critical,
            Status = AlertStatus.Open,
            ConsumptionValue = consumption,
            Value = consumption,
            ThresholdValue = threshold.Value,
            Title = "High consumption",
            Message = $"Consumption exceeded the zone threshold for meter {meter.MeterNumber}."
        };
        alert.Code = $"AL-{alert.Id.ToString("N")[..29]}";

        var inserted = false;
        await _db.ExecuteInTransactionAsync(async ct =>
        {
            inserted = await _openAlerts.TryInsertOpenAlertAsync(alert, ct);
            if (!inserted)
                return;

            var notification = new Notification
            {
                UserId = meter.OwnerId,
                Type = NotificationType.HighConsumption,
                Title = alert.Title,
                Message = alert.Message
            };
            notification.Code = $"NT-{notification.Id.ToString("N")[..29]}";
            _db.AddEntity(notification);
            await _db.SaveChangesAsync(ct);
        }, cancellationToken);
        return inserted ? alert : null;
    }

    public async Task<AlertDto> SetAlertStatusAsync(
        Guid id,
        SetAlertStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await SetAlertStatusCoreAsync(id, request, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            if (_auditLogs is not null)
            {
                try
                {
                    await _auditLogs.RecordAsync(
                        request.Status == AlertStatus.Acknowledged ? "AcknowledgeAlert" : "ResolveAlert",
                        "Alert", id.ToString("D"), exception.Message, AuditLogStatus.Failed, cancellationToken);
                }
                catch (Exception auditException) when (auditException is not OperationCanceledException)
                {
                    // A failed audit must not hide the original lifecycle failure.
                }
            }

            throw;
        }
    }

    private async Task<AlertDto> SetAlertStatusCoreAsync(
        Guid id,
        SetAlertStatusRequest request,
        CancellationToken cancellationToken)
    {
        if (!_currentUser.IsAuthenticated ||
            (_currentUser.Role != UserRole.ZoneAdmin && _currentUser.Role != UserRole.EnterpriseAdmin))
            throw new ForbiddenAccessException("Only Zone or Enterprise administrators can update alert status.");

        if (!Enum.IsDefined(request.Status))
        {
            throw new DomainValidationException(
                "Invalid alert status.",
                new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
                {
                    ["status"] = ["Alert status must be Open, Pending, Acknowledged, or Resolved."]
                });
        }

        var alert = await _executor.FirstOrDefaultAsync(
            _db.Alerts.Where(a => a.Id == id),
            cancellationToken);

        if (alert is null)
        {
            throw new ResourceNotFoundException($"Alert '{id}' was not found.");
        }

        if (_currentUser.Role == UserRole.ZoneAdmin &&
            (!_currentUser.ZoneId.HasValue || alert.ZoneId != _currentUser.ZoneId.Value))
        {
            throw new ForbiddenAccessException("Zone administrators can only update alerts in their assigned zone.");
        }

        ConcurrencyGuard.EnsureCurrent(alert.ConcurrencyToken, request.ConcurrencyToken, "Alert");

        if (request.RequireNote && string.IsNullOrWhiteSpace(request.Note))
            throw new DomainValidationException("A note is required when changing an alert lifecycle status.");
        if (request.Note is { Length: > 2000 })
            throw new DomainValidationException("Alert notes must be 2000 characters or fewer.");

        var validTransition = (alert.Status, request.Status) switch
        {
            (AlertStatus.Open, AlertStatus.Acknowledged) => true,
            (AlertStatus.Pending, AlertStatus.Acknowledged) => true,
            (AlertStatus.Acknowledged, AlertStatus.Resolved) => true,
            _ => false
        };
        if (!validTransition)
            throw new DomainValidationException($"Invalid alert transition from {alert.Status} to {request.Status}. Alerts cannot be reopened or skip a lifecycle step.");

        var fromStatus = alert.Status;
        var toStatus = request.Status;
        var trimmedNote = request.Note?.Trim();
        var auditNote = trimmedNote is null
            ? null
            : trimmedNote.Length > 1000 ? trimmedNote[..1000] : trimmedNote;
        var now = DateTimeOffset.UtcNow;
        alert.Status = request.Status;
        alert.Note = trimmedNote;
        alert.RecordUpdate(_currentUser.UserId, now);

        if (request.Status == AlertStatus.Acknowledged)
        {
            alert.AcknowledgedAtUtc ??= now;
            alert.ResolvedAtUtc = null;
        }
        else if (request.Status == AlertStatus.Resolved)
        {
            alert.AcknowledgedAtUtc ??= now;
            alert.ResolvedAtUtc ??= now;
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
            $"Alert {alert.Code}: {fromStatus} -> {toStatus}." +
            (string.IsNullOrWhiteSpace(auditNote) ? string.Empty : $" Note: {auditNote}"));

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
            alert.ConcurrencyToken,
            alert.ConsumptionValue,
            alert.RuleType is AlertRuleType.AbnormalReadingFrequency or AlertRuleType.InactiveMeter ? null : alert.ThresholdValue,
            alert.RuleType,
            alert.Value ?? alert.ConsumptionValue,
            alert.ThresholdValue,
            alert.Note,
            alert.UpdatedBy,
            alert.UpdatedAtUtc);
    }
}
