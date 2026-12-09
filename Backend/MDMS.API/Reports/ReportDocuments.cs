using System.Globalization;
using System.Text;
using MDMS.Application.DTOs;
using MDMS.Documents;
using QuestPDF.Fluent;

namespace MDMS.API.Reports;

public static class ReportDocuments
{
    public static byte[] AuditCsv(IReadOnlyList<AuditLogDto> logs)
    {
        var csv = new StringBuilder("Code,Timestamp UTC,User,Action,Resource,Resource ID,Status,Details\r\n");
        foreach (var log in logs)
        {
            csv.AppendJoin(',', new[]
            {
                log.Code, Utc(log.TimestampUtc), log.UserName, log.Action, log.Resource,
                log.ResourceId, log.Status.ToString(), log.Details
            }.Select(CsvCell)).Append("\r\n");
        }

        return Encoding.UTF8.GetBytes(csv.ToString());
    }

    public static byte[] AuditPdf(IReadOnlyList<AuditLogDto> logs, AuditLogQueryParams filter, DateTimeOffset generatedUtc)
    {
        var from = filter.FromUtc ?? (logs.Count == 0 ? null : logs.Min(log => log.TimestampUtc));
        var to = filter.ToUtc ?? (logs.Count == 0 ? null : logs.Max(log => log.TimestampUtc));
        var resource = string.IsNullOrWhiteSpace(filter.Resource) ? "All resources" : filter.Resource.Trim();
        return PdfReport.Create("Audit log report", "Enterprise report", column =>
        {
            PdfReport.Facts(column.Item(),
                ("Period", $"{Utc(from)} to {Utc(to)}"),
                ("Generated", Utc(generatedUtc)),
                ("Scope", $"Enterprise | Resource: {resource}"),
                ("User", filter.UserId?.ToString("D") ?? "Any"),
                ("Status", filter.Status?.ToString() ?? "Any"),
                ("Search", filter.Search?.Trim() ?? "Any"));
            if (logs.Count == 0)
                column.Item().Text("No matching entries.");
            else
                PdfReport.Table(column.Item(), ["Entry / UTC", "User / Action", "Resource", "Status / Details"],
                    [1.25f, 1.1f, 1.1f, 2f], logs.Select(log => new[]
                    {
                        $"{log.Code}\n{Utc(log.TimestampUtc)}", $"{log.UserName}\n{log.Action}",
                        $"{log.Resource}\n{log.ResourceId ?? "-"}", $"{log.Status}\n{log.Details}"
                    }), firstNumericColumn: 4);
        });
    }

    public static byte[] BillPdf(BillDetailsDto bill, MeterDetailsDto meter, DateTimeOffset generatedUtc)
    {
        var currency = bill.TariffBreakdown?.Currency ?? "INR";
        return PdfReport.Create("Electricity bill", bill.Code, column =>
        {
            PdfReport.Facts(column.Item(),
                ("Customer", bill.UserName),
                ("Billing period", bill.BillingMonth),
                ("Zone", $"{meter.ZoneName} ({meter.ZoneId:D})"),
                ("Meter", $"{bill.MeterNumber} ({bill.MeterId:D})"),
                ("Issued", Date(bill.GeneratedDate)),
                ("Due date", Date(bill.DueDate)),
                ("Status", bill.Status.ToString()),
                ("PDF generated", Utc(generatedUtc)));
            PdfReport.Heading(column.Item(), $"Bill total  {currency} {Money(bill.Amount)}");
            column.Item().Text($"Meter usage: {Number(bill.Units)} kWh");
            if (bill.TariffBreakdown is { IsReference: true } reference)
            {
                PdfReport.Heading(column.Item(), "Current slab rates");
                column.Item().Text("The original slab breakdown is unavailable. These rates are shown for reference.");
                PdfReport.Table(column.Item(), ["Band (kWh)", $"Rate ({currency}/kWh)"], [1.4f, 1f],
                    reference.Slabs.Select(slab => new[] { SlabBand(slab), Money(slab.RatePerKwh) }), firstNumericColumn: 1);
            }
            else if (bill.TariffBreakdown is { } tariff)
            {
                PdfReport.Heading(column.Item(), "Progressive slab tariff");
                PdfReport.Table(column.Item(), ["Band (kWh)", "Billed units", $"Rate ({currency}/kWh)", $"Charge ({currency})"],
                    [1.4f, 1f, 1.25f, 1f], tariff.Slabs.Select(slab => new[]
                    {
                        SlabBand(slab),
                        Number(slab.Units), Money(slab.RatePerKwh), Money(slab.Amount)
                    }), firstNumericColumn: 1);
                PdfReport.Facts(column.Item(),
                    ("Energy subtotal", $"{currency} {Money(tariff.EnergyCharge)}"),
                    ("Fixed charge", $"{currency} {Money(tariff.FixedCharge)}"),
                    ("Tax", $"{currency} {Money(tariff.TaxAmount)} ({tariff.TaxRate:P0})"));
            }

            PdfReport.Heading(column.Item(), "Stored daily breakdown");
            if (bill.DailyBreakdowns.Count == 0)
                column.Item().Text("No daily breakdown was stored.");
            else
                PdfReport.Table(column.Item(), ["Date", "Reading", "Usage (kWh)", $"Cost ({currency})"],
                    [1.2f, 1f, 1f, 1f], bill.DailyBreakdowns.Select(day =>
                        new[] { Date(day.Date), Number(day.Reading), Number(day.Consumption), Money(day.Cost) }),
                    firstNumericColumn: 1);
        });
    }

