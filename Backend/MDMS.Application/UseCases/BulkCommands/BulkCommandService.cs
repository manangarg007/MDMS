using MDMS.Application.Common.Audit;
using MDMS.Application.Common.Exceptions;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.DTOs;
using MDMS.Domain.Common;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;

namespace MDMS.Application.UseCases.BulkCommands;

public sealed class BulkCommandService : IBulkCommandService
{
    private readonly IApplicationDbContext _db;
    private readonly IAsyncQueryableExecutor _executor;
    private readonly ICurrentUser _currentUser;
    private readonly IMeterCommandPublisher _publisher;

    public BulkCommandService(
        IApplicationDbContext db,
        IAsyncQueryableExecutor executor,
        ICurrentUser currentUser,
        IMeterCommandPublisher publisher)
    {
        _db = db;
        _executor = executor;
        _currentUser = currentUser;
        _publisher = publisher;
    }

    public async Task<BulkCommandRequestSummaryDto> CreateBulkCommandAsync(
        CreateBulkCommandRequest request,
        CancellationToken cancellationToken = default)
    {
        var (userId, role, adminZoneId) = BulkCommandScope.EnsureAuthorizedAdmin(_currentUser);
        var distinctMeterIds = ValidateRequest(request);

        var meters = await _executor.ToListAsync(
            _db.Meters
                .Where(m => distinctMeterIds.Contains(m.Id))
                .Select(m => new
                {
                    m.Id,
                    m.ZoneId,
                    ZoneName = m.Zone.Name,
                    m.Status
                }),
            cancellationToken);

        if (role == UserRole.ZoneAdmin && meters.Any(m => m.ZoneId != adminZoneId!.Value))
        {
            throw new ForbiddenAccessException(
                "Zone administrators can only issue bulk commands to meters in their assigned zone.");
        }

        if (meters.Count != distinctMeterIds.Count)
        {
            throw new DomainValidationException(
                "Bulk command validation failed.",
                new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
                {
                    ["meterIds"] = ["One or more selected meters do not exist."]
                });
        }

        if (meters.Any(m => m.Status == MeterStatus.Deactivated))
        {
            throw new DomainValidationException(
                "Bulk command validation failed.",
                new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
                {
                    ["meterIds"] = ["Cannot issue commands to deactivated meters."]
                });
        }

        var distinctZones = meters
            .Select(m => new { m.ZoneId, m.ZoneName })
            .Distinct()
            .ToArray();

        Guid? requestZoneId = role == UserRole.ZoneAdmin
            ? adminZoneId!.Value
            : distinctZones.Length == 1
                ? distinctZones[0].ZoneId
                : null;

        string? requestZoneName = requestZoneId.HasValue
            ? distinctZones.First(z => z.ZoneId == requestZoneId.Value).ZoneName
            : null;

        var requestedByUserName = await _executor.FirstOrDefaultAsync(
            _db.Users.Where(u => u.Id == userId).Select(u => u.Name),
            cancellationToken) ?? _currentUser.UserName;

        var bulkRequest = new BulkCommandRequest(Guid.NewGuid())
        {
            CommandType = request.CommandType,
            Status = MeterCommandStatus.Pending,
            RequestedByUserId = userId,
            ZoneId = requestZoneId,
            TotalCount = distinctMeterIds.Count,
            SucceededCount = 0,
            FailedCount = 0
        };

        var commands = distinctMeterIds
            .Select(meterId => new MeterCommand(Guid.NewGuid())
            {
                BulkCommandRequestId = bulkRequest.Id,
                MeterId = meterId,
                CommandType = request.CommandType,
                Status = MeterCommandStatus.Pending,
                AttemptCount = 0
            })
            .ToArray();

        await _db.ExecuteInTransactionAsync(async ct =>
        {
            _db.AddEntity(bulkRequest);
            foreach (var command in commands)
            {
                _db.AddEntity(command);
            }

            var auditLog = AuditLogFactory.Create(
                _currentUser,
                "CreateBulkCommand",
                "BulkCommandRequest",
                bulkRequest.Id.ToString(),
                $"Created {request.CommandType} bulk command request for {distinctMeterIds.Count} meter(s).");

            _db.AddEntity(auditLog);
            await _db.SaveChangesAsync(ct);
        }, cancellationToken);

        bulkRequest = await TryPublishAndMarkQueuedAsync(bulkRequest, commands, cancellationToken);

        return new BulkCommandRequestSummaryDto(
            bulkRequest.Id,
            bulkRequest.CommandType,
            bulkRequest.Status,
            bulkRequest.RequestedByUserId,
            requestedByUserName,
            bulkRequest.ZoneId,
            requestZoneName,
            bulkRequest.TotalCount,
            bulkRequest.SucceededCount,
            bulkRequest.FailedCount,
            bulkRequest.CreatedAtUtc,
            bulkRequest.CompletedAtUtc,
            bulkRequest.ErrorMessage);
    }

