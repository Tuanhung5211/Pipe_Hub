using ClosedXML.Excel;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;

namespace Pipe_Hub.BLL.Reports;

/// <summary>
/// Xuất báo cáo doanh thu ra file Excel (.xlsx) bằng ClosedXML (Chương 8).
/// </summary>
public class ExcelReportBuilder : IReportBuilder
{
    public Task BuildAsync(IReadOnlyList<OrderDto> data, string outputPath, string title = "Báo cáo doanh thu", IProgress<int>? progress = null) =>
        BuildAsync(new RevenueReport(title, "", false, data.Select(RevenueRow.FromOrder).ToArray()), outputPath, progress);

    public Task BuildAsync(RevenueReport report, string outputPath, IProgress<int>? progress = null) =>
        Task.Run(() =>
        {
            using var workbook = new XLWorkbook();
            var sheet = workbook.Worksheets.Add("Doanh Thu");
            var columns = report.Columns;
            var title = sheet.Range(1, 1, 1, columns.Count).Merge();
            title.FirstCell().Value = report.Title;
            title.Style.Font.Bold = true;
            title.Style.Font.FontSize = 16;
            title.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            sheet.Row(1).Height = 26;
            sheet.Range(2, 1, 2, columns.Count).Merge().FirstCell().Value = $"Ngày xuất: {DateTime.Now:dd/MM/yyyy HH:mm}";
            sheet.Range(3, 1, 3, columns.Count).Merge().FirstCell().Value = report.Period;

            const int header = 4;
            for (int i = 0; i < columns.Count; i++)
            {
                sheet.Cell(header, i + 1).Value = columns[i].Caption;
                sheet.Column(i + 1).Width = Math.Max(11, columns[i].Weight * 1.4);
            }
            var headings = sheet.Range(header, 1, header, columns.Count);
            headings.Style.Font.Bold = true;
            headings.Style.Fill.BackgroundColor = XLColor.LightGray;
            sheet.SheetView.FreezeRows(header);

            int row = header;
            int percent = 0;
            foreach (var item in report.Rows)
            {
                row++;
                for (int i = 0; i < columns.Count; i++)
                {
                    var cell = sheet.Cell(row, i + 1);
                    switch (columns[i].Value(item))
                    {
                        case DateTime date:
                            cell.Value = date;
                            cell.Style.DateFormat.Format = "dd/MM/yyyy HH:mm";
                            break;
                        case decimal amount:
                            cell.Value = amount;
                            cell.Style.NumberFormat.Format = "#,##0";
                            break;
                        case int quantity: cell.Value = quantity; break;
                        case string text:
                            cell.Value = text;
                            cell.Style.Alignment.WrapText = true;
                            break;
                    }
                }
                int next = (int)(90.0 * (row - header) / report.Rows.Count);
                if (next > percent) progress?.Report(percent = next);
            }
            if (row > header) sheet.Range(header, 1, row, columns.Count).SetAutoFilter();
            var total = sheet.Range(row + 1, 1, row + 1, columns.Count);
            total.Style.Font.Bold = true;
            total.FirstCell().Value = "Tổng doanh thu";
            var amountCell = sheet.Cell(row + 1, columns.ToList().FindIndex(c => c.Property == nameof(RevenueRow.Amount)) + 1);
            amountCell.Value = report.Total;
            amountCell.Style.NumberFormat.Format = "#,##0";
            workbook.SaveAs(outputPath);
            progress?.Report(100);
        });
}
