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
    string Status);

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
    IReadOnlyList<BillDayApiDto> DailyBreakdowns);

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
