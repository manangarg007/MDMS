namespace MDMS.Application.UseCases.Alerts;

public static class AlertRuleEvaluator
{
    public static bool ShouldCreateAlert(decimal consumption, decimal threshold) =>
        consumption > threshold;
}
