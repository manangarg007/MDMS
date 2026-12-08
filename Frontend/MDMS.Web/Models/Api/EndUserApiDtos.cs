namespace MDMS.Web.Models.Api;

public sealed record UpdateOwnProfileApiRequest(string Name, string Email, string? Phone);
public sealed record UpdateOwnNotificationPreferencesApiRequest(bool EmailEnabled, bool SmsEnabled);
public sealed record ChangeOwnPasswordApiRequest(string CurrentPassword, string NewPassword);

public sealed record BillApiDto(
    Guid Id,
    string Code,
    Guid UserId,
    string UserName,
    Guid MeterId,
    string MeterNumber,
    string BillingMonth,
    decimal Units,
    decimal Amount,
    DateOnly GeneratedDate,
    DateOnly DueDate,
    DateOnly? PaidDate,
    string Status,
    decimal OpeningReading = 0m,
    decimal ClosingReading = 0m,
    decimal TariffRatePerKwh = 0m);

public sealed record BillDayApiDto(
    Guid Id,
    Guid BillId,
    DateOnly Date,
    decimal Reading,
    decimal Consumption,
    decimal Cost);

public sealed record BillDetailsApiDto(
    Guid Id,
    string Code,
    Guid UserId,
    string UserName,
    Guid MeterId,
    string MeterNumber,
    string BillingMonth,
    decimal Units,
    decimal Amount,
    DateOnly GeneratedDate,
    DateOnly DueDate,
    DateOnly? PaidDate,
    string Status,
    IReadOnlyList<BillDayApiDto> DailyBreakdowns,
    decimal OpeningReading = 0m,
    decimal ClosingReading = 0m,
    decimal TariffRatePerKwh = 0m,
    BillTariffBreakdownApiDto? TariffBreakdown = null,
    decimal LateFeeIfPaidToday = 0m);

public sealed record BillTariffSlabApiDto(decimal FromUnits, decimal? ToUnits, decimal Units, decimal RatePerKwh, decimal Amount);

public sealed record BillTariffBreakdownApiDto(
    string Currency,
    IReadOnlyList<BillTariffSlabApiDto> Slabs,
    decimal EnergyCharge,
    decimal FixedCharge,
    decimal TaxRate,
    decimal TaxAmount);

public sealed record GenerateBillApiRequest(
    Guid MeterId,
    string BillingMonth);

public sealed record TariffApiDto(
    Guid Id,
    string Code,
    string Name,
    decimal RatePerKwh,
    string Currency,
    bool IsActive,
    DateTimeOffset EffectiveFromUtc);

public sealed record NotificationApiDto(
    Guid Id,
    string Code,
    Guid UserId,
    string Type,
    string Title,
    string Message,
    bool IsRead,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? ReadAtUtc);

public sealed record UserNotificationPreferenceApiDto(
    Guid UserId,
    bool EmailEnabled,
    bool SmsEnabled);

public sealed record UserProfileApiDto(
    Guid Id,
    string Code,
    string Name,
    string Email,
    string? Phone,
    string Role,
    string? ZoneName,
    UserNotificationPreferenceApiDto NotificationPreferences);
