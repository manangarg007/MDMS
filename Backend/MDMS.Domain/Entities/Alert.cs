using MDMS.Domain.Common;
using MDMS.Domain.Enums;

namespace MDMS.Domain.Entities;

public sealed class Alert : BaseEntity, IConcurrencyTracked
{
    public Alert()
    {
    }

    public Alert(Guid id)
    {
        Id = id;
    }

    public Alert(Guid id, DateTimeOffset createdAtUtc)
    {
        Id = id;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid ConcurrencyToken { get; set; }
    public string Code { get; set; } = string.Empty;
    public Guid ZoneId { get; set; }
    public Guid? MeterId { get; set; }
    public Guid? CustomerId { get; set; }
    public AlertRuleType? RuleType { get; set; }
    public decimal? Value { get; set; }
    public decimal? ConsumptionValue { get; set; }
    public decimal? ThresholdValue { get; set; }
    public Guid? UpdatedBy { get; private set; }
    public string? Note { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public AlertSeverity Severity { get; set; } = AlertSeverity.Warning;
    public AlertStatus Status { get; set; } = AlertStatus.Pending;
    public DateTimeOffset? AcknowledgedAtUtc { get; set; }
    public DateTimeOffset? ResolvedAtUtc { get; set; }

    public Zone Zone { get; set; } = null!;
    public Meter? Meter { get; set; }

    public void RecordUpdate(Guid? userId, DateTimeOffset updatedAtUtc)
    {
        UpdatedBy = userId;
        UpdatedAtUtc = updatedAtUtc;
    }
}
