using LiveChartsCore;
using LiveChartsCore.Measure;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using LiveChartsCore.SkiaSharpView.WinForms;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Security;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.BLL.Reports;
using Pipe_Hub.DAL.AdoNet;
using Pipe_Hub.UI.Helpers;
using SkiaSharp;

namespace Pipe_Hub.UI.Forms.Shared;

/// <summary>
/// Báo cáo tổng hợp (gộp Tổng quan + Báo cáo doanh thu): KPI + biểu đồ doanh thu theo tháng
/// (bán game + bán vật phẩm trong game) + CCU 7 ngày + bảng giao dịch chi tiết lọc/xuất Excel/PDF
/// + đối chiếu EF/ADO.NET. Biểu đồ "Số game theo thể loại" nằm riêng ở Quản lý game.
/// </summary>
public class ReportForm : RevenueReportForm
{
    private readonly IReportService _reportService;
    private readonly IInGameItemService _itemService;
    private readonly IRevenueAdoRepository _adoRepo;
    private CartesianChart _chartRevenue = null!;
    private CartesianChart _chartCcu = null!;
    private Label _kpiGame = null!;
    private Label _kpiItem = null!;
    private Label _kpiTotal = null!;
    private Label _kpiCcu = null!;
    private static SKColor Ink(Color color) => new((uint)color.ToArgb());
    private readonly bool _forPublisher;
    private bool _headerBound;
    private bool _headerRecreated;

    public ReportForm(IReportService reportService, ExcelReportBuilder excelBuilder,
        PdfReportBuilder pdfBuilder, IRevenueAdoRepository adoRepo, IInGameItemService itemService, CurrentUserContext user)
        : base(user.IsAdmin ? "Tổng quan và doanh thu" : "Doanh thu của tôi", user.HasPublisherAccess, excelBuilder, pdfBuilder)
    {
        _forPublisher = user.HasPublisherAccess;
        _reportService = reportService;
        _itemService = itemService;
        _adoRepo = adoRepo;
        BuildHeader();
    }

    private int Px(int value) => FrostyTheme.StorePixels(value, DeviceDpi);

