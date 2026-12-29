using System.Diagnostics;
using Pipe_Hub.BLL.Common;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

public partial class LibraryForm
{
    private readonly IGamePackageService _packages;
    private PackageState? _packageState;
    private bool _packageReadFailed;
    private CancellationTokenSource? _transfer;
    private readonly Label _packageTitle = new() { Dock = DockStyle.Fill, AutoEllipsis = true, UseMnemonic = false };
    private readonly Label _packageInfo = new() { Dock = DockStyle.Fill, AutoEllipsis = true, UseMnemonic = false };
    private readonly FrostyButton _manage = new(secondary: true) { Dock = DockStyle.Right, Width = 152, Text = "Quản lý cài đặt" };
    private readonly FrostyButton _folder = new(secondary: true) { Dock = DockStyle.Fill, Text = "Mở thư mục" };
    private readonly FrostyButton _download = new(secondary: true) { Dock = DockStyle.Fill };
    private readonly FrostyButton _install = new(primary: true) { Dock = DockStyle.Fill };
    private readonly BufferedPanel _meter = new() { Dock = DockStyle.Bottom, BackColor = FrostyTheme.StoreDivider };
    private int _percent;
    private string _operation = "";

    private async void GameFinished()
    {
        if (!IsDisposed && !Disposing) await OnRefreshClickedAsync();
    }

