using Pipe_Hub.UI.Controls;
using LiveChartsCore.Measure;
using LiveChartsCore.SkiaSharpView.Painting;
using LiveChartsCore.SkiaSharpView.WinForms;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Helpers;
using SkiaSharp;

namespace Pipe_Hub.UI.Forms.Shared;

/// <summary>
/// Dashboard hiển thị 3 biểu đồ (Ch.6): doanh thu 12 tháng (Bar), CCU 7 ngày (Line), 
/// phân bố game theo thể loại (Pie). Dùng LiveCharts2.
/// </summary>
public partial class DashboardForm : Form
{
    private readonly IReportService _reportService;
    private readonly IGameService _gameService;

    private ActionToolStrip _toolStrip = null!;
    private ToolStripButton _btnRefresh = null!;
    private ToolStripLabel _lblLastUpdate = null!;
    private CartesianChart _chartRevenue = null!;
    private CartesianChart _chartCcu = null!;
    private PieChart _chartGenre = null!;
    private StatusStrip _statusStrip = null!;
    private ToolStripStatusLabel _lblStatus = null!;
    private Label _lblKpiRevenue = null!;
    private Label _lblKpiCcu = null!;
    private Label _lblKpiGenres = null!;
    private Label _lblKpiPending = null!;
    private readonly Label _lblEmptyRevenue = new();
    private readonly Label _lblEmptyCcu = new();
    private readonly Label _lblEmptyGenre = new();
    private Panel _pnlRevenue = null!;
    private Panel _pnlCcu = null!;
    private Panel _pnlGenre = null!;
    private bool _chartsDataBound; // Final-check mục 3: chỉ bật AutoUpdate sau khi đã gán dữ liệu
    private bool _chartsRecreated; // Final-check mục 3: đã tạo lại control biểu đồ sau lần bind đầu

    public DashboardForm(IReportService reportService, IGameService gameService)
    {
        _reportService = reportService;
        _gameService = gameService;
        InitializeComponents();
        FrostyTheme.ApplyAll(this); // T12 Buoc 3: dong bo theme quan tri (giu kieu quan tri, khong doi bo cuc)
        Load += async (s, e) => await LoadDataAsync();
        // T13 mục 7: sau layout khung đầu mới ép kích thước tường minh + vẽ lại biểu đồ —
        // LiveCharts không tự vẽ khung đầu khi cửa sổ mở maximized (biểu đồ trống tới lần resize đầu).
        Shown += (s, e) => BeginInvoke((Action)RefreshChartsAfterLayout);
    }

