using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Pipe_Hub.BLL.Reports;

/// <summary>
/// Xuất báo cáo doanh thu ra file PDF bằng QuestPDF (Chương 8).
/// </summary>
public class PdfReportBuilder : IReportBuilder
{
    static PdfReportBuilder()
    {
        // Bắt buộc khai báo license trước khi generate PDF (QuestPDF ≥ 2024.3).
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public Task BuildAsync(IReadOnlyList<OrderDto> data, string outputPath, string title = "Báo cáo doanh thu", IProgress<int>? progress = null) =>
        BuildAsync(new RevenueReport(title, "", false, data.Select(RevenueRow.FromOrder).ToArray()), outputPath, progress);

    public Task BuildAsync(RevenueReport report, string outputPath, IProgress<int>? progress = null) =>
        Task.Run(() =>
        {
            Document.Create(container => container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(1.5f, Unit.Centimetre);
                page.DefaultTextStyle(x => x.FontSize(9));
                page.Header().Column(header =>
                {
                    header.Item().Text(report.Title).FontSize(17).Bold().FontColor(Colors.Blue.Darken2);
                    if (report.Period.Length > 0) header.Item().Text(report.Period);
                    header.Item().Text($"Ngày xuất: {DateTime.Now:dd/MM/yyyy HH:mm}").FontColor(Colors.Grey.Darken2);
                });
                page.Content().PaddingTop(12).Column(content =>
                {
                    content.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            foreach (var field in report.Columns) columns.RelativeColumn(field.Weight);
                        });
                        table.Header(header =>
                        {
                            foreach (var field in report.Columns)
                            {
                                var cell = header.Cell().Element(HeaderCell);
                                if (field.Numeric) cell = cell.AlignRight();
                                cell.Text(field.Caption);
                            }
                        });
                        int count = 0, percent = 0;
                        foreach (var row in report.Rows)
                        {
                            foreach (var field in report.Columns)
                            {
                                var cell = table.Cell().Element(BodyCell);
                                if (field.Numeric) cell = cell.AlignRight();
                                cell.Text(field.Format(row));
                            }
                            int next = (int)(90.0 * ++count / report.Rows.Count);
                            if (next > percent) progress?.Report(percent = next);
                        }
                    });
                    content.Item().PaddingTop(10).AlignRight()
                        .Text($"Tổng doanh thu: {report.Total.ToString("N0", RevenueReport.Culture)} đ").Bold().FontSize(11);
                });
                page.Footer().AlignCenter().Text(t =>
                {
                    t.Span("Trang ");
                    t.CurrentPageNumber();
                    t.Span(" / ");
                    t.TotalPages();
                });
            })).GeneratePdf(outputPath);
            progress?.Report(100);
        });

    private static IContainer HeaderCell(IContainer container) =>
        container
            .Background(Colors.Grey.Lighten3)
            .BorderBottom(1)
            .BorderColor(Colors.Grey.Lighten1)
            .PaddingVertical(5)
            .PaddingHorizontal(4)
            .DefaultTextStyle(x => x.Bold());

    private static IContainer BodyCell(IContainer container) =>
        container
            .BorderBottom(0.5f)
            .BorderColor(Colors.Grey.Lighten2)
            .PaddingVertical(4)
            .PaddingHorizontal(4);
}