    private static List<Guid> ValidateRequest(CreateBulkCommandRequest request)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

        if (!Enum.IsDefined(request.CommandType))
        {
            errors["commandType"] = ["A valid meter command type is required."];
        }

        var distinctMeterIds = new List<Guid>();
        if (request.MeterIds is null || request.MeterIds.Count == 0)
        {
            errors["meterIds"] = ["At least one meter must be selected."];
        }
        else
        {
            var seen = new HashSet<Guid>();
            foreach (var meterId in request.MeterIds)
            {
                if (meterId == Guid.Empty)
                {
                    errors["meterIds"] = ["Meter IDs must be valid non-empty GUIDs."];
                    break;
                }

                if (seen.Add(meterId))
                {
                    distinctMeterIds.Add(meterId);
                }
            }
        }

        if (errors.Count > 0)
        {
            throw new DomainValidationException("Bulk command validation failed.", errors);
        }

        return distinctMeterIds;
    }

    private async Task<BulkCommandRequest> TryPublishAndMarkQueuedAsync(
        BulkCommandRequest bulkRequest,
        MeterCommand[] commands,
        CancellationToken cancellationToken)
    {
        var queuedAtUtc = DateTimeOffset.UtcNow;
        var messages = commands
            .Select(command => new MeterCommandMessage(
                command.Id,
                bulkRequest.Id,
                command.MeterId,
                command.CommandType,
                queuedAtUtc))
            .ToArray();

        var published = false;
        string? publishError = null;
        try
        {
            published = await _publisher.PublishBatchAsync(messages, cancellationToken);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            publishError = "Bulk command request was saved, but publishing to the message broker failed.";
        }

        if (!published && publishError is null)
            return bulkRequest;

        var summary = bulkRequest;
        try
        {
            await _db.ExecuteInTransactionAsync(async ct =>
            {
                await _db.LockBulkCommandRequestAsync(bulkRequest.Id, ct);
                var stored = await _executor.FirstOrDefaultAsync(
                    _db.BulkCommandRequests.Where(r => r.Id == bulkRequest.Id), ct);
                if (stored is not null)
                    summary = stored;

                var isPending = stored is null || stored.Status == MeterCommandStatus.Pending;
                if (isPending)
                {
                    _db.UpdateEntity(bulkRequest);
                    bulkRequest.ErrorMessage = publishError;
                    if (published)
                        bulkRequest.Status = MeterCommandStatus.Queued;
                }

                if (published)
                {
                    var pendingIds = await _executor.ToListAsync(
                        _db.MeterCommands.Where(c => c.BulkCommandRequestId == bulkRequest.Id &&
                            c.Status == MeterCommandStatus.Pending).Select(c => c.Id), ct);
                    var pending = pendingIds.ToHashSet();
                    foreach (var command in commands.Where(c => pending.Contains(c.Id)))
                    {
                        _db.UpdateEntity(command);
                        command.Status = MeterCommandStatus.Queued;
                        command.QueuedAtUtc = queuedAtUtc;
                    }
                }
                await _db.SaveChangesAsync(ct);
                if (isPending)
                    summary = bulkRequest;
            }, cancellationToken);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            // The request was saved before publishing, even if the status update failed.
        }

        return summary;
    }
}
