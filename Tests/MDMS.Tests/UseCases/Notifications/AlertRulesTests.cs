using MDMS.Application.UseCases.Alerts;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;

namespace MDMS.Tests.UseCases.Notifications;

public sealed class AlertRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);
    private readonly Meter _meter = new() { ZoneId = Guid.NewGuid(), OwnerId = Guid.NewGuid(), LastReadingAtUtc = Now };

    [Theory]
    [InlineData(19, false)]
    [InlineData(20, false)]
    [InlineData(21, true)]
    public void HighConsumption_IsCriticalOnlyAboveThreshold(int consumption, bool breach)
    {
        var alerts = Evaluate([Reading(consumption)]);
        AssertRule(alerts, AlertRuleType.HighConsumption, AlertSeverity.Critical, breach, consumption, 20);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    public void LowConsumption_IsWarningOnlyBelowThreshold(int consumption, bool breach)
    {
        var alerts = Evaluate([Reading(consumption)]);
        AssertRule(alerts, AlertRuleType.LowConsumption, AlertSeverity.Warning, breach, consumption, 2);
    }

    [Theory]
    [InlineData(0, true, 1)]
    [InlineData(1, false, 1)]
    [InlineData(2, false, 3)]
    [InlineData(3, false, 3)]
    [InlineData(4, true, 3)]
    public void ReadingFrequency_WarnsOnlyOutsideBothLimits(int count, bool breach, int limit)
    {
        var readings = Enumerable.Range(0, count).Select(i => Reading(10, Now.AddSeconds(-i))).ToList();
        readings.Add(Reading(10, Now.AddMinutes(-15)));
        readings.Add(Reading(10, Now.AddSeconds(1)));

        AssertRule(Evaluate(readings), AlertRuleType.AbnormalReadingFrequency, AlertSeverity.Warning, breach, count, limit);
    }

    [Theory]
    [InlineData(23, false)]
    [InlineData(24, true)]
    [InlineData(25, true)]
    public void InactiveMeter_WarnsAtOrBeyondThresholdWithoutNewReading(int hours, bool breach)
    {
        _meter.LastReadingAtUtc = Now.AddHours(-hours);
        AssertRule(Evaluate([]), AlertRuleType.InactiveMeter, AlertSeverity.Warning, breach, hours, 24);
    }

    [Theory]
    [InlineData(AlertStatus.Open, true)]
    [InlineData(AlertStatus.Acknowledged, true)]
    [InlineData(AlertStatus.Resolved, false)]
    [InlineData(AlertStatus.Pending, false)]
    public void DuplicatePrevention_BlocksOnlyOpenOrAcknowledgedAlertsForSameMeterAndRule(AlertStatus status, bool blocks)
    {
        var existing = new Alert { MeterId = _meter.Id, RuleType = AlertRuleType.HighConsumption, Status = status };
        var otherMeter = new Alert { MeterId = Guid.NewGuid(), RuleType = AlertRuleType.HighConsumption, Status = AlertStatus.Open };
        var otherRule = new Alert { MeterId = _meter.Id, RuleType = AlertRuleType.LowConsumption, Status = AlertStatus.Open };

        AssertRule(Evaluate([Reading(21)], existing, otherMeter, otherRule),
            AlertRuleType.HighConsumption, AlertSeverity.Critical, !blocks, 21, 20);
    }

    [Fact]
    public void MostRecentReading_DrivesConsumptionAndPreventsAnInactiveAlert()
    {
        _meter.LastReadingAtUtc = Now.AddDays(-3);
        var alerts = Evaluate([Reading(21, Now.AddMinutes(-1)), Reading(10), Reading(1, Now.AddSeconds(1))]);
        Assert.Empty(alerts);
    }

    [Fact]
    public void ReadingOutsideFrequencyWindow_StillCountsAsActivity()
    {
        _meter.LastReadingAtUtc = null;
        var alerts = Evaluate([Reading(21, Now.AddHours(-1))]);
        Assert.Equal(AlertRuleType.AbnormalReadingFrequency, Assert.Single(alerts).Rule);
    }

    private IReadOnlyList<AlertCandidate> Evaluate(IEnumerable<MeterReading> readings, params Alert[] existing) =>
        AlertRules.Evaluate(_meter, readings, new ZoneSettings
        {
            ZoneId = _meter.ZoneId,
            HighConsumptionThreshold = 20,
            LowConsumptionThreshold = 2,
            AbnormalFrequencyMinutes = 15,
            AbnormalFrequencyMinReadings = 1,
            AbnormalFrequencyMaxReadings = 3,
            InactiveMeterHours = 24
        }, existing, Now);

    private MeterReading Reading(int consumption, DateTimeOffset? timestamp = null) => new()
    {
        MeterId = _meter.Id,
        Consumption = consumption,
        ReadingTimestampUtc = timestamp ?? Now
    };

    private void AssertRule(
        IReadOnlyList<AlertCandidate> alerts, AlertRuleType rule, AlertSeverity severity,
        bool breach, decimal value, decimal threshold)
    {
        if (!breach)
        {
            Assert.DoesNotContain(alerts, alert => alert.Rule == rule);
            return;
        }

        var candidate = Assert.Single(alerts, alert => alert.Rule == rule);
        Assert.Equal(severity, candidate.Severity);
        Assert.Equal(value, candidate.Value);
        Assert.Equal(threshold, candidate.Threshold);
        Assert.Equal(_meter.Id, candidate.MeterId);
        Assert.Equal(_meter.ZoneId, candidate.ZoneId);
        Assert.Equal(_meter.OwnerId, candidate.CustomerId);
        Assert.Equal(Now, candidate.CreatedAt);
    }
}
