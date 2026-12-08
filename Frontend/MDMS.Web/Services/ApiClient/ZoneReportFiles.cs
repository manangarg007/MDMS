using System.Globalization;
using System.Text;
using MDMS.Web.Models.Api;
using MDMS.Documents;
using QuestPDF.Fluent;

namespace MDMS.Web.Services.ApiClient;

internal sealed record ZoneReportRow(DateOnly Date, string MeterNumber, decimal ConsumptionKwh);

internal static class ZoneReportFiles
{
    internal static ApiFileDownload Create(string format, DateOnly fromDate, DateOnly toDate,
        IReadOnlyList<MeterApiDto> meters, IReadOnlyList<ZoneReportRow> rows, DateTimeOffset generatedUtc)
    {
        var period = $"{Date(fromDate)} to {Date(toDate)}";
        var zone = meters[0].ZoneName;
        var timestamp = generatedUtc.ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture);
        var stream = new MemoryStream();
        if (format == "csv")
        {
            using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), leaveOpen: true)
            {
                NewLine = "\r\n"
            };
            writer.WriteLine("Date UTC,Zone,Meter,Consumption (kWh)");
            foreach (var row in rows)
                writer.WriteLine(string.Join(',', new[] { Date(row.Date), zone, row.MeterNumber, Number(row.ConsumptionKwh) }.Select(CsvCell)));
        }
        else
        {
            var pdf = PdfReport.Create("Zone consumption report", zone, column =>
            {
                PdfReport.Facts(column.Item(),
                    ("Period (UTC)", period),
                    ("Generated", timestamp),
                    ("Zone", $"{zone} ({meters[0].ZoneId:D})"),
                    ("Meters", string.Join(", ", meters.Select(meter => meter.MeterNumber))));
                if (rows.Count == 0)
                    column.Item().Text("No readings in the selected period.");
                else
                    PdfReport.Table(column.Item(), ["Date (UTC)", "Meter", "Consumption (kWh)"],
                        [1f, 1.4f, 1.2f], rows.Select(row =>
                            new[] { Date(row.Date), row.MeterNumber, Number(row.ConsumptionKwh) }), firstNumericColumn: 2);
            });
            stream.Write(pdf);
        }

        stream.Position = 0;
        return new ApiFileDownload(stream, format == "csv" ? "text/csv; charset=utf-8" : "application/pdf",
            $"zone-consumption-{Date(fromDate)}-{Date(toDate)}.{format}");
    }

    private static string Date(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static string Number(decimal value) => value.ToString(CultureInfo.InvariantCulture);

    private static string CsvCell(string value)
    {
        var trimmed = value.AsSpan().TrimStart();
        if (!trimmed.IsEmpty && trimmed[0] is '=' or '+' or '-' or '@')
            value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

}
