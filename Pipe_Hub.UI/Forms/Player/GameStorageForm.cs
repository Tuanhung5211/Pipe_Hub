using System.Diagnostics;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

internal sealed class GameStorageForm : Form
{
    private readonly int _gameId;
    private readonly IGamePackageService _service;
    private readonly Label _path = new(), _usage = new(), _summary = new(), _message = new();
    private readonly CheckBox _automatic = new();
    private readonly Button _repair, _clean, _remove;
    private GameStorage? _state;
    private bool _busy;

    internal GameStorageForm(int gameId, string title, IGamePackageService service)
    {
        _gameId = gameId;
        _service = service;
        Text = "Quản lý cài đặt";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(710, 438);
        BackColor = FrostyTheme.Panel;
        var fonts = FrostyTheme.StoreText(DeviceDpi);
        Font = fonts.Body;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(20),
            ColumnCount = 2, RowCount = 7, BackColor = FrostyTheme.Panel };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
        foreach (var h in new[] { 54, 66, 44, 56, 56, 56, 0 })
            layout.RowStyles.Add(h == 0 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.Absolute, h));
        void Line(Label label, string text, int row, bool full = false)
        {
            label.Text = text;
            label.Dock = DockStyle.Fill;
            label.UseMnemonic = false;
            label.AutoEllipsis = true;
            label.TextAlign = ContentAlignment.MiddleLeft;
            label.ForeColor = FrostyTheme.Text;
            label.Padding = new Padding(10, 0, 8, 0);
            label.BackColor = FrostyTheme.DetailBackdrop;
            layout.Controls.Add(label, 0, row);
            if (full) layout.SetColumnSpan(label, 2);
        }
        Button ActionButton(string text, int row, Func<Task> action)
        {
            var button = new FrostyButton(secondary: true) { Text = text, Dock = DockStyle.Fill, Margin = new Padding(6, 8, 2, 8) };
            layout.Controls.Add(button, 1, row);
            button.Click += async (_, _) => await RunAsync(action);
            return button;
        }
        Line(new Label { Font = fonts.DetailTitle }, title, 0, true);
        Line(_path, "Thư mục cho lần cài tiếp theo", 1);
        ActionButton("Chọn thư mục", 1, ChooseAsync);
        _automatic.Text = "Tự động cập nhật game này";
        _automatic.ForeColor = FrostyTheme.Text;
        _automatic.Dock = DockStyle.Fill;
        _automatic.Padding = new Padding(10, 0, 0, 0);
        layout.Controls.Add(_automatic, 0, 2);
        layout.SetColumnSpan(_automatic, 2);
        _automatic.Click += async (_, _) => await RunAsync(async () =>
            await _service.ConfigureAsync(gameId, new(_state!.Directory, _automatic.Checked)));
        Line(_summary, "", 3);
        _repair = ActionButton("Kiểm tra và sửa", 3, async () =>
        {
            int count = await _service.RepairAsync(gameId, default);
            _message.Text = count == 0 ? "Các tệp khớp với bản phát hành." : $"Đã sửa {count} tệp. Các tệp bị thay đổi được giữ lại dưới dạng bản sao.";
        });
        Line(_usage, "", 4);
        _clean = ActionButton("Dọn bộ cài", 4, async () =>
        {
            if (Confirm("Xóa bộ cài đã tải của game này? Bạn vẫn giữ bản đang chơi.")) await _service.CleanCacheAsync(gameId);
        });
        Line(new Label(), "Giữ lại dữ liệu cá nhân và tệp đã thay đổi khi gỡ game ZIP.", 5);
        _remove = ActionButton("Gỡ cài đặt", 5, async () =>
        {
            if (_state is { Managed: false, Installed: { } game } && File.Exists(game.Executable))
            {
                Process.Start(new ProcessStartInfo("ms-settings:appsfeatures") { UseShellExecute = true })?.Dispose();
                _message.Text = "Gỡ game trong Windows rồi mở lại trang này để xóa liên kết.";
                return;
            }
            if (!Confirm($"Gỡ các bản đã cài của {title} trên máy này? Quyền sở hữu game được giữ nguyên.")) return;
            await _service.UninstallAsync(gameId);
            _message.Text = "Đã gỡ game khỏi máy. Có thể cài lại từ Thư viện.";
        });
        Line(_message, "Chọn thư mục trước khi cài ZIP. Bộ cài EXE/MSI dùng tùy chọn của Windows.", 6, true);
        _message.ForeColor = FrostyTheme.Accent;
        Controls.Add(layout);
        Load += async (_, _) => await RunAsync(() => Task.CompletedTask);
        FormClosing += (_, e) => { if (_busy) e.Cancel = true; };
    }

    private bool Confirm(string text) => MessageBox.Show(this, text, Text, MessageBoxButtons.YesNo,
        MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;

    private async Task ChooseAsync()
    {
        using var dialog = new FolderBrowserDialog { Description = "Chọn ổ đĩa hoặc thư mục cho lần cài ZIP tiếp theo",
            UseDescriptionForTitle = true, SelectedPath = _state!.Directory };
        if (dialog.ShowDialog(this) == DialogResult.OK)
            await _service.ConfigureAsync(_gameId, new(dialog.SelectedPath, _state.Automatic));
    }

    private async Task RunAsync(Func<Task> action)
    {
        if (_busy) return;
        _busy = true;
        Controls[0].Enabled = false;
        UseWaitCursor = true;
        try
        {
            await this.RunSafeAsync(action);
            await this.RunSafeAsync(async () =>
            {
                _state = await _service.StorageAsync(_gameId);
                _path.Text = $"Ổ đĩa còn trống   {_state.Free / 1073741824d:N1} GiB\n{_state.Directory}";
                _automatic.Checked = _state.Automatic;
                _automatic.Enabled = _state.Managed;
                _summary.Text = _state.Installed == null ? "Chưa cài đặt" :
                    $"Phiên bản {_state.Installed.Version}    •    " + (_state.Managed ? $"Tệp game ZIP   {PackageDisplay.Size(_state.InstalledBytes)}" : "Windows quản lý");
                _usage.Text = _state.CachedBytes > 0 ? $"Bộ cài đã tải    •    {PackageDisplay.Size(_state.CachedBytes)}" : "Không có bộ cài đã tải";
                _repair.Enabled = _state.Managed;
                _remove.Enabled = _state.Installed != null || _state.InstalledBytes > 0;
                _remove.Text = _state.Managed || _state.Installed == null ? "Gỡ cài đặt" :
                    File.Exists(_state.Installed.Executable) ? "Gỡ qua Windows" : "Xóa liên kết";
                _clean.Enabled = _state.CachedBytes > 0;
            });
        }
        finally { _busy = false; Controls[0].Enabled = _state != null; UseWaitCursor = false; }
    }
}
