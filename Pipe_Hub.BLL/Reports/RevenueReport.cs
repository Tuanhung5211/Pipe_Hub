using System.Globalization;
using Pipe_Hub.BLL.DTOs;

namespace Pipe_Hub.BLL.Reports;

// Chỉ mang dữ liệu cần hiển thị và xuất. Không giữ mã kích hoạt hoặc thông tin thanh toán.
public sealed record RevenueRow(string OrderCode, DateTime CreatedAt, string Username, int Quantity,
    decimal Amount, string Status, string GameTitle = "", decimal UnitPrice = 0, string Kind = "Game")
{
    public static RevenueRow FromOrder(OrderDto order) =>
        new(order.OrderCode, order.CreatedAt.ToLocalTime(), order.Username, order.Items.Sum(i => i.Quantity),
            order.TotalAmount, order.Status == "Completed" ? "Hoàn tất" : order.Status,
            string.Join(", ", order.Items.Select(i => i.GameTitle)));

    /// <summary>Dòng doanh thu bán vật phẩm trong game (được gộp chung với bán game trong báo cáo).</summary>
    public static RevenueRow FromInGameItemSale(InGameItemSaleDto sale) =>
        new($"ITEM-{sale.Id}", sale.SoldAt, sale.BuyerUsername, sale.Quantity,
            sale.Subtotal, "Hoàn tất", $"{sale.GameTitle} · {sale.ItemName}", sale.UnitPrice, "Vật phẩm");

    public static RevenueRow FromItem(PublisherRevenueItemDto item) =>
        new(item.OrderCode, item.CreatedAt.ToLocalTime(), item.BuyerUsername, item.Quantity,
            item.Subtotal, item.Status, item.GameTitle, item.UnitPrice);
}

public sealed record RevenueColumn(string Property, string Caption, int Weight, bool Numeric = false)
{
    public object Value(RevenueRow row) => Property switch
    {
        nameof(row.OrderCode) => row.OrderCode,
        nameof(row.CreatedAt) => row.CreatedAt,
        nameof(row.Username) => row.Username,
        nameof(row.Quantity) => row.Quantity,
        nameof(row.Amount) => row.Amount,
        nameof(row.Status) => row.Status,
        nameof(row.Kind) => row.Kind,
        nameof(row.GameTitle) => row.GameTitle,
        nameof(row.UnitPrice) => row.UnitPrice,
        _ => throw new InvalidOperationException(Property)
    };

    public string Format(RevenueRow row) => Value(row) switch
    {
        DateTime date => date.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture),
        decimal amount => amount.ToString("N0", RevenueReport.Culture),
        var value => value.ToString() ?? ""
    };
}

public sealed record RevenueReport(string Title, string Period, bool Publisher, IReadOnlyList<RevenueRow> Rows)
{
    public static CultureInfo Culture { get; } = CultureInfo.GetCultureInfo("vi-VN");
    public decimal Total => Rows.Sum(row => row.Amount);
    public IReadOnlyList<RevenueColumn> Columns => ColumnsFor(Publisher);
    public static IReadOnlyList<RevenueColumn> ColumnsFor(bool publisher) => publisher ? PublisherColumns : AdminColumns;

    private static readonly RevenueColumn[] AdminColumns =
    [
        new(nameof(RevenueRow.OrderCode), "Mã đơn", 17),
        new(nameof(RevenueRow.CreatedAt), "Ngày tạo", 15),
        new(nameof(RevenueRow.Username), "Khách hàng", 14),
        new(nameof(RevenueRow.Quantity), "Số lượng", 8, true),
        new(nameof(RevenueRow.Amount), "Tổng tiền (đ)", 12, true),
        new(nameof(RevenueRow.Status), "Trạng thái", 10),
        new(nameof(RevenueRow.GameTitle), "Game / Vật phẩm", 24),
        new(nameof(RevenueRow.Kind), "Loại", 9)
    ];

    private static readonly RevenueColumn[] PublisherColumns =
    [
        new(nameof(RevenueRow.OrderCode), "Mã đơn", 22),
        new(nameof(RevenueRow.CreatedAt), "Ngày tạo", 16),
        new(nameof(RevenueRow.GameTitle), "Tên game", 19),
        new(nameof(RevenueRow.Username), "Khách hàng", 13),
        new(nameof(RevenueRow.Quantity), "SL", 6, true),
        new(nameof(RevenueRow.UnitPrice), "Đơn giá (đ)", 11, true),
        new(nameof(RevenueRow.Amount), "Thành tiền (đ)", 13, true),
        new(nameof(RevenueRow.Kind), "Loại", 9)
    ];
}
