using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Forms.Main;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

internal sealed class DownloadsForm : Form
{
    private readonly DownloadQueue _queue;
    private readonly IGamePackageService _packages;
    private readonly ILibraryService _library;
    private readonly MainForm _shell;
    private readonly DataGridView _grid = new()
    {
        Dock = DockStyle.Fill, RowHeadersVisible = false, ReadOnly = true,
        AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
        MultiSelect = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, BorderStyle = BorderStyle.None
    };
    private readonly Label _title = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, UseMnemonic = false };
    private readonly Label _info = new() { Dock = DockStyle.Bottom, AutoEllipsis = true, UseMnemonic = false };
    private readonly FrostyButton _toggle = new(primary: true) { Dock = DockStyle.Right };
    private readonly FrostyButton _remove = new(secondary: true) { Text = "Hủy tải", Dock = DockStyle.Right };
    private readonly FrostyButton _open = new(secondary: true) { Text = "Mở thư viện", Dock = DockStyle.Right };
    private readonly ImageCache _images = new(8);
    private readonly PictureBox _cover = new() { Dock = DockStyle.Left, Visible = false };
    private readonly Dictionary<int, string?> _paths = [];
    private readonly Dictionary<DownloadJob, DataGridViewRow> _rows = [];
    private readonly HashSet<DownloadJob> _completed = [];
    private int _unreadable;
    private bool _scanning;
    private Label _count = null!;
    private DownloadJob? Selected => _grid.CurrentRow?.Tag as DownloadJob;

    internal DownloadsForm(DownloadQueue queue, MainForm shell, IGamePackageService packages, ILibraryService library)
    {
        _shell = shell;
        _queue = queue;
        _packages = packages;
        _library = library;
        Text = "Tải xuống";
        BackColor = FrostyTheme.Panel;
        AutoScaleMode = AutoScaleMode.None;
        Load += async (_, _) =>
        {
            BuildLayout();
            _queue.Changed += Changed;
            SyncRows();
            this.RegisterShortcut(Keys.F5, async () => await RefreshDownloadsAsync());
            await RefreshDownloadsAsync();
        };
        Disposed += (_, _) =>
        {
            _queue.Changed -= Changed;
            _images.Dispose();
            _cover.Image?.Dispose();
        };
    }

    private async Task RefreshDownloadsAsync()
    {
        if (_scanning || IsDisposed) return;
        _scanning = true;
        try
        {
            await this.RunSafeAsync(async () =>
            {
                var games = await _library.GetMyLibraryAsync();
                if (IsDisposed) return;
                _unreadable = 0;
                _paths.Clear();
                foreach (var game in games) _paths[game.GameId] = game.CoverImagePath;
                Details();
                foreach (var game in games)
                {
                    var before = _queue.Find(game.GameId);
                    if (before?.Busy == true) continue;
                    var attempt = before?.Completion;
                    PackageState state;
                    try { state = await _packages.GetStateAsync(game.GameId); }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        if (IsDisposed) return;
                        Serilog.Log.Warning(ex, "Không đọc được bộ cài game {GameId}", game.GameId);
                        _unreadable++;
                        continue;
                    }
                    if (IsDisposed) return;
                    // Không khôi phục dữ liệu cũ nếu người dùng vừa hủy hoặc tải lại.
                    if (before != _queue.Find(game.GameId) || before?.Completion != attempt) continue;
                    _queue.Restore(game.GameId, game.GameTitle, state);
                }
            });
        }
        finally
        {
            _scanning = false;
            if (!IsDisposed) Details();
        }
    }

    private void BuildLayout()
    {
        int Px(int n) => FrostyTheme.StorePixels(n, DeviceDpi);
        var fonts = FrostyTheme.StoreText(DeviceDpi);
        var bar = new BufferedPanel
        {
            Dock = DockStyle.Top, Height = Px(128), BackColor = FrostyTheme.DetailBackdrop, Padding = new Padding(Px(16), Px(12), Px(16), Px(10))
        };
        _cover.Width = Px(200);
        _cover.SizeMode = PictureBoxSizeMode.Zoom;
        _title.Padding = _info.Padding = new Padding(Px(14), 0, 0, 0);
        _title.Font = fonts.Section;
        _title.ForeColor = FrostyTheme.StoreWhite;
        _info.Font = fonts.Body;
        _info.ForeColor = FrostyTheme.Accent;
        _info.Height = Px(46);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Right, FlowDirection = FlowDirection.RightToLeft, Width = Px(435), WrapContents = false };
        foreach (var button in new[] { _toggle, _open, _remove })
        {
            button.Dock = DockStyle.None;
            button.Font = fonts.Body;
            button.Size = new Size(Px(135), Px(40));
            button.Margin = new Padding(Px(8), Px(2), 0, 0);
            actions.Controls.Add(button);
        }
        var description = new BufferedPanel { Dock = DockStyle.Fill, BackColor = bar.BackColor };
        description.Controls.AddRange([_title, _info]);
        actions.Padding = new Padding(0, Px(27), 0, 0);
        bar.Controls.AddRange([description, actions, _cover]);
        _toggle.Click += async (_, _) =>
        {
            if (Selected is not { } job) return;
            if (job.Busy) _queue.Pause(job);
            else await _queue.StartAsync(job.GameId, job.Title, job.Package, _packages, job.Automatic);
        };
        _remove.Click += async (_, _) =>
        {
            if (Selected is not { } job || job.Busy) return;
            if (MessageBox.Show(this, $"Bỏ phần tải dở của {job.Title}? Bản đang cài vẫn được giữ.",
                "Hủy tải", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            await this.RunSafeAsync(() => _queue.DiscardAsync(job, _packages));
        };
        _open.Click += (_, _) => _shell.OpenLibraryPage(Selected?.GameId ?? 0);
        _grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) _open.PerformClick(); };
        Controls.AddRange([_grid, bar]);
        _count = WorkspaceStyle.Heading(this, Text, WorkspaceStyle.AdminWidth);
        WorkspaceStyle.Grid(_grid, "Chọn một game trong Thư viện rồi bấm Tải về hoặc Cài đặt.");
        _grid.RowTemplate.Height = Px(58);
        foreach (var (name, weight) in new[] { ("Trò chơi", 32), ("Phiên bản", 14), ("Dung lượng", 15), ("Tiến độ", 20), ("Trạng thái", 19) })
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = name, FillWeight = weight, SortMode = DataGridViewColumnSortMode.NotSortable });
        _grid.CellPainting += (_, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex != 3 || e.Graphics == null || _grid.Rows[e.RowIndex].Tag is not DownloadJob job) return;
            e.PaintBackground(e.ClipBounds, true);
            var bounds = e.CellBounds;
            var track = new Rectangle(bounds.Left + Px(10), bounds.Top + (bounds.Height - Px(8)) / 2,
                Math.Max(1, bounds.Width - Px(78)), Px(8));
            using var background = new SolidBrush(FrostyTheme.StoreDivider);
            using var fill = new SolidBrush(job.Phase == DownloadPhase.Complete && job.Updated == null ? FrostyTheme.Lime : FrostyTheme.Accent);
            e.Graphics.FillRectangle(background, track);
            e.Graphics.FillRectangle(fill, track.Left, track.Top, track.Width * job.Percent / 100, track.Height);
            TextRenderer.DrawText(e.Graphics, $"{job.Percent}%", fonts.Body,
                new Rectangle(track.Right, bounds.Top, Px(64), bounds.Height), FrostyTheme.StoreWhite,
                TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
            e.Handled = true;
        };
        _grid.CurrentCellChanged += (_, _) => Details();
    }

    private void Changed(DownloadJob job)
    {
        if (IsDisposed || Disposing) return;
        if (!_rows.TryGetValue(job, out var row) && _queue.Jobs.Count == _rows.Count + 1 && _queue.Jobs[^1] == job)
        {
            AddRow(job);
        }
        else if (row == null || _queue.Jobs.Count != _rows.Count || _queue.Jobs[row.Index] != job)
        {
            // Hủy hoặc xếp lại thứ tự hàng đợi.
            SyncRows();
            return;
        }
        else
        {
            if (job.Phase == DownloadPhase.Complete) _completed.Add(job);
            else _completed.Remove(job);
            if (!Equals(row.Cells[4].Value, job.Status)) row.Cells[4].Value = job.Status;
            _grid.InvalidateCell(row.Cells[3]);
        }
        Details();
    }

    private void SyncRows()
    {
        int? selectedId = Selected?.GameId;
        _rows.Clear();
        _completed.Clear();
        _grid.Rows.Clear();
        foreach (var job in _queue.Jobs)
        {
            AddRow(job);
            if (selectedId == job.GameId) _grid.CurrentCell = _rows[job].Cells[0];
        }
        Details();
    }

    private void AddRow(DownloadJob job)
    {
        int index = _grid.Rows.Add(job.Title, job.Package.Version, PackageDisplay.Size(job.Package.Bytes), "", job.Status);
        var row = _grid.Rows[index];
        row.Tag = job;
        _rows.Add(job, row);
        if (job.Phase == DownloadPhase.Complete) _completed.Add(job);
        if (_grid.CurrentCell == null) _grid.CurrentCell = row.Cells[0];
    }

    private void Details()
    {
        if (IsDisposed || Disposing) return;
        var job = Selected;
        _count.Text = $"{_completed.Count}/{_queue.Jobs.Count} đã tải xong" +
            (_unreadable > 0 ? $"   •   {_unreadable} game chưa kiểm tra được (F5 để thử lại)" : "");
        string? path = job != null ? _paths.GetValueOrDefault(job.GameId) : null;
        if (!Equals(_cover.Tag, path))
        {
            _cover.Tag = path;
            _cover.Image?.Dispose();
            _cover.Image = null;
            _cover.Visible = !string.IsNullOrEmpty(path);
            _ = _images.LoadIntoAsync(_cover, path);
        }
        _title.Text = job?.Title ?? "Chưa có lượt tải";
        _info.Text = job == null ? "Bạn có thể chuyển trang trong khi tải." :
            job.Error ?? $"{job.Status}   •   {job.Percent}%   •   {(job.Rate.Length > 0 ? job.Rate : job.Package.FileName)}" +
            (job.Phase == DownloadPhase.Complete && job.Updated == null ? "   •   Mở Thư viện để cài đặt hoặc cập nhật." : "");
        _toggle.Visible = job != null && job.Phase != DownloadPhase.Complete;
        _toggle.Enabled = job != null && (!job.Busy || job.CanPause);
        _toggle.Text = job?.Busy == true ? (job.CanPause ? "Tạm dừng" : job.Status) :
            job?.Phase == DownloadPhase.Failed ? "Thử lại" : "Tiếp tục";
        _remove.Visible = job?.Phase is DownloadPhase.Paused or DownloadPhase.Failed;
    }
}
