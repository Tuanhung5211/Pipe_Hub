using LiveChartsCore;
using LiveChartsCore.Measure;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using LiveChartsCore.SkiaSharpView.WinForms;
using Pipe_Hub.BLL.DTOs;
using SkiaSharp;

namespace Pipe_Hub.UI.Forms.Shared;

public partial class DashboardForm
{
    /// <summary>
    /// Ép kích thước tường minh từ panel chứa rồi vẽ lại (T13 mục 7). Chỉ chạy khi panel đã có
    /// kích thước thật sau layout — gọi từ Shown/BeginInvoke sau khi gán dữ liệu.
    /// </summary>
    private void RefreshChartsAfterLayout()
    {
        if (_chartRevenue is null || IsDisposed) return;
        // Final-check mục 3: bật lại AutoUpdate SAU khi đã gán dữ liệu (LoadDataAsync) để
        // LiveCharts đo lần đầu với series thật — trước đây đo lúc chưa có dữ liệu rồi
        // không đo lại cho tới resize cửa sổ (khung đầu trống dù maximize).
        if (_chartsDataBound)
        {
            _chartRevenue.AutoUpdateEnabled = true;
            _chartCcu.AutoUpdateEnabled = true;
            _chartGenre.AutoUpdateEnabled = true;
            // Final-check mục 3: LiveCharts không đo lại sau khi gán dữ liệu ở khung đầu
            // (chỉ hiện sau resize cửa sổ) — tạo lại control biểu đồ một lần sau bind để
            // lần vẽ đầu tiên của control mới đo với series sẵn có.
            if (!_chartsRecreated)
            {
                _chartsRecreated = true;
                RecreateCharts();
                return;
            }
        }
        EnsureChartSize(_chartRevenue, _pnlRevenue);
        EnsureChartSize(_chartCcu, _pnlCcu);
        EnsureChartSize(_chartGenre, _pnlGenre);
        _chartRevenue.Update();
        _chartCcu.Update();
        _chartGenre.Update();
        // Final-check mục 3: ép LiveCharts đo lại bằng API lõi (Control.Update chỉ vẽ lại bề mặt).
        _chartRevenue.CoreChart?.Update();
        _chartCcu.CoreChart?.Update();
        _chartGenre.CoreChart?.Update();
        _chartRevenue.Invalidate(true);
        _chartCcu.Invalidate(true);
        _chartGenre.Invalidate(true);
    }

    // Thay control biểu đồ bằng control mới mang nguyên Series/Axes đã gán (Final-check mục 3).
    private void RecreateCharts()
    {
        var newRevenue = new CartesianChart
        {
            AnimationsSpeed = TimeSpan.Zero,
            Dock = DockStyle.Fill,
            Series = _chartRevenue.Series,
            XAxes = _chartRevenue.XAxes,
            YAxes = _chartRevenue.YAxes
        };
        ReplaceInPanel(_pnlRevenue, _chartRevenue, newRevenue);
        _chartRevenue = newRevenue;

        var newCcu = new CartesianChart
        {
            AnimationsSpeed = TimeSpan.Zero,
            Dock = DockStyle.Fill,
            Series = _chartCcu.Series,
            XAxes = _chartCcu.XAxes,
            YAxes = _chartCcu.YAxes
        };
        ReplaceInPanel(_pnlCcu, _chartCcu, newCcu);
        _chartCcu = newCcu;

        var newGenre = new PieChart
        {
            AnimationsSpeed = TimeSpan.Zero,
            Dock = DockStyle.Fill,
            Series = _chartGenre.Series,
            LegendPosition = _chartGenre.LegendPosition,
            LegendTextPaint = _chartGenre.LegendTextPaint
        };
        ReplaceInPanel(_pnlGenre, _chartGenre, newGenre);
        _chartGenre = newGenre;

        BeginInvoke((Action)RefreshChartsAfterLayout);
    }

    private static void ReplaceInPanel(Panel panel, Control oldControl, Control newControl)
    {
        var idx = panel.Controls.GetChildIndex(oldControl);
        panel.Controls.Remove(oldControl);
        panel.Controls.Add(newControl);
        if (idx >= 0) panel.Controls.SetChildIndex(newControl, idx);
        oldControl.Dispose();
    }

