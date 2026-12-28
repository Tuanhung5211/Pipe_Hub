using ClosedXML.Excel;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Reports;

namespace Pipe_Hub.Tests.Services;

public sealed class RevenueExportTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("PipeHubReport-");
    public void Dispose() => _folder.Delete(recursive: true);

    private static RevenueReport PublisherReport()
    {
        var item = new PublisherRevenueItemDto
        {
            OrderCode = "ORD-001", BuyerUsername = "buyer", CreatedAt = new DateTime(2026, 5, 31, 20, 0, 0, DateTimeKind.Utc),
            GameTitle = "Trò chơi B", UnitPrice = 125000, Quantity = 2, Subtotal = 250000
        };
        return new RevenueReport("Doanh thu", "Kỳ kiểm tra", true,
            [RevenueRow.FromItem(item), RevenueRow.FromItem(item with
                { GameTitle = "Trò chơi A", UnitPrice = 90000, Quantity = 1, Subtotal = 90000 })]);
    }

    [Fact]
    public async Task PublisherExcel_PreservesGameLinesInGivenOrder_WithLocalTimeAndNumericTotals()
    {
        var report = PublisherReport();
        string path = Path.Combine(_folder.FullName, "games.xlsx");
        await new ExcelReportBuilder().BuildAsync(report, path);
        using var book = new XLWorkbook(path);
        var sheet = book.Worksheet(1);
        Assert.Equal(report.Period, sheet.Cell("A3").GetString());
        Assert.Equal("Tên game", sheet.Cell("C4").GetString());
        Assert.Equal("Trò chơi B", sheet.Cell("C5").GetString());
        Assert.Equal("Trò chơi A", sheet.Cell("C6").GetString());
        Assert.Equal(sheet.Cell("A5").GetString(), sheet.Cell("A6").GetString());
        Assert.Equal(new DateTime(2026, 5, 31, 20, 0, 0, DateTimeKind.Utc).ToLocalTime(), sheet.Cell("B5").GetDateTime());
        Assert.Equal(2d, sheet.Cell("E5").GetDouble());
        Assert.Equal(125000d, sheet.Cell("F5").GetDouble());
        Assert.Equal(250000d, sheet.Cell("G5").GetDouble());
        Assert.Equal(340000d, sheet.Cell("G7").GetDouble());
    }

    [Fact]
    public async Task AdminExcel_UsesPaidOrderAmountOnce_ForMultipleGames()
    {
        var order = new OrderDto
        {
            OrderCode = "ORD-002", Username = "buyer", Status = "Completed", TotalAmount = 150000,
            CreatedAt = DateTime.UtcNow, Items = [new() { Quantity = 2 }, new() { Quantity = 1 }]
        };
        string path = Path.Combine(_folder.FullName, "admin.xlsx");
        await new ExcelReportBuilder().BuildAsync([order], path);
        using var book = new XLWorkbook(path);
        var sheet = book.Worksheet(1);
        Assert.Equal(3d, sheet.Cell("D5").GetDouble());
        Assert.Equal(150000d, sheet.Cell("E5").GetDouble());
        Assert.Equal(150000d, sheet.Cell("E6").GetDouble());
        Assert.Equal("Hoàn tất", sheet.Cell("F5").GetString());
    }

    [Theory]
    [InlineData(false, "G5", "E5", "E6")]
    [InlineData(true, "C5", "G5", "G6")]
    public async Task ItemSales_ExportTitleTypeAndNumericTotal(bool publisher, string title, string amount, string sum)
    {
        var sale = RevenueRow.FromInGameItemSale(new InGameItemSaleDto
        {
            Id = 7, GameTitle = "Demo", ItemName = "Áo choàng", Quantity = 2, UnitPrice = 12500, SoldAt = DateTime.Today
        });
        var report = new RevenueReport("Doanh thu", "Tháng này", publisher, [sale]);
        var file = Path.Combine(_folder.FullName, "items.xlsx");
        await new ExcelReportBuilder().BuildAsync(report, file);
        using var book = new XLWorkbook(file);
        var sheet = book.Worksheet(1);
        Assert.Equal("Demo · Áo choàng", sheet.Cell(title).GetString());
        Assert.Equal("Vật phẩm", sheet.Cell("H5").GetString());
        Assert.Equal(25000, sheet.Cell(amount).GetDouble());
        Assert.Equal(25000, sheet.Cell(sum).GetDouble());
        await new PdfReportBuilder().BuildAsync(report, Path.Combine(_folder.FullName, "items.pdf"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    public async Task PublisherPdf_WritesCompleteDocument_WithEmptyOrLongReport(int count)
    {
        var report = PublisherReport();
        var rows = Enumerable.Repeat(report.Rows[0] with { GameTitle = new string('A', 180) }, count).ToArray();
        string path = Path.Combine(_folder.FullName, "games.pdf");
        await new PdfReportBuilder().BuildAsync(report with { Rows = rows }, path);
        var bytes = await File.ReadAllBytesAsync(path);
        Assert.True(bytes.AsSpan().StartsWith("%PDF-"u8));
        Assert.True(bytes.AsSpan(Math.Max(0, bytes.Length - 32)).IndexOf("%%EOF"u8) >= 0);
    }
}