    private void InitializeComponents()
    {
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;

        Text = "Dashboard — Tổng quan";
        ClientSize = new Size(1200, 800);
        StartPosition = FormStartPosition.CenterParent;
        Font = FrostyTheme.UiFont;

        // ===== ToolStrip =====
        _toolStrip = new ActionToolStrip();
        _btnRefresh = _toolStrip.AddAsyncButton("Làm mới", LoadDataAsync);
        _lblLastUpdate = new ToolStripLabel("Đang tải…") { ForeColor = FrostyTheme.TextMuted };
        _toolStrip.AddSeparator();
        _toolStrip.Items.Add(_lblLastUpdate);

        // ===== Layout 2x2 =====
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            Padding = Padding.Empty
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));

        // Revenue chart (top-left)
        _pnlRevenue = BuildChartPanel("Doanh thu theo tháng");
        var pnlRevenue = _pnlRevenue;
        _chartRevenue = new CartesianChart { Dock = DockStyle.Fill, Size = new Size(560, 300), AutoUpdateEnabled = false };
        pnlRevenue.Controls.Add(_chartRevenue);
        ConfigureEmptyLabel(_lblEmptyRevenue);
        pnlRevenue.Controls.Add(_lblEmptyRevenue);

        // CCU chart (top-right)
        _pnlCcu = BuildChartPanel("Đỉnh người chơi đồng thời · 7 ngày");
        var pnlCcu = _pnlCcu;
        _chartCcu = new CartesianChart { Dock = DockStyle.Fill, Size = new Size(560, 300), AutoUpdateEnabled = false };
        pnlCcu.Controls.Add(_chartCcu);
        ConfigureEmptyLabel(_lblEmptyCcu);
        pnlCcu.Controls.Add(_lblEmptyCcu);

        // Genre chart (bottom, span 2)
        _pnlGenre = BuildChartPanel("Số game theo thể loại");
        var pnlGenre = _pnlGenre;
        // FINAL mục 3: biểu đồ tròn có chú thích tên thể loại bên phải, chữ sáng trên nền tối.
        _chartGenre = new PieChart
        {
            Dock = DockStyle.Fill,
            Size = new Size(1100, 300),
            AutoUpdateEnabled = false,
            LegendPosition = LegendPosition.Right,
            LegendTextPaint = new SolidColorPaint(new SKColor(199, 213, 224))
        };
        pnlGenre.Controls.Add(_chartGenre);
        ConfigureEmptyLabel(_lblEmptyGenre);
        pnlGenre.Controls.Add(_lblEmptyGenre);

        layout.Controls.Add(pnlRevenue, 0, 0);
        layout.Controls.Add(pnlCcu, 1, 0);
        layout.Controls.Add(pnlGenre, 0, 1);
        layout.SetColumnSpan(pnlGenre, 2);

        // ===== StatusStrip =====
        // T14 mục 1: chỉ giữ StatusStrip của MainForm — ẩn strip riêng của Dashboard.
        _statusStrip = new StatusStrip { Dock = DockStyle.Bottom, Visible = false };
        _lblStatus = new ToolStripStatusLabel("Sẵn sàng") { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
        _statusStrip.Items.Add(_lblStatus);

        var metrics = new TableLayoutPanel
        {
            Dock = DockStyle.Top, Height = 108, ColumnCount = 4, RowCount = 1,
            Padding = new Padding(0, 10, 0, 8), Tag = FrostyTheme.StoreStyled, BackColor = FrostyTheme.Panel
        };
        for (int i = 0; i < 4; i++) metrics.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        metrics.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _lblKpiRevenue = Metric("Doanh thu thống kê", FrostyTheme.Lime);
        _lblKpiCcu = Metric("Đỉnh CCU ngày cuối", FrostyTheme.Accent);
        _lblKpiGenres = Metric("Thể loại", FrostyTheme.StoreWhite);
        _lblKpiPending = Metric("Game chờ duyệt", FrostyTheme.StoreWhite);

        Label Metric(string caption, Color color)
        {
            var card = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14, 10, 10, 6),
                BackColor = FrostyTheme.PanelSoft, Margin = new Padding(4, 0, 4, 0) };
            var label = new Label { Text = caption, Font = FrostyTheme.HeaderFont, ForeColor = FrostyTheme.Text,
                Height = 26, Dock = DockStyle.Top, AutoEllipsis = true };
            var value = new Label { Text = "—", Font = FrostyTheme.StoreText(DeviceDpi).LongTitle, ForeColor = color,
                Dock = DockStyle.Fill, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
            card.Controls.AddRange([value, label]);
            metrics.Controls.Add(card, metrics.Controls.Count, 0);
            return value;
        }

        Controls.AddRange([layout, metrics, _toolStrip, _statusStrip]);
        // WinForms có thể đổi kích thước cả ba khung trong cùng một lượt bố trí.
        // Đợi bố trí ổn định rồi yêu cầu LiveCharts đo lại vùng vẽ.
        var resize = new System.Windows.Forms.Timer { Interval = 180 };
        resize.Tick += (_, _) =>
        {
            resize.Stop();
            if (!IsDisposed && IsHandleCreated && _chartsDataBound && layout.Height > 120)
                RecreateCharts();
        };
        layout.SizeChanged += (_, _) =>
        {
            if (IsDisposed || Disposing || !_chartsDataBound) return;
            resize.Stop();
            resize.Start();
        };
        Disposed += (_, _) => resize.Dispose();
        Load += (_, _) =>
        {
            WorkspaceStyle.Heading(this, "Tổng quan", WorkspaceStyle.AdminWidth);
            WorkspaceStyle.Toolbar(_toolStrip);
            _lblLastUpdate.Alignment = ToolStripItemAlignment.Right;
            metrics.Height = FrostyTheme.StorePixels(106, DeviceDpi);
            foreach (var panel in new[] { _pnlRevenue, _pnlCcu, _pnlGenre })
            {
                if (panel.Tag is not Label title) continue;
                title.SendToBack();
                title.ForeColor = FrostyTheme.Accent;
                title.Height = Math.Max(title.Font.Height + 8, FrostyTheme.StorePixels(28, DeviceDpi));
            }
        };
        this.RegisterShortcut(Keys.F5, async () => await LoadDataAsync());
    }

    private static void ConfigureEmptyLabel(Label label)
    {
        label.Dock = DockStyle.Fill;
        label.Text = "Chưa có dữ liệu";
        label.TextAlign = ContentAlignment.MiddleCenter;
        label.ForeColor = FrostyTheme.TextMuted;
        label.BackColor = FrostyTheme.Panel;
        label.Visible = false;
    }

    private static void SetPanelTitle(Panel panel, string baseTitle, bool isEmpty)
    {
        if (panel.Tag is Label titleLabel)
        {
            titleLabel.Text = isEmpty ? baseTitle + " — Chưa có dữ liệu" : baseTitle;
        }
    }

    private Panel BuildChartPanel(string title)
    {
        var pnl = new Panel { Dock = DockStyle.Fill, Padding = new Padding(9), Margin = new Padding(4), BackColor = FrostyTheme.Panel };
        var lbl = new Label
        {
            Text = title,
            Dock = DockStyle.Top,
            Height = 25,
            Font = FrostyTheme.HeaderFont,
            ForeColor = FrostyTheme.Accent
        };
        pnl.Controls.Add(lbl);
        pnl.Tag = lbl;
        return pnl;
    }

    private async Task LoadDataAsync()
    {
        await this.RunSafeAsync(async () =>
        {
            _btnRefresh.Enabled = false;
            _lblStatus.Text = "Đang tải dữ liệu...";

            try
            {
                var revenue = await _reportService.GetRevenueByMonthAsync(12);
                var ccu = await _reportService.GetCcuByDayAsync(7);
                var genres = await _reportService.GetGameCountByGenreAsync();
                if (IsDisposed || Disposing) return;

                BindRevenueChart(revenue);
                BindCcuChart(ccu);
                BindGenreChart(genres);
                _chartsDataBound = true;

                _lblKpiRevenue.Text = $"{revenue.Sum(d => d.TotalRevenue):N0}đ";
                _lblKpiCcu.Text = ccu.Count > 0 ? $"{ccu[^1].PeakConcurrentPlayers:N0} người" : "0 người";
                _lblKpiGenres.Text = $"{genres.Count} thể loại";
                try
                {
                    var allGames = await _gameService.GetAllVisibleAsync();
                    _lblKpiPending.Text = $"{allGames.Count(g => g.Status == "Pending"):N0} game";
                }
                catch
                {
                    _lblKpiPending.Text = "—";
                }

                _lblEmptyRevenue.Visible = revenue.Count == 0 || revenue.All(d => d.TotalRevenue == 0);
                _lblEmptyCcu.Visible = ccu.Count == 0 || ccu.All(d => d.PeakConcurrentPlayers == 0);
                _lblEmptyGenre.Visible = genres.Count == 0;
                SetPanelTitle(_pnlRevenue, "Doanh thu theo tháng", _lblEmptyRevenue.Visible);
                SetPanelTitle(_pnlCcu, "Đỉnh người chơi đồng thời · 7 ngày", _lblEmptyCcu.Visible);
                SetPanelTitle(_pnlGenre, "Số game theo thể loại", _lblEmptyGenre.Visible);

                _lblLastUpdate.Text = $"Cập nhật: {DateTime.Now:HH:mm:ss dd/MM/yyyy}";
                _lblStatus.Text = $"Đã tải: {revenue.Count} tháng | {ccu.Count} ngày | {genres.Count} thể loại";
                // Ép vẽ khung đầu tiên: khi cửa sổ offscreen ở trạng thái maximized, LiveCharts
                // không tự vẽ lại cho tới lần đổi kích thước đầu tiên (biểu đồ trống dù trục đã đúng).
                _chartRevenue.Update();
                _chartCcu.Update();
                _chartGenre.Update();
                _chartRevenue.Invalidate(true);
                _chartCcu.Invalidate(true);
                _chartGenre.Invalidate(true);
                // T13 mục 7: lặp lại sau khi hàng đợi layout xử lý xong để khung đầu không trống.
                BeginInvoke((Action)RefreshChartsAfterLayout);
            }
            finally
            {
                _btnRefresh.Enabled = true;
            }
        });
    }
}