    private static void EnsureChartSize(Control chart, Panel panel)
    {
        if (panel.ClientSize.Width <= 40 || panel.ClientSize.Height <= 40) return;
        int titleHeight = (panel.Tag as Label)?.Height ?? 0;
        var size = new Size(
            Math.Max(120, panel.ClientSize.Width - panel.Padding.Horizontal),
            Math.Max(60, panel.ClientSize.Height - panel.Padding.Vertical - titleHeight));
        // LiveCharts không tự đo lại series ở khung đầu khi kích thước không đổi (trục mặc định
        // 0–10, không có cột/đường). Đặt Size trực tiếp bị Dock=Fill nuốt mất nên phải tạm tháo
        // Dock, đổi cỡ + Refresh() đồng bộ để ép đo lại, rồi gắn Dock=Fill trở lại (T13 mục 7 —
        // đã kiểm chứng resize cửa sổ thật thì biểu đồ hiện đủ).
        chart.Dock = DockStyle.None;
        chart.Size = new Size(size.Width, size.Height + 1);
        chart.Refresh();
        chart.Size = size;
        chart.Dock = DockStyle.Fill;
        chart.PerformLayout();
    }

    private void BindRevenueChart(IReadOnlyList<RevenueByMonthDto> data)
    {
        if (data.Count == 0)
        {
            _chartRevenue.Series = Array.Empty<ISeries>();
            return;
        }

        _chartRevenue.Series = new ISeries[]
        {
            new ColumnSeries<decimal>
            {
                Values = data.Select(d => d.TotalRevenue).ToArray(),
                Name = "Doanh thu (đ)",
                DataLabelsPaint = new SolidColorPaint(new SKColor(164, 208, 7)),
                DataLabelsPosition = DataLabelsPosition.Top,
                DataLabelsSize = 10,
                DataLabelsFormatter = point => point.Model.ToString("N0")
            }
        };

        _chartRevenue.XAxes = new[]
        {
            new Axis
            {
                Labels = data.Select(d => d.Label).ToArray(),
                LabelsPaint = new SolidColorPaint(new SKColor(199, 213, 224)),
                SeparatorsPaint = new SolidColorPaint(new SKColor(42, 71, 94))
            }
        };

        var maxRevenue = data.Count == 0 ? 10d : (double)data.Max(d => d.TotalRevenue) * 1.55;
        _chartRevenue.YAxes = new[]
        {
            new Axis
            {
                // T12 Bước 1 (vòng 2): đặt MaxLimit tường minh từ dữ liệu — bỏ MinLimit
                // một mình không đủ vì LiveCharts đo trục ở thang mặc định [0,10] trước
                // khi series lớn kịp gắn, cột doanh thu nằm ngoài khung nhìn.
                MinLimit = 0,
                MaxLimit = Math.Max(10, maxRevenue),
                Labeler = value => value.ToString("N0"),
                LabelsPaint = new SolidColorPaint(new SKColor(199, 213, 224)),
                SeparatorsPaint = new SolidColorPaint(new SKColor(42, 71, 94))
            }
        };
    }

    private void BindCcuChart(IReadOnlyList<CcuByDayDto> data)
    {
        if (data.Count == 0)
        {
            _chartCcu.Series = Array.Empty<ISeries>();
            return;
        }

        _chartCcu.Series = new ISeries[]
        {
            new LineSeries<int>
            {
                Values = data.Select(d => d.PeakConcurrentPlayers).ToArray(),
                Name = "Đỉnh CCU",
                GeometrySize = 10,
                LineSmoothness = 0.5,
                Fill = new SolidColorPaint(SKColors.LightBlue.WithAlpha(60))
            }
        };

        _chartCcu.XAxes = new[]
        {
            new Axis
            {
                Labels = data.Select(d => d.Label).ToArray(),
                LabelsPaint = new SolidColorPaint(new SKColor(199, 213, 224)),
                SeparatorsPaint = new SolidColorPaint(new SKColor(42, 71, 94))
            }
        };

        var maxCcu = data.Count == 0 ? 10d : data.Max(d => (double)d.PeakConcurrentPlayers) * 1.5 + 1;
        _chartCcu.YAxes = new[]
        {
            new Axis
            {
                // T12 Bước 1 (vòng 2): MaxLimit tường minh từ dữ liệu như biểu đồ doanh thu.
                MinLimit = 0,
                MaxLimit = Math.Max(2, maxCcu) + 0.5,
                MinStep = 1,
                Labeler = value => value.ToString("N0"),
                LabelsPaint = new SolidColorPaint(new SKColor(199, 213, 224)),
                SeparatorsPaint = new SolidColorPaint(new SKColor(42, 71, 94))
            }
        };
    }

    private void BindGenreChart(IReadOnlyList<GameCountByGenreDto> data)
    {
        if (data.Count == 0)
        {
            _chartGenre.Series = Array.Empty<ISeries>();
            return;
        }

        var series = data.Select(d => new PieSeries<int>
        {
            Values = new[] { d.GameCount },
            Name = d.GenreName,
            DataLabelsPaint = new SolidColorPaint(SKColors.White),
            DataLabelsSize = 12,
            DataLabelsPosition = PolarLabelsPosition.Middle
        }).ToArray();

        _chartGenre.Series = series;
    }
}
