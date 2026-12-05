using System.Globalization;
using System.Text;
using MDMS.Web.Models.Api;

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
            var lines = new List<string>
            {
                $"Period (UTC): {period}",
                $"Generated: {timestamp}",
                $"Zone: {zone} ({meters[0].ZoneId:D})",
                $"Meters: {string.Join(", ", meters.Select(meter => meter.MeterNumber))}",
                string.Empty,
                "Date UTC     Meter                               Consumption (kWh)"
            };
            lines.AddRange(rows.Select(row => $"{Date(row.Date),-13}{row.MeterNumber,-36}{Number(row.ConsumptionKwh)}"));
            if (rows.Count == 0) lines.Add("No readings in the selected period.");
            WritePdf(stream, lines.SelectMany(Wrap));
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

    private static IEnumerable<string> Wrap(string line)
    {
        const int width = 83;
        if (line.Length == 0) yield return string.Empty;
        for (var index = 0; index < line.Length; index += width)
            yield return line.Substring(index, Math.Min(width, line.Length - index));
    }

    private static void WritePdf(MemoryStream stream, IEnumerable<string> lines)
    {
        // Use a standard PDF font and byte offsets so pagination works without a server-installed font.
        var pages = lines.Chunk(51).ToArray();
        var offsets = new List<long> { 0 };
        void Write(string value) => stream.Write(Encoding.Latin1.GetBytes(value));
        void WriteObject(string body)
        {
            offsets.Add(stream.Position);
            Write($"{offsets.Count - 1} 0 obj\n{body}\nendobj\n");
        }

        Write("%PDF-1.4\n");
        WriteObject("<< /Type /Catalog /Pages 2 0 R >>");
        var children = string.Join(' ', Enumerable.Range(0, pages.Length).Select(index => $"{4 + index * 2} 0 R"));
        WriteObject($"<< /Type /Pages /Kids [{children}] /Count {pages.Length} >>");
        WriteObject("<< /Type /Font /Subtype /Type1 /BaseFont /Courier /Encoding /WinAnsiEncoding >>");
        for (var index = 0; index < pages.Length; index++)
        {
            WriteObject($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 3 0 R >> >> /Contents {5 + index * 2} 0 R >>");
            var content = new StringBuilder("BT\n/F1 16 Tf\n48 744 Td\n(MDMS Zone Consumption Report) Tj\n/F1 10 Tf\n0 -20 Td\n13 TL\n");
            foreach (var line in pages[index])
            {
                content.Append('(');
                foreach (var character in line)
                {
                    if (character is '\\' or '(' or ')') content.Append('\\');
                    content.Append(character is >= ' ' and <= '~' or >= '\u00a0' and <= '\u00ff' ? character : '?');
                }
                content.Append(") Tj\nT*\n");
            }
            content.Append("ET\n");
            var data = content.ToString();
            WriteObject($"<< /Length {Encoding.Latin1.GetByteCount(data)} >>\nstream\n{data}endstream");
        }

        var xref = stream.Position;
        Write($"xref\n0 {offsets.Count}\n0000000000 65535 f \n");
        foreach (var offset in offsets.Skip(1))
            Write($"{offset.ToString("D10", CultureInfo.InvariantCulture)} 00000 n \n");
        Write($"trailer\n<< /Size {offsets.Count} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
    }
}
