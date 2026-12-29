using Pipe_Hub.BLL.Common;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.BLL.Reports;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Shared;

public abstract class RevenueReportForm : Form
{
    private readonly FrostyDatePicker _from = new() { Value = DateTime.Today.AddMonths(-1) };
    private readonly FrostyDatePicker _to = new() { Value = DateTime.Today };
    private readonly NumericUpDown _min = AmountField(), _max = AmountField();
    private readonly RevenueFilters _filters;
    private readonly TableLayoutPanel _fields = new(), _actions = new();
    private readonly DataGridView _grid = new();
    private readonly ProgressBar _progress = new() { Visible = false };
    private readonly Button _excel, _pdf, _preview;
    private readonly bool _publisher;
    /// <summary>Khu vực đầu báo cáo (KPI + biểu đồ tổng quan) cho form gộp Tổng quan + Báo cáo.</summary>
    protected readonly Panel HeaderHost = new() { Dock = DockStyle.Top, Visible = false };
    private Label _summary = null!;
    private bool _busy;
    private string _period = "";
    private List<RevenueRow>? _loadedRows;
    private protected readonly WorkspaceFilters Sources = new("biểu đồ",
        ("", "Tất cả"), ("Game", "Game"), ("Vật phẩm", "Vật phẩm"));

    protected RevenueReportForm(string title, bool publisher, ExcelReportBuilder excel, PdfReportBuilder pdf)
    {
        _publisher = publisher;
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = title;
        ClientSize = new Size(1200, 640);
        StartPosition = FormStartPosition.CenterParent;
        Font = FrostyTheme.UiFont;

        _fields.Dock = DockStyle.Top;
        _fields.Height = 96;
        _fields.Padding = new Padding(12, 8, 12, 12);
        _fields.ColumnCount = 5;
        _fields.RowCount = 2;
        _fields.RowStyles.Add(new RowStyle(SizeType.Percent, 42));
        _fields.RowStyles.Add(new RowStyle(SizeType.Percent, 58));
        void AddField(int index, string caption, Control field)
        {
            _fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
            _fields.Controls.Add(new Label { Text = caption, Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true }, index, 0);
            field.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            field.Margin = new Padding(4, 0, 18, 0);
            field.AccessibleName = caption;
            DarkScrollPanel.ApplyDarkScrollTheme(field);
            _fields.Controls.Add(field, index, 1);
        }
        AddField(0, "Từ ngày", _from);
        AddField(1, "Đến ngày", _to);
        AddField(2, "Giá trị từ (đ)", _min);
        AddField(3, "Đến (đ) · 0 = bỏ giới hạn", _max);
        _fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
        var reset = new FrostyButton { Text = "Đặt lại", Dock = DockStyle.Fill, Margin = new Padding(3, 0, 3, 2) };
        reset.Click += async (_, _) =>
        {
            Sources.SelectFilter("");
            _from.Value = DateTime.Today.AddMonths(-1);
            _to.Value = DateTime.Today;
            _min.Value = _max.Value = 0;
            await LoadDataAsync();
        };
        var search = new FrostyButton(secondary: true) { Text = "Tìm kiếm", Dock = DockStyle.Fill };
        search.Click += async (_, _) => await LoadDataAsync();
        _fields.Controls.Add(reset, 4, 0);
        _fields.Controls.Add(search, 4, 1);
        AcceptButton = search;

        _grid.Dock = DockStyle.Fill;
        _grid.AllowUserToAddRows = _grid.AllowUserToDeleteRows = false;
        _grid.ReadOnly = true;
        _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _grid.RowHeadersVisible = _grid.AutoGenerateColumns = false;
        foreach (var col in RevenueReport.ColumnsFor(publisher))
        {
            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = col.Property switch
                {
                    nameof(RevenueRow.GameTitle) => "Game / Vật phẩm",
                    nameof(RevenueRow.OrderCode) => "Mã giao dịch",
                    nameof(RevenueRow.Quantity) => "SL",
                    _ => col.Caption
                }, DataPropertyName = col.Property, FillWeight = col.Weight,
                SortMode = DataGridViewColumnSortMode.Automatic,
                DefaultCellStyle = new DataGridViewCellStyle
                {
                    Alignment = col.Numeric ? DataGridViewContentAlignment.MiddleRight : DataGridViewContentAlignment.MiddleLeft,
                    FormatProvider = RevenueReport.Culture,
                    Format = col.Property == nameof(RevenueRow.CreatedAt) ? "dd/MM/yyyy HH:mm" : col.Numeric ? "N0" : ""
                }
            });
        }

        _actions.Dock = DockStyle.Bottom;
        _actions.Height = 64;
        _actions.Padding = new Padding(8);
        _actions.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _excel = AddAction("Xuất Excel", 132, () => ExportAsync(excel, "Excel", "xlsx"));
        _pdf = AddAction("Xuất PDF", 124, () => ExportAsync(pdf, "PDF", "pdf"));
        _preview = AddAction("In / Xem trước", 158, PreviewAsync);
        if (!publisher) AddAction("Đối chiếu EF và ADO", 200, CompareAsync);
        _actions.ColumnCount = _actions.ColumnStyles.Count + 1;
        _actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _progress.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        _progress.Margin = new Padding(16, 0, 4, 0);
        _actions.Controls.Add(_progress, _actions.ColumnCount - 1, 0);
        Controls.AddRange([_grid, _actions, HeaderHost, _fields]);
        FrostyTheme.ApplyAll(this);
        Sources.Visible = false;
        Sources.FilterChanged += ApplySource;
        Controls.Add(Sources);
        Controls.SetChildIndex(Sources, 1);
        _filters = new RevenueFilters(this, _from, _to, () => ClearRows("Bấm Tìm kiếm để cập nhật"), _min, _max);
        EnableOutput(false);
        this.RegisterShortcut(Keys.F5, async () => await LoadDataAsync());
        Load += async (_, _) =>
        {
            _summary = WorkspaceStyle.Heading(this, Text, WorkspaceStyle.AdminWidth);
            _summary.BackColor = FrostyTheme.Panel;
            void FitSummary() => _summary.Width = Math.Min(ClientSize.Width / 2, FrostyTheme.StorePixels(415, DeviceDpi));
            ClientSizeChanged += (_, _) => FitSummary();
            FitSummary();
            WorkspaceStyle.Grid(_grid, "");
            _grid.CellFormatting += (_, e) =>
            {
                if (e.ColumnIndex < 0 || e.CellStyle == null) return;
                var property = _grid.Columns[e.ColumnIndex].DataPropertyName;
                if (property == nameof(RevenueRow.Kind))
                    e.CellStyle.ForeColor = e.CellStyle.SelectionForeColor =
                        e.Value as string == "Vật phẩm" ? FrostyTheme.Lime : FrostyTheme.Accent;
            };
            _grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.DisplayedCellsExceptHeaders;
            _grid.DefaultCellStyle.Padding = new Padding(6, 8, 6, 8);
            _grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(4, 8, 4, 8);
            foreach (DataGridViewColumn column in _grid.Columns)
            {
                if (column.DataPropertyName == nameof(RevenueRow.OrderCode))
                {
                    column.MinimumWidth = TextRenderer.MeasureText("ORD-20001231235959-9999", _grid.Font).Width + 20;
                    column.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
                }
                if (column.DataPropertyName is nameof(RevenueRow.Amount) or nameof(RevenueRow.UnitPrice))
                    column.MinimumWidth = TextRenderer.MeasureText("1.000.000.000", FrostyTheme.StoreText(DeviceDpi).Nav).Width + 16;
                if (column.DefaultCellStyle.Alignment == DataGridViewContentAlignment.MiddleRight)
                    column.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
                if (column.DataPropertyName == nameof(RevenueRow.Amount))
                {
                    column.DefaultCellStyle.Font = FrostyTheme.StoreText(DeviceDpi).Nav;
                    column.DefaultCellStyle.ForeColor = FrostyTheme.StoreWhite;
                }
                if (column.DataPropertyName == nameof(RevenueRow.Kind))
                    column.MinimumWidth = FrostyTheme.StorePixels(100, DeviceDpi);
                if (column.DataPropertyName == nameof(RevenueRow.Status))
                    column.MinimumWidth = FrostyTheme.StorePixels(116, DeviceDpi);
                if (column.DataPropertyName == nameof(RevenueRow.Quantity))
                    column.MinimumWidth = FrostyTheme.StorePixels(70, DeviceDpi);
                if (column.DataPropertyName is nameof(RevenueRow.GameTitle) or nameof(RevenueRow.Username)
                    or nameof(RevenueRow.CreatedAt))
                    column.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            }
            _actions.BackColor = _fields.BackColor = FrostyTheme.PanelSoft;
            _fields.Font = FrostyTheme.StoreText(DeviceDpi).Body;
            _actions.Height = FrostyTheme.StorePixels(58, DeviceDpi);
            await LoadDataAsync();
        };
    }

    private static NumericUpDown AmountField() => new()
    {
        Maximum = 1_000_000_000, ThousandsSeparator = true
    };

    protected abstract Task<List<RevenueRow>> QueryAsync(RevenueFilterDto filter);
    protected virtual Task CompareAsync() => Task.CompletedTask;
    /// <summary>Form gộp gọi để cập nhật KPI + biểu đồ tổng quan cùng lượt với bảng chi tiết.</summary>
    protected virtual Task RefreshHeaderAsync() => Task.CompletedTask;

    private Button AddAction(string text, int width, Func<Task> click)
    {
        var button = new FrostyButton { Text = text, Dock = DockStyle.Fill };
        button.Click += async (_, _) => await RunAsync(click);
        _actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, width));
        _actions.Controls.Add(button, _actions.ColumnStyles.Count - 1, 0);
        return button;
    }

    private void EnableOutput(bool enabled) => _excel.Enabled = _pdf.Enabled = _preview.Enabled = enabled;

    protected virtual void ClearTotals() { }
    protected virtual void UpdateTotals(IReadOnlyList<RevenueRow> rows) { }

    private void ApplySource()
    {
        if (_loadedRows == null) return;
        var rows = _loadedRows.Where(r => Sources.Selected == "" || r.Kind == Sources.Selected).ToList();
        _grid.DataSource = new SortableBindingList<RevenueRow>(rows);
        UpdateTotals(rows);
        var unit = _publisher ? "dòng" : HeaderHost.Visible ? "giao dịch" : "đơn hàng";
        _summary.Text = rows.Count == 0 ? "Không có giao dịch phù hợp" :
            $"{rows.Count:N0} {unit}   ·   {rows.Sum(r => r.Amount).ToString("N0", RevenueReport.Culture)} đ";
        EnableOutput(!_busy && rows.Count > 0);
    }

    private void ClearRows(string status)
    {
        _loadedRows = null;
        foreach (var kind in new[] { "", "Game", "Vật phẩm" }) Sources.Count(kind, null);
        ClearTotals();
        EnableOutput(false);
        _grid.DataSource = null;
        if (_summary != null) _summary.Text = status;
    }

    private async Task RunAsync(Func<Task> action)
    {
        if (_busy || IsDisposed) return;
        _busy = true;
        Sources.Enabled = _fields.Enabled = _actions.Enabled = _grid.Enabled = false;
        try { await this.RunSafeAsync(action); }
        finally
        {
            _busy = false;
            if (!IsDisposed)
            {
                Sources.Enabled = _fields.Enabled = _actions.Enabled = _grid.Enabled = true;
                _progress.Visible = false;
                EnableOutput(_grid.RowCount > 0);
            }
        }
    }

    private Task LoadDataAsync() => RunAsync(async () =>
    {
        var filter = _filters.Read();
        if (filter == null)
        {
            ClearRows("Kiểm tra lại khoảng ngày và số tiền");
            return;
        }
        ClearRows("Đang tải…");
        try
        {
            await RefreshHeaderAsync();
            var rows = await QueryAsync(filter);
            if (IsDisposed) return;
            if (filter != _filters.Read()) { ClearTotals(); return; }
            _loadedRows = rows;
            Sources.Count("", rows.Count);
            Sources.Count("Game", rows.Count(r => r.Kind == "Game"));
            Sources.Count("Vật phẩm", rows.Count(r => r.Kind == "Vật phẩm"));
            _period = $"{_from.Value:dd/MM/yyyy} – {_to.Value:dd/MM/yyyy}";
            if (filter.MinAmount is decimal min) _period += $"   ·   Từ {min:N0} đ";
            if (filter.MaxAmount is decimal max) _period += $"   ·   Đến {max:N0} đ";
            ApplySource();
        }
        catch
        {
            if (!IsDisposed) ClearRows("Không tải được báo cáo");
            throw;
        }
    });

    // SortableBindingList thay đổi thứ tự ngay trong danh sách khi bấm tiêu đề cột.
    private RevenueReport Snapshot() =>
        new(Text, Sources.Selected == "" ? _period : $"{_period}   ·   {Sources.Selected}", _publisher, ((SortableBindingList<RevenueRow>)_grid.DataSource!).ToArray());

    private async Task ExportAsync(IReportBuilder builder, string format, string extension)
    {
        using var save = new SaveFileDialog
        {
            Filter = $"{format}|*.{extension}", DefaultExt = extension,
            FileName = $"BaoCaoDoanhThu{(_publisher ? "Publisher" : "")}_{DateTime.Now:yyyyMMdd}.{extension}"
        };
        if (save.ShowDialog(this) != DialogResult.OK) return;
        var report = Snapshot();
        _progress.Value = 0;
        _progress.Visible = true;
        var progress = new Progress<int>(value =>
        {
            if (!IsDisposed && _progress.Visible) _progress.Value = Math.Clamp(value, 0, 100);
        });
        await SaveReportAsync(builder, report, save.FileName, progress);
        if (!IsDisposed) MessageBox.Show(this, $"Đã xuất {report.Rows.Count:N0} dòng ra {format}.",
            Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    internal static async Task SaveReportAsync(IReportBuilder builder, RevenueReport report, string path, IProgress<int> progress)
    {
        // Ghi cùng thư mục để chỉ thay bản cũ khi tệp mới đã hoàn chỉnh.
        var temp = Path.Combine(Path.GetDirectoryName(path)!, $"{Guid.NewGuid():N}{Path.GetExtension(path)}");
        try
        {
            await builder.BuildAsync(report, temp, progress);
            File.Move(temp, path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new AppException("Không lưu được báo cáo. Hãy đóng tệp đang mở hoặc chọn thư mục khác.", ex);
        }
        finally
        {
            try { File.Delete(temp); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            { Serilog.Log.Warning(ex, "Không thể dọn tệp báo cáo tạm"); }
        }
    }

    private Task PreviewAsync()
    {
        using var document = RevenuePrint.Create(Snapshot());
        if (!document.PrinterSettings.IsValid)
            throw new AppException("Cần cài máy in hoặc Microsoft Print to PDF để xem trước bản in.");
        using var preview = new PrintPreviewDialog { Document = document, Width = 1040, Height = 720 };
        preview.ShowDialog(this);
        return Task.CompletedTask;
    }
}