    private Control BuildPackageBar()
    {
        var fonts = FrostyTheme.StoreText(DeviceDpi);
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Top, ColumnCount = 4, RowCount = 2, Height = Px(78),
            BackColor = FrostyTheme.DetailBackdrop, Padding = new Padding(Px(12), Px(10), Px(10), Px(10))
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Px(132)));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Px(132)));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Px(132)));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        _packageTitle.Font = fonts.Nav;
        _packageTitle.ForeColor = FrostyTheme.Accent;
        _packageInfo.Font = fonts.Body;
        _packageInfo.ForeColor = FrostyTheme.Text;
        _packageTitle.TextAlign = _packageInfo.TextAlign = ContentAlignment.MiddleLeft;
        panel.Controls.Add(_packageTitle, 0, 0);
        panel.Controls.Add(_packageInfo, 0, 1);
        panel.Controls.Add(_folder, 1, 0);
        panel.Controls.Add(_install, 2, 0);
        panel.Controls.Add(_download, 3, 0);
        foreach (var button in new[] { _folder, _download, _install })
        {
            button.Margin = new Padding(Px(4), Px(8), Px(4), Px(8));
            button.Font = fonts.Body;
            panel.SetRowSpan(button, 2);
        }
        _download.Click += async (_, _) =>
        {
            if (_selected != null && _session.Downloads.Find(_selected.GameId) is { Busy: true } job)
                _session.Downloads.Pause(job);
            else if (_transfer != null) _transfer.Cancel();
            else await TransferAsync(false);
        };
        _install.Click += async (_, _) =>
        {
            if (_packageState?.Current == true) await TransferAsync(true);
            else await OnPlayToggleClickedAsync(useInstalled: true);
        };
        _folder.Click += async (_, _) => await this.RunSafeAsync(async () =>
        {
            if (_selected is not { } item) return;
            var folder = await _packages.GetFolderAsync(item.GameId);
            if (!IsDisposed && item.GameId == _selected?.GameId)
                Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true })?.Dispose();
        });
        _meter.Height = Px(4);
        _meter.Paint += (_, e) =>
        {
            using var brush = new SolidBrush(FrostyTheme.Accent);
            e.Graphics.FillRectangle(brush, 0, 0, _meter.Width * _percent / 100, _meter.Height);
        };
        var host = new BufferedPanel { Dock = DockStyle.Top, Height = panel.Height + _meter.Height };
        host.Controls.AddRange([panel, _meter]);
        return host;
    }

    private void DownloadChanged(DownloadJob job)
    {
        if (IsDisposed || Disposing || _selected?.GameId != job.GameId) return;
        if (_session.Downloads.Find(job.GameId) != job)
        {
            // Restore can remove a completed job after a cleanup or a new release.
            // Its old install snapshot must not replace the freshly loaded state.
            if (_packageState?.Available == job.Package) _packageState = _packageState with { ResumeBytes = 0 };
        }
        else if (job.Updated != null) _packageState = job.Updated;
        else if (job.Phase == DownloadPhase.Complete && _packageState?.Available == job.Package)
            _packageState = _packageState with { Downloaded = true, ResumeBytes = 0 };
        RefreshGameActions();
        _meter.Invalidate();
    }

    private async Task LoadPackageAsync(int gameId, int version)
    {
        if (_selected is not { } item || item.GameId != gameId) return;
        bool Stale() => IsDisposed || Disposing || version != _selectionVersion || _selected?.GameId != gameId;
        PackageState state;
        try { state = await _packages.GetStateAsync(gameId); }
        catch (Exception ex)
        {
            if (Stale()) return;
            Serilog.Log.Warning(ex, "Không kiểm tra được phiên bản game {GameId}", gameId);
            _packageState = null;
            _packageReadFailed = true;
            RefreshGameActions();
            return;
        }
        if (Stale()) return;
        _packageReadFailed = false;
        _packageState = state;
        _session.Downloads.Restore(gameId, item.GameTitle, state);
        RefreshGameActions();
    }

    private void RenderPackage(bool active)
    {
        var state = _packageState;
        var package = state?.Available;
        var local = state?.Installed;
        var job = _selected == null ? null : _session.Downloads.Find(_selected.GameId);
        bool downloading = job?.Busy == true;
        bool busy = _transfer != null || downloading;
        bool paused = job?.Phase == DownloadPhase.Paused;
        bool failed = job?.Phase == DownloadPhase.Failed;
        if (downloading || paused || failed) _percent = job!.Percent;
        _manage.Enabled = !active && !busy && !_updating && state != null;
        _meter.Visible = busy || paused;
        _download.Visible = busy || package != null;
        if (_transfer == null || downloading) _download.Enabled = !downloading || job?.CanPause == true;
        _download.Text = downloading ? (job!.CanPause ? "Tạm dừng" : job.Status) : busy ? "Hủy" : paused ? "Tiếp tục" :
            failed ? "Thử lại" : state?.Downloaded == true ? "Tải lại" : "Tải về";
        bool showFolder = !busy && (local != null || state?.Downloaded == true);
        bool showInstall = !busy && package != null && local != null;
        _folder.Visible = showFolder;
        _install.Visible = showInstall;
        _install.Text = state?.Current == true ? "Cài lại" : "Chơi bản cũ";
        _install.Enabled = !active && !_updating;
        if (_folder.Parent is TableLayoutPanel bar)
        {
            bar.ColumnStyles[1].Width = showFolder ? Px(132) : 0;
            bar.ColumnStyles[2].Width = showInstall ? Px(132) : 0;
        }
        _btnPlay.Enabled = !busy && !_updating && (active || state != null);
        if (_packageReadFailed && !busy)
        {
            _btnPlay.Text = active ? "■  DỪNG" : "LỖI";
            _packageTitle.Text = "Không kiểm tra được phiên bản";
            _packageInfo.Text = "Chọn lại game hoặc nhấn F5 để thử lại.";
            return;
        }
        _btnPlay.Text = active ? "■  DỪNG" : busy || state == null ? "…" :
            package != null && !state.Current ? local == null ? "CÀI ĐẶT" : "CẬP NHẬT" : "▶  CHƠI";
        _packageTitle.Text = downloading || (!busy && (paused || failed)) ? $"{job!.Status}    {job.Percent}%    •    {job.Package.Version}" :
            busy ? $"{_operation}    {_percent}%" :
            state == null ? "Đang kiểm tra phiên bản…" :
            package == null ? local == null ? "Chưa có bộ cài" : $"Đã cài  •  {local.Version}" :
            state.Current ? $"Đã cập nhật  •  {package.Version}" :
            local == null ? $"Phiên bản {package.Version}" : $"Có bản cập nhật  •  {local.Version}   →   {package.Version}";
        _packageInfo.Text = failed && !busy ? job!.Error :
            (downloading || paused) && package != null ? (job!.Rate.Length > 0 ? job.Rate : $"{PackageDisplay.Size(package.Bytes)}    •    Ctrl+J để quản lý tải xuống") :
            package == null ? local == null
            ? "Nút Chơi chỉ ghi thời gian cho đến khi có bộ cài." : "Đang dùng bản trên máy" :
            $"{PackageDisplay.Size(package.Bytes)}    •    {(state!.Downloaded ? "Đã tải về" : "Có thể tải về")}    •    {package.FileName}";
    }

    private static Process StartProgram(string file) =>
        Process.Start(new ProcessStartInfo(file)
        {
            UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(file)!
        }) ?? throw new AppException("Windows không mở được chương trình.");

    private async Task TransferAsync(bool install)
    {
        if (_transfer != null || _selected is not { } item || _packageState is not { Available: { } package } state) return;
        if (_session.Downloads.Find(item.GameId)?.Busy == true) return;
        if (install && _session.GameId == item.GameId) return;
        if (install && MessageBox.Show(this,
            $"{item.GameTitle}  •  {package.Version}\n{item.PublisherName}\n{package.FileName}  •  {PackageDisplay.Size(package.Bytes)}\n\n" +
            (package.Portable ? "Pipe Hub sẽ giải nén game vào thư viện trên máy." :
                "Windows sẽ mở trình cài đặt. Sau khi cài xong, chọn tệp .exe dùng để chơi.") +
            "\nChỉ tiếp tục nếu bạn tin tưởng nhà phát hành.", "Xác nhận cài đặt",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;

        int version = _selectionVersion;
        using var cts = new CancellationTokenSource();
        _transfer = cts;
        var token = cts.Token;
        bool Valid() => !IsDisposed && _selectionVersion == version && _transfer == cts && !token.IsCancellationRequested;
        IProgress<int> Stage(string title)
        {
            _operation = title;
            _percent = 0;
            RefreshGameActions();
            _meter.Invalidate();
            return new Progress<int>(p =>
            {
                if (!Valid() || _operation != title) return;
                _percent = p;
                _meter.Invalidate();
                RefreshGameActions();
            });
        }
        try
        {
            await this.RunSafeAsync(async () =>
            {
                if (!install || !state.Downloaded)
                {
                    // Leaving Library detaches this view, but the signed-in queue keeps downloading.
                    var completed = await _session.Downloads.StartAsync(item.GameId, item.GameTitle, package, _packages)
                        .WaitAsync(token);
                    if (!completed) return;
                }
                token.ThrowIfCancellationRequested();
                if (!install) return;
                if (package.Portable)
                {
                    await _packages.InstallPortableAsync(item.GameId, package, Stage("Đang cài đặt"), token);
                    return;
                }
                Stage("Đang kiểm tra bộ cài");
                var file = await _packages.GetInstallerAsync(item.GameId, package, token);
                token.ThrowIfCancellationRequested();
                Stage("Chờ trình cài đặt Windows");
                _download.Enabled = false;
                using var installer = StartProgram(file);
                await installer.WaitForExitAsync(token);
                if (installer.ExitCode is not (0 or 3010 or 1641))
                    throw new AppException($"Trình cài đặt đã dừng với mã {installer.ExitCode}. Chưa ghi nhận bản mới.");
                if (!Valid()) return;
                using var picker = new OpenFileDialog
                {
                    Title = "Chọn tệp chạy của game đã cài", Filter = "Ứng dụng Windows|*.exe", CheckFileExists = true
                };
                if (picker.ShowDialog(this) == DialogResult.OK)
                    await _packages.RegisterInstalledAsync(item.GameId, package, picker.FileName);
            });
        }
        finally
        {
            _transfer = null;
            if (!IsDisposed)
            {
                _download.Enabled = true;
                RefreshGameActions();
                if (_selectionVersion == version)
                    await this.RunSafeAsync(() => LoadPackageAsync(item.GameId, version));
            }
        }
    }
}
