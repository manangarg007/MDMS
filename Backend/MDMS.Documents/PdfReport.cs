using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace MDMS.Documents;

public static class PdfReport
{
    // PDF palette mirrors the Razor Emerald + Charcoal theme.
    private const string Ink = "#111413";
    private const string Muted = "#3F4542";
    private const string Accent = "#047857";
    private const string Line = "#8A8A85";
    private const string Tint = "#ECFDF5";
    private const string Surface = "#FFFFFF";
    private const string Stripe = "#F5F7F6";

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
                    cell.Text(headings[index]).SemiBold().FontColor(Surface);
                }
            });
            var rowNumber = 0;
            foreach (var row in rows)
            {
                for (var index = 0; index < row.Length; index++)
                {
                    var cell = table.Cell().Background(rowNumber % 2 == 0 ? Surface : Stripe)
                        .BorderBottom(1).BorderColor(Line).Padding(7);
                    if (index >= firstNumericColumn) cell = cell.AlignRight();
                    cell.Text(row[index]);
                }
                rowNumber++;
            }
        });
    }
}
