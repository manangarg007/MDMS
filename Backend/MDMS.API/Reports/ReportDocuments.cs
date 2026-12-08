using System.Globalization;
using System.Text;
using MDMS.Application.DTOs;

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
        var scope = string.IsNullOrWhiteSpace(filter.Resource) ? "All resources" : filter.Resource.Trim();
        var header = new[]
        {
            $"Period: {Utc(from)} to {Utc(to)}",
            $"Generated: {Utc(generatedUtc)}",
            $"Scope: Enterprise | Resource: {scope}",
            $"User: {filter.UserId?.ToString("D") ?? "Any"} | Status: {filter.Status?.ToString() ?? "Any"}",
            $"Search: {filter.Search?.Trim() ?? "Any"}"
        };
        var rows = logs.SelectMany(log => new[]
        {
            $"{log.Code} | {Utc(log.TimestampUtc)} | {log.UserName} | {log.Status}",
            $"{log.Action} | {log.Resource}: {log.ResourceId ?? "-"}",
            log.Details ?? string.Empty,
            string.Empty
        });
        return Pdf("MDMS Audit Log Report", header, logs.Count == 0 ? ["No matching entries."] : rows);
    }

    public static byte[] BillPdf(BillDetailsDto bill, MeterDetailsDto meter, DateTimeOffset generatedUtc)
    {
        var header = new[]
        {
            $"Period: {bill.BillingMonth}",
            $"Generated: {Utc(generatedUtc)}",
            $"Zone: {meter.ZoneName} ({meter.ZoneId:D})",
            $"Meter: {bill.MeterNumber} ({bill.MeterId:D})"
        };
        var rows = new List<string>
        {
            $"Bill: {bill.Code} | Customer: {bill.UserName}",
            $"Issued: {Date(bill.GeneratedDate)} | Due: {Date(bill.DueDate)} | Status: {bill.Status}",
            $"Usage: {Number(bill.Units)} kWh | Amount: {bill.TariffBreakdown?.Currency ?? "INR"} {Money(bill.Amount)}"
        };
        if (bill.TariffBreakdown is { } tariff)
        {
            rows.Add("Progressive slab tariff");
            foreach (var slab in tariff.Slabs)
            {
                var band = slab.ToUnits is decimal limit ? $"{slab.FromUnits:G}-{limit:G}" : $"Above {slab.FromUnits:G}";
                rows.Add($"{band} kWh: {slab.Units:G} kWh x {tariff.Currency} {Money(slab.RatePerKwh)} = {Money(slab.Amount)}");
            }
            rows.Add($"Energy: {Money(tariff.EnergyCharge)} | Fixed: {Money(tariff.FixedCharge)} | Tax ({tariff.TaxRate:P0}): {Money(tariff.TaxAmount)}");
        }
        else if (bill.TariffRatePerKwh > 0m)
        {
            rows.Add($"Fixed tariff: INR {Money(bill.TariffRatePerKwh)} / kWh");
        }

        rows.AddRange([string.Empty, "Stored daily breakdown", "Date         Reading          Consumption (kWh)     Cost"]);
        rows.AddRange(bill.DailyBreakdowns.Select(day =>
            $"{Date(day.Date),-13}{Number(day.Reading),-17}{Number(day.Consumption),-22}{Money(day.Cost)}"));
        if (bill.DailyBreakdowns.Count == 0) rows.Add("No daily breakdown was stored.");

        return Pdf("MDMS Electricity Bill", header, rows);
    }

    public static byte[] PaymentReceiptPdf(PaymentTransactionDto payment, DateTimeOffset generatedUtc)
    {
        var header = new[]
        {
            $"Transaction: {payment.Id:D}",
            $"Reference: {payment.ReferenceNumber}",
            $"Payment time: {Utc(payment.ProcessedAtUtc)}",
            $"Receipt generated: {Utc(generatedUtc)}",
            $"Customer: {payment.UserId:D}"
        };
        var rows = new[]
        {
            $"Bill: {payment.BillCode} ({payment.BillId:D})",
            $"Method: {payment.MethodLabel}",
            $"Status: {payment.Status}",
            $"Bill amount: INR {Number(payment.BillAmount)}",
            $"Late fee: INR {Number(payment.LateFee)}",
            $"Total paid: INR {Number(payment.Amount)}",
            "",
            "This receipt confirms a successful simulated payment."
        };

        return Pdf("MDMS Payment Receipt", header, rows);
    }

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

    // Text-only, paginated PDF using a standard font and byte offsets for the cross-reference table.
    private static byte[] Pdf(string title, IEnumerable<string> metadata, IEnumerable<string> rows)
    {
        const int linesPerPage = 51;
        var lines = metadata.Append(string.Empty).Concat(rows).SelectMany(Wrap);
        var pages = lines.Chunk(linesPerPage).ToArray();
        using var stream = new MemoryStream();
        var offsets = new List<long> { 0 };

        void Write(string value) => stream.Write(Encoding.Latin1.GetBytes(value));
        void WriteObject(string body)
        {
            offsets.Add(stream.Position);
            Write($"{offsets.Count - 1} 0 obj\n{body}\nendobj\n");
        }

        Write("%PDF-1.4\n");
        WriteObject("<< /Type /Catalog /Pages 2 0 R >>");
        var children = string.Join(" ", Enumerable.Range(0, pages.Length).Select(i => $"{4 + i * 2} 0 R"));
        WriteObject($"<< /Type /Pages /Kids [{children}] /Count {pages.Length} >>");
        WriteObject("<< /Type /Font /Subtype /Type1 /BaseFont /Courier /Encoding /WinAnsiEncoding >>");
        for (var page = 0; page < pages.Length; page++)
        {
            WriteObject($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 3 0 R >> >> /Contents {5 + page * 2} 0 R >>");

            var content = new StringBuilder("BT\n/F1 16 Tf\n48 744 Td\n")
                .Append('(').Append(EscapePdf(title)).Append(") Tj\n")
                .Append("/F1 10 Tf\n0 -20 Td\n13 TL\n");
            foreach (var line in pages[page])
                content.Append('(').Append(EscapePdf(line)).Append(") Tj\nT*\n");
            content.Append("ET\n");
            var data = content.ToString();
            WriteObject($"<< /Length {Encoding.Latin1.GetByteCount(data)} >>\nstream\n{data}endstream");
        }

        var xref = stream.Position;
        Write($"xref\n0 {offsets.Count}\n0000000000 65535 f \n");
        foreach (var offset in offsets.Skip(1))
            Write($"{offset.ToString("D10", CultureInfo.InvariantCulture)} 00000 n \n");
        Write($"trailer\n<< /Size {offsets.Count} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return stream.ToArray();
    }

    private static IEnumerable<string> Wrap(string value)
    {
        const int width = 83;
        var line = value.Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
        if (line.Length == 0)
            yield return string.Empty;

        for (var start = 0; start < line.Length; start += width)
            yield return line.Substring(start, Math.Min(width, line.Length - start));
    }

    private static string EscapePdf(string text)
    {
        var escaped = new StringBuilder(text.Length);
        foreach (var character in text)
        {
            if (character is '\\' or '(' or ')') escaped.Append('\\');
            escaped.Append(character is >= ' ' and <= '~' or >= '\u00a0' and <= '\u00ff' ? character : '?');
        }

        return escaped.ToString();
    }
}
