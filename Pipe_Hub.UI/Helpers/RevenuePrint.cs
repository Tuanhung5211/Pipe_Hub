using System.Drawing.Printing;
using Pipe_Hub.BLL.Common;
using Pipe_Hub.BLL.Reports;

namespace Pipe_Hub.UI.Helpers;

internal static class RevenuePrint
{
    internal static PrintDocument Create(RevenueReport report)
    {
        var document = new PrintDocument { DocumentName = report.Title };
        document.DefaultPageSettings.Landscape = true;
        document.DefaultPageSettings.Margins = new Margins(45, 45, 45, 45);
        int start = 0, page = 0;
        document.BeginPrint += (_, _) => (start, page) = (0, 0);
        document.PrintPage += (_, e) =>
        {
            if (e.Graphics == null) { e.Cancel = true; return; }
            start = DrawPage(e.Graphics, e.MarginBounds, report, start, ++page);
            e.HasMorePages = start < report.Rows.Count;
        };
        return document;
    }

    internal static int DrawPage(Graphics graphics, Rectangle bounds, RevenueReport report, int start, int page)
    {
        const int line = 28;
        if (bounds.Height < 4 * line + 45 || bounds.Width < 500)
            throw new AppException("Vùng in quá nhỏ. Hãy chọn khổ giấy A4 hoặc lớn hơn.");
        using var title = new Font("Arial", 15, FontStyle.Bold);
        using var header = new Font("Arial", 9, FontStyle.Bold);
        using var body = new Font("Arial", 9);
        using var format = new StringFormat { Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = StringFormatFlags.NoWrap, LineAlignment = StringAlignment.Center };
        int y = bounds.Top;
        graphics.DrawString(report.Title, title, Brushes.Black, bounds.Left, y);
        y += 34;
        graphics.DrawString($"{report.Period}    ·    Ngày in: {DateTime.Now:dd/MM/yyyy HH:mm}    ·    Trang {page}",
            body, Brushes.Black, bounds.Left, y);
        y += line;
        void DrawLine(RevenueRow? row, int height)
        {
            float x = bounds.Left;
            foreach (var field in report.Columns)
            {
                float width = bounds.Width * field.Weight / 100f;
                format.FormatFlags = field.Property == nameof(RevenueRow.GameTitle) ? 0 : StringFormatFlags.NoWrap;
                format.Alignment = field.Numeric ? StringAlignment.Far : StringAlignment.Near;
                graphics.DrawString(row == null ? field.Caption : field.Format(row),
                    row == null ? header : body, Brushes.Black, new RectangleF(x, y, width - 5, height), format);
                x += width;
            }
            y += height;
        }
        DrawLine(null, line);
        graphics.DrawLine(Pens.Black, bounds.Left, y, bounds.Right, y);
        int index = start;
        var game = report.Columns.FirstOrDefault(c => c.Property == nameof(RevenueRow.GameTitle));
        int available = bounds.Bottom - y - line;
        while (index < report.Rows.Count)
        {
            var row = report.Rows[index];
            int height = line;
            if (game != null)
            {
                int width = bounds.Width * game.Weight / 100 - 5;
                var size = graphics.MeasureString(row.GameTitle, body, width);
                height = Math.Clamp((int)Math.Ceiling(size.Height) + 6, line, available);
            }
            if (y + height + line > bounds.Bottom) break;
            DrawLine(row, height);
            index++;
        }
        if (index == report.Rows.Count)
        {
            graphics.DrawLine(Pens.Black, bounds.Left, y, bounds.Right, y);
            format.Alignment = StringAlignment.Far;
            graphics.DrawString($"Tổng doanh thu: {report.Total.ToString("N0", RevenueReport.Culture)} đ",
                header, Brushes.Black, new RectangleF(bounds.Left, y, bounds.Width - 5, line), format);
        }
        return index;
    }
}
