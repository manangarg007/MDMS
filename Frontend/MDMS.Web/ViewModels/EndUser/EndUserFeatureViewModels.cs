using System.ComponentModel.DataAnnotations;
using MDMS.Web.Models.Api;
using MDMS.Web.ViewModels.Shared;

namespace MDMS.Web.ViewModels.EndUser;

public sealed record BillsPageViewModel(
    DataTableViewModel? Table = null,
    ErrorStateViewModel? Error = null);

public sealed record BillDetailsPageViewModel(
    BillDetailsApiDto? Bill = null,
    DataTableViewModel? DailyTable = null,
    ErrorStateViewModel? Error = null,
    IReadOnlyList<PaymentTransactionApiDto>? Payments = null,
    string? PaymentMessage = null,
    string? PaymentError = null,
    decimal LateFeeIfPaidToday = 0m)
{
    public IReadOnlyList<PaymentTransactionApiDto> PaymentHistory => Payments ?? [];
    public decimal TotalDueIfPaidToday => (Bill?.Amount ?? 0m) + LateFeeIfPaidToday;
}

public sealed record BillPaymentPageViewModel(
    BillDetailsApiDto Bill,
    Guid IdempotencyKey,
    decimal LateFee = 0m,
    string? Error = null)
{
    public decimal TotalAmount => Bill.Amount + LateFee;

    public static decimal CalculateLateFee(BillDetailsApiDto bill, DateOnly todayUtc)
    {
        if (todayUtc <= bill.DueDate) return 0m;

        var overdueMonths = 1;
        while (todayUtc > bill.DueDate.AddMonths(overdueMonths)) overdueMonths++;

        var monthlyFee = decimal.Round(bill.Amount * 0.05m, 2, MidpointRounding.AwayFromZero);
        return monthlyFee * overdueMonths;
    }
}

public sealed record PaymentResultPageViewModel(PaymentTransactionApiDto Payment)
{
    public bool Succeeded => string.Equals(Payment.Status, "Succeeded", StringComparison.OrdinalIgnoreCase);
    public bool Failed => string.Equals(Payment.Status, "Failed", StringComparison.OrdinalIgnoreCase);
}

public sealed record MeterOptionViewModel(Guid Id, string MeterNumber);

public sealed record MeterDataPageViewModel(
    string StartDate,
    string EndDate,
    string Range,
    Guid? SelectedMeterId,
    IReadOnlyList<MeterOptionViewModel> Meters,
    ChartCardViewModel? Chart = null,
    DataTableViewModel? Table = null,
    string? EmptyMessage = null,
    string? ValidationMessage = null,
    ErrorStateViewModel? Error = null,
    string? ReadingAtUtc = null);

public sealed record AlertsPageViewModel(
    DataTableViewModel? Table = null,
    ErrorStateViewModel? Error = null);

public sealed class ProfileDetailsInput
{
    [Required]
    [StringLength(150)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [StringLength(200)]
    public string Email { get; set; } = string.Empty;

    [Phone]
    [StringLength(32)]
    public string? Phone { get; set; }
}

public sealed class ProfileSecurityInput
{
    [Required]
    [DataType(DataType.Password)]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required]
    [DataType(DataType.Password)]
    public string NewPassword { get; set; } = string.Empty;

    [Required]
    [Compare(nameof(NewPassword), ErrorMessage = "The new password and confirmation must match.")]
    [DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public sealed record ProfilePageViewModel(
    UserProfileApiDto? Profile = null,
    string SelectedTab = "profile",
    ProfileDetailsInput? Details = null,
    ProfileSecurityInput? Security = null,
    bool EmailEnabled = false,
    bool SmsEnabled = false,
    string? Message = null,
    ErrorStateViewModel? Error = null,
    string SelectedLanguage = "en");