    public static byte[] PaymentReceiptPdf(PaymentTransactionDto payment, DateTimeOffset generatedUtc) =>
        PdfReport.Create("Payment receipt", payment.BillCode, column =>
        {
            PdfReport.Heading(column.Item(), $"Total paid  INR {Money(payment.Amount)}");
            PdfReport.Facts(column.Item(),
                ("Bill", $"{payment.BillCode} ({payment.BillId:D})"),
                ("Reference", payment.ReferenceNumber),
                ("Transaction", payment.Id.ToString("D")),
                ("Customer", payment.UserId.ToString("D")),
                ("Payment time", Utc(payment.ProcessedAtUtc)),
                ("Generated", Utc(generatedUtc)),
                ("Method", payment.MethodLabel),
                ("Status", payment.Status.ToString()),
                ("Bill amount", $"INR {Money(payment.BillAmount)}"),
                ("Late fee", $"INR {Money(payment.LateFee)}"));
        });

    public static byte[] AlertPdf(AlertDto alert, DateTimeOffset generatedUtc) =>
        PdfReport.Create("Meter alert", alert.Code, column =>
        {
            PdfReport.Heading(column.Item(), alert.Title);
            PdfReport.Facts(column.Item(),
                ("Zone", alert.ZoneName),
                ("Meter", alert.MeterNumber ?? "Unassigned"),
                ("Severity", alert.Severity.ToString()),
                ("Status", alert.Status.ToString()),
                ("Created", Utc(alert.CreatedAtUtc)),
                ("Acknowledged", Utc(alert.AcknowledgedAtUtc)),
                ("Resolved", Utc(alert.ResolvedAtUtc)),
                ("Generated", Utc(generatedUtc)),
                ("Consumption", alert.ConsumptionValue is decimal units ? $"{Number(units)} kWh" : "Unspecified"),
                ("Threshold", alert.ThresholdValue is decimal threshold ? $"{Number(threshold)} kWh" : "Unspecified"));
            column.Item().Text(alert.Message);
        });

    private static string SlabBand(BillTariffSlabDto slab) =>
        slab.ToUnits is decimal limit ? $"{slab.FromUnits:G}–{limit:G}" : $"Above {slab.FromUnits:G}";

    private static string CsvCell(string? value)
    {
        value ??= string.Empty;
        var trimmed = value.AsSpan().TrimStart();
        if (!trimmed.IsEmpty && trimmed[0] is '=' or '+' or '-' or '@')
            value = "'" + value;

        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    private static string Utc(DateTimeOffset? value) =>
        value?.ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture) ?? "Unspecified";

    private static string Date(DateOnly value) => value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static string Number(decimal value) => value.ToString(CultureInfo.InvariantCulture);
    private static string Money(decimal value) => value.ToString("F2", CultureInfo.InvariantCulture);
}
