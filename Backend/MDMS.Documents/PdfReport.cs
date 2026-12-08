using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace MDMS.Documents;

public static class PdfReport
{
    private const string Ink = "#142C41";
    private const string Muted = "#465A6D";
    private const string Accent = "#00675E";
    private const string Line = "#D6E1E8";
    private const string Tint = "#EDF6F4";

    static PdfReport() => ConfigureLicense(null);

    public static void ConfigureLicense(string? value)
    {
        if (!Enum.TryParse<LicenseType>(value ?? nameof(LicenseType.Community), true, out var license) ||
            !Enum.IsDefined(license))
        {
            throw new InvalidOperationException("QuestPDF:License must be a valid QuestPDF license type.");
        }

        QuestPDF.Settings.License = license;
    }

    public static byte[] Create(string title, string documentType, Action<ColumnDescriptor> content) =>
        Document.Create(document => document.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(36);
            page.DefaultTextStyle(style => style.FontSize(10).FontColor(Ink));
            page.Header().PaddingBottom(18).Column(header =>
            {
                header.Spacing(6);
                header.Item().Row(row =>
                {
                    row.RelativeItem().Text("MDMS").Bold().FontColor(Accent).FontSize(13);
                    row.RelativeItem().AlignRight().Text(documentType).FontColor(Muted);
                });
                header.Item().Text(title).Bold().FontSize(24);
                header.Item().LineHorizontal(2).LineColor(Accent);
            });
            page.Content().Column(column =>
            {
                column.Spacing(12);
                content(column);
            });
            page.Footer().PaddingTop(14).BorderTop(1).BorderColor(Line).PaddingTop(7).Row(row =>
            {
                row.RelativeItem().Text("Meter Data Management System").FontColor(Muted).FontSize(9);
                row.RelativeItem().AlignRight().Text(text =>
                {
                    text.DefaultTextStyle(style => style.FontSize(9).FontColor(Muted));
                    text.Span("Page ");
                    text.CurrentPageNumber();
                    text.Span(" of ");
                    text.TotalPages();
                });
            });
        })).WithMetadata(new DocumentMetadata { Title = title, Author = "MDMS" }).GeneratePdf();

    public static void Facts(IContainer container, params (string Label, string Value)[] facts) =>
        container.Background(Tint).Padding(10).Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(1);
                columns.RelativeColumn(3);
            });
            foreach (var (label, value) in facts)
            {
                table.Cell().Padding(3).Text(label).SemiBold().FontColor(Accent);
                table.Cell().Padding(3).Text(value);
            }
        });

    public static void Heading(IContainer container, string title) =>
        container.Text(title).SemiBold().FontSize(13).FontColor(Accent);

    public static void Table(
        IContainer container, string[] headings, float[] widths, IEnumerable<string[]> rows, int firstNumericColumn)
    {
        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                foreach (var width in widths)
                    columns.RelativeColumn(width);
            });
            table.Header(header =>
            {
                for (var index = 0; index < headings.Length; index++)
                {
                    var cell = header.Cell().Background(Ink).Padding(7);
                    if (index >= firstNumericColumn) cell = cell.AlignRight();
                    cell.Text(headings[index]).SemiBold().FontColor(Colors.White);
                }
            });
            var rowNumber = 0;
            foreach (var row in rows)
            {
                for (var index = 0; index < row.Length; index++)
                {
                    var cell = table.Cell().Background(rowNumber % 2 == 0 ? Colors.White : "#F4F7FA")
                        .BorderBottom(1).BorderColor(Line).Padding(7);
                    if (index >= firstNumericColumn) cell = cell.AlignRight();
                    cell.Text(row[index]);
                }
                rowNumber++;
            }
        });
    }
}