    private void BuildHeader()
    {
        Sources.Visible = true;
        HeaderHost.Visible = true;
        HeaderHost.Height = Px(300);
        HeaderHost.Padding = new Padding(8, 6, 8, 6);
        HeaderHost.BackColor = FrostyTheme.Panel;

        var kpis = new TableLayoutPanel
        {
            Dock = DockStyle.Top, Height = Px(76), ColumnCount = 4, RowCount = 1,
            Padding = new Padding(0, 0, 0, 6), BackColor = FrostyTheme.Panel
        };
        for (var i = 0; i < 4; i++) kpis.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        kpis.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _kpiGame = AddKpi(kpis, "Doanh thu bán game", FrostyTheme.Accent);
        _kpiItem = AddKpi(kpis, "Doanh thu vật phẩm", FrostyTheme.Lime);
        _kpiTotal = AddKpi(kpis, "Tổng doanh thu", FrostyTheme.StoreWhite);
        _kpiCcu = AddKpi(kpis, "Đỉnh CCU 7 ngày", FrostyTheme.StoreWhite);

        var charts = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = FrostyTheme.Panel
        };
        charts.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        charts.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        charts.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var pnlRevenue = ChartPanel("Doanh thu · 12 tháng có giao dịch gần nhất");
        var legend = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = Px(22), WrapContents = false };
        foreach (var (label, color) in new[] { ("●  Game", FrostyTheme.Accent), ("●  Vật phẩm", FrostyTheme.Lime) })
            legend.Controls.Add(new Label { Text = label, AutoSize = true, Font = FrostyTheme.UiFont, ForeColor = color });
        pnlRevenue.Controls.Add(legend);
        _chartRevenue = NewRevenueChart();
        pnlRevenue.Controls.Add(_chartRevenue);
        _chartRevenue.BringToFront();
        var pnlCcu = ChartPanel("Đỉnh người chơi đồng thời · 7 ngày");
        _chartCcu = NewCcuChart();
        pnlCcu.Controls.Add(_chartCcu);
        _chartCcu.BringToFront();
        charts.Controls.Add(pnlRevenue, 0, 0);
        charts.Controls.Add(pnlCcu, 1, 0);

        HeaderHost.Controls.AddRange([charts, kpis]);
        void FitHeader()
        {
            // Trên cửa sổ thấp, đổi giữa thẻ số liệu và biểu đồ để giữ chỗ cho trục và bảng.
            var compact = ClientSize.Height < Px(720);
            var expanded = Sources.ShowChart ?? !compact;
            kpis.Visible = !expanded || !compact;
            charts.Visible = expanded;
            Sources.ChartState(expanded);
            HeaderHost.Height = expanded
                ? compact ? Px(228) : Math.Clamp(ClientSize.Height - Px(425), Px(295), Px(316))
                : kpis.Height + HeaderHost.Padding.Vertical;
        }
        Sources.ChartChanged += FitHeader;
        ClientSizeChanged += (_, _) => FitHeader();
        Load += (_, _) => FitHeader();
        Load += (_, _) => BeginInvoke((Action)RecreateHeaderChartsOnce);
    }

    private Label AddKpi(TableLayoutPanel host, string caption, Color color)
    {
        var card = new Panel
        {
            Dock = DockStyle.Fill, Padding = new Padding(0, 8, 8, 7),
            BackColor = FrostyTheme.PanelSoft, Margin = new Padding(4, 0, 4, 0)
        };
        var title = new Label { Text = caption, Dock = DockStyle.Top, Height = Px(22),
            ForeColor = FrostyTheme.Text, Font = FrostyTheme.StoreText(DeviceDpi).Nav, AutoEllipsis = true };
        var value = new Label { Text = "—", Dock = DockStyle.Fill,
            ForeColor = color, Font = FrostyTheme.StoreText(DeviceDpi).LongTitle,
            TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
        var accent = new Panel { Dock = DockStyle.Left, Width = Px(3), BackColor = color, Margin = Padding.Empty };
        card.Controls.AddRange([value, title, accent]);
        title.Padding = value.Padding = new Padding(Px(10), 0, 0, 0);
        host.Controls.Add(card, host.Controls.Count, 0);
        return value;
    }

    private Panel ChartPanel(string title)
    {
        var panel = new Panel { Dock = DockStyle.Fill, Margin = new Padding(4), BackColor = FrostyTheme.Panel, Padding = new Padding(8) };
        var lbl = new Label { Text = title, Dock = DockStyle.Top, Height = Px(22),
            ForeColor = FrostyTheme.Accent, Font = FrostyTheme.StoreText(DeviceDpi).Nav, AutoEllipsis = true };
        panel.Controls.Add(lbl);
        lbl.SendToBack();
        return panel;
    }

    private static CartesianChart NewRevenueChart() => new()
    {
        Dock = DockStyle.Fill, AutoUpdateEnabled = false, AnimationsSpeed = TimeSpan.Zero,
        YAxes = [new Axis { MinLimit = 0, Labeler = v => v.ToString("N0"),
            LabelsPaint = new SolidColorPaint(Ink(FrostyTheme.Text)),
            SeparatorsPaint = new SolidColorPaint(Ink(FrostyTheme.Border)) }]
    };

    private static CartesianChart NewCcuChart() => new()
    {
        Dock = DockStyle.Fill, AutoUpdateEnabled = false, AnimationsSpeed = TimeSpan.Zero,
        YAxes = [new Axis { MinLimit = 0, MaxLimit = 3.5,
            LabelsPaint = new SolidColorPaint(Ink(FrostyTheme.Text)),
            SeparatorsPaint = new SolidColorPaint(Ink(FrostyTheme.Border)) }]
    };

    private void BindRevenue(IReadOnlyList<RevenueByMonthDto> data)
    {
        double peak = data.Count == 0 ? 0 : (double)data.Max(d => Math.Max(d.GameRevenue, d.ItemRevenue));
        if (_chartRevenue.YAxes?.FirstOrDefault() is Axis axis)
        {
            double scale = Math.Pow(10, Math.Floor(Math.Log10(Math.Max(1, peak / 2))));
            axis.MinStep = Math.Max(1, Math.Ceiling(peak / 2 / scale) * scale);
        }
        _chartRevenue.Series = data.Count == 0 ? Array.Empty<ISeries>() : new ISeries[]
        {
            new ColumnSeries<decimal> { Values = data.Select(d => d.GameRevenue).ToArray(), Name = "Bán game",
                Fill = new SolidColorPaint(Ink(FrostyTheme.Accent)) },
            new ColumnSeries<decimal> { Values = data.Select(d => d.ItemRevenue).ToArray(), Name = "Vật phẩm",
                Fill = new SolidColorPaint(Ink(FrostyTheme.Lime)) }
        };
        _chartRevenue.XAxes = data.Count == 0 ? Array.Empty<Axis>() : new[]
        {
            new Axis { Labels = data.Select(d => d.Label).ToArray(),
                LabelsPaint = new SolidColorPaint(Ink(FrostyTheme.Text)),
                SeparatorsPaint = new SolidColorPaint(Ink(FrostyTheme.Border)) }
        };
    }

    private void BindCcu(IReadOnlyList<CcuByDayDto> data)
    {
        _chartCcu.Series = data.Count == 0 ? Array.Empty<ISeries>() : new ISeries[]
        {
            new LineSeries<int> { Values = data.Select(d => d.PeakConcurrentPlayers).ToArray(), Name = "CCU",
                GeometrySize = 8, Stroke = new SolidColorPaint(Ink(FrostyTheme.Accent), 3),
                Fill = new SolidColorPaint(Ink(FrostyTheme.Accent).WithAlpha(60)) }
        };
        _chartCcu.XAxes = data.Count == 0 ? Array.Empty<Axis>() : new[]
        {
            new Axis { Labels = data.Select(d => d.Label).ToArray(),
                LabelsPaint = new SolidColorPaint(Ink(FrostyTheme.Text)),
                SeparatorsPaint = new SolidColorPaint(Ink(FrostyTheme.Border)) }
        };
        var max = data.Count == 0 ? 0 : data.Max(d => d.PeakConcurrentPlayers);
        var axis = _chartCcu.YAxes?.FirstOrDefault();
        if (axis is not null)
        {
            axis.MinStep = Math.Max(1, Math.Ceiling(max / 4.0));
            axis.MaxLimit = Math.Max(3.5, max + 0.5);
        }
        _kpiCcu.Text = $"{max:N0} người";
    }

    private void RecreateHeaderChartsOnce()
    {
        if (!_headerBound || _headerRecreated || IsDisposed) return;
        _headerRecreated = true;
        SwapChart(ref _chartRevenue);
        SwapChart(ref _chartCcu);
    }

    private static void SwapChart(ref CartesianChart chart)
    {
        var parent = chart.Parent;
        if (parent is null) return;
        var series = chart.Series;
        var xAxes = chart.XAxes;
        var yAxes = chart.YAxes;
        parent.Controls.Remove(chart);
        chart.Dispose();
        chart = new CartesianChart
        {
            Dock = DockStyle.Fill, AnimationsSpeed = TimeSpan.Zero,
            Series = series, XAxes = xAxes, YAxes = yAxes
        };
        parent.Controls.Add(chart);
        chart.BringToFront();
    }

    protected override void ClearTotals()
    {
        if (_kpiGame != null) _kpiGame.Text = _kpiItem.Text = _kpiTotal.Text = "—";
    }

    protected override async Task RefreshHeaderAsync()
    {
        var revenue = await _reportService.GetRevenueByMonthAsync(12);
        var ccu = await _reportService.GetCcuByDayAsync(7);
        if (IsDisposed) return;
        BindRevenue(revenue);
        BindCcu(ccu);
        _headerBound = true;
        RecreateHeaderChartsOnce();
    }

    protected override async Task<List<RevenueRow>> QueryAsync(RevenueFilterDto filter)
    {
        var rows = _forPublisher
            ? (await _reportService.GetRevenueDetailsForPublisherAsync(filter)).Select(RevenueRow.FromItem).ToList()
            : (await _reportService.GetRevenueDetailsAsync(filter)).Select(RevenueRow.FromOrder).ToList();
        var sales = await _itemService.GetSalesAsync(filter.FromDate, filter.ToDate);
        if (filter.MinAmount is decimal min) sales = sales.Where(s => s.Subtotal >= min).ToList();
        if (filter.MaxAmount is decimal max && max > 0) sales = sales.Where(s => s.Subtotal <= max).ToList();

        if (IsDisposed) return [];
        rows.AddRange(sales.Select(RevenueRow.FromInGameItemSale));
        return rows.OrderByDescending(r => r.CreatedAt).ToList();
    }

    protected override void UpdateTotals(IReadOnlyList<RevenueRow> rows)
    {
        var games = rows.Where(r => r.Kind == "Game").Sum(r => r.Amount);
        var items = rows.Where(r => r.Kind == "Vật phẩm").Sum(r => r.Amount);
        _kpiGame.Text = Sources.Selected == "Vật phẩm" ? "—" : $"{games:N0} đ";
        _kpiItem.Text = Sources.Selected == "Game" ? "—" : $"{items:N0} đ";
        _kpiTotal.Text = $"{games + items:N0} đ";
    }

    protected override async Task CompareAsync()
    {
        var ef = (await _reportService.GetRevenueByMonthAsync(12)).ToDictionary(x => (x.Year, x.Month), x => x.TotalRevenue);
        if (IsDisposed) return;
        var ado = (await _adoRepo.GetRevenueByMonthAsync(12))
            .ToDictionary(x => (x.Year, x.Month), x => x.TotalRevenue);
        if (IsDisposed) return;

        var differences = new List<string>();
        foreach (var key in ef.Keys.Union(ado.Keys).Order())
        {
            bool hasEf = ef.TryGetValue(key, out var left);
            bool hasAdo = ado.TryGetValue(key, out var right);
            if (hasEf && hasAdo && left == right) continue;
            differences.Add($"{key.Month:D2}/{key.Year}   EF: {(hasEf ? left.ToString("N0") : "thiếu")}   ADO: {(hasAdo ? right.ToString("N0") : "thiếu")}");
        }
        var result = differences.Count > 0 ? string.Join(Environment.NewLine, differences)
            : ef.Count == 0 ? "Chưa có doanh thu để đối chiếu."
            : $"Khớp {ef.Count} tháng. Tổng doanh thu mỗi bên là {ef.Values.Sum():N0} đ.";
        MessageBox.Show(this, "Đối chiếu tối đa 12 tháng có giao dịch gần nhất (gồm game + vật phẩm), không áp dụng bộ lọc trên bảng.\n\n" + result,
            "Đối chiếu EF Core và ADO.NET", MessageBoxButtons.OK,
            differences.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
    }
}
