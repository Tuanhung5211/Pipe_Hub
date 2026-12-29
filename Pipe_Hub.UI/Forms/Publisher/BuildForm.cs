using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.BLL.Security;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Forms.Base;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Publisher;

public class BuildForm : BaseCrudForm
{
    private readonly IBuildService _buildService;
    private readonly IGameService _gameService;
    private readonly CurrentUserContext _currentUser;
    private readonly ToolStripComboBox _games = new() { DropDownStyle = ComboBoxStyle.DropDownList, AutoSize = false };
    private readonly ToolStripButton _createGame = new("Thêm game");
    private readonly Label _status = new() { Dock = DockStyle.Fill, UseMnemonic = false, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
    private readonly Label _caption = new() { Dock = DockStyle.Top, UseMnemonic = false, AutoEllipsis = true };
    private readonly TextBox _preview = new()
    {
        Dock = DockStyle.Fill, ReadOnly = true, Multiline = true, BorderStyle = BorderStyle.None,
        ScrollBars = ScrollBars.Vertical, AccessibleName = "Ghi chú phát hành"
    };
    private readonly FrostyButton _schedule = new(secondary: true) { Dock = DockStyle.Right, Text = "Hẹn giờ" };
    private readonly FrostyButton _publish = new(primary: true, buy: true) { Dock = DockStyle.Right, Text = "Phát hành" };
    private IReadOnlyList<BuildDto> _allBuilds = [];
    private bool _loading, _saving;
    private GameDto? Game => _games.ComboBox.SelectedItem as GameDto;
    private BuildDto? Selected => _grid.CurrentRow?.Tag as BuildDto;

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal int InitialGameId { get; set; }

    public BuildForm(IBuildService buildService, IGameService gameService, CurrentUserContext currentUser)
    {
        _buildService = buildService;
        _gameService = gameService;
        _currentUser = currentUser;
        Text = "Phát hành game";
        _btnAdd.Text = "Tạo bản nháp";
        _games.ComboBox.DisplayMember = nameof(GameDto.Title);
        _games.ComboBox.ValueMember = nameof(GameDto.Id);
        _games.ComboBox.SelectedIndexChanged += async (_, _) =>
        {
            if (_loading || _saving) return;
            _txtSearch.Clear();
            await LoadAsync(false);
        };
        _toolStrip.InsertBefore(_btnAdd, _games);
        _toolStrip.InsertBefore(_btnRefresh, _createGame);
        _createGame.Click += async (_, _) =>
        {
            using var dialog = new GameEditForm(_gameService);
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                _txtSearch.Clear();
                InitialGameId = dialog.SavedGameId ?? 0;
                await LoadAsync(true);
            }
        };

        var row = new BufferedPanel { Dock = DockStyle.Top, BackColor = FrostyTheme.PanelSoft };
        row.Controls.AddRange([_status, _schedule, _publish]);
        _schedule.Click += async (_, _) =>
        {
            if (Selected is not { } build || _saving || _loading) return;
            DateTime? utc = null;
            if (build.ScheduledAt == null)
            {
                using var time = new FrostyDatePicker
                {
                    Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy   HH:mm",
                    Value = DateTime.Now.AddHours(1)
                };
                if (!Shared.DecisionDialog.Show(this, "Hẹn giờ phát hành", $"{build.GameTitle}   •   {build.Version}",
                    "Theo giờ máy này. Nếu đóng Pipe Hub, lịch chạy khi mở lại.", time, "Đặt lịch")) return;
                utc = time.Value.Date.AddHours(time.Value.Hour).AddMinutes(time.Value.Minute).ToUniversalTime();
            }
            else if (!Confirm($"Hủy lịch phát hành {build.GameTitle} {build.Version}?")) return;
            await SaveAsync(() => _buildService.ScheduleAsync(build.Id, build.UpdatedAt, utc));
        };
        var notes = new BufferedPanel { Dock = DockStyle.Bottom, BackColor = FrostyTheme.DetailBackdrop };
        notes.Controls.AddRange([_preview, _caption]);
        Controls.AddRange([row, notes]);
        Controls.SetChildIndex(row, 1);
        Controls.SetChildIndex(notes, 1);
        _publish.Click += async (_, _) => await PublishAsync();
        _grid.SelectionChanged += (_, _) => UpdateActions();
        _grid.CurrentCellChanged += (_, _) => UpdateActions();
        Load += async (_, _) =>
        {
            int Px(int n) => FrostyTheme.StorePixels(n, DeviceDpi);
            var fonts = FrostyTheme.StoreText(DeviceDpi);
            WorkspaceStyle.Table(this, Text, _toolStrip, _grid, "phiên bản", "Tìm bản, tệp, trạng thái",
                "Không có phiên bản để hiển thị.", WorkspaceStyle.AdminWidth);
            _games.Width = Px(235);
            _games.ComboBox.AccessibleName = "Game cần phát hành";
            _games.Overflow = _txtSearch.Overflow = ToolStripItemOverflow.Never;
            _grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.DisplayedCellsExceptHeaders;
            _grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            _grid.DefaultCellStyle.Padding = new Padding(Px(8), Px(8), Px(8), Px(8));
            _games.DropDownWidth = Px(350);
            row.Height = Px(66);
            row.Padding = new Padding(Px(16), Px(12), Px(14), Px(12));
            notes.Padding = new Padding(Px(16));
            void FitNotes() => notes.Height = Math.Clamp(ClientSize.Height / 3, Px(142), Px(210));
            ClientSizeChanged += (_, _) => FitNotes();
            FitNotes();
            _publish.Width = Px(174);
            _schedule.Width = Px(122);
            _schedule.Font = fonts.Nav;
            _caption.Height = Px(32);
            _caption.Font = _publish.Font = fonts.Nav;
            _status.Font = _preview.Font = fonts.Body;
            _status.ForeColor = _preview.ForeColor = FrostyTheme.Text;
            _caption.ForeColor = FrostyTheme.Accent;
            _preview.BackColor = notes.BackColor;
            DarkScrollPanel.ApplyDarkScrollTheme(_preview);
            foreach (var (name, weight) in new[] { ("Phiên bản", 13), ("Kênh", 10), ("Trạng thái", 16),
                ("Ngày tạo", 17), ("Hẹn / Phát hành", 17), ("Bộ cài", 27) })
                _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = name, FillWeight = weight });
            UpdateActions();
            await OnRefreshClickedAsync();
        };
    }

    private static bool Released(BuildDto? build) => build is { Channel: "Stable", ReleasedAt: not null };

    private void UpdateActions()
    {
        if (IsDisposed || Disposing) return;
        var game = Game;
        var build = Selected;
        bool submit = game?.Status is "Draft" or "Rejected";
        string? reason = game == null ? "Thêm game để bắt đầu." :
            game.Status == "Pending" ? "Đang chờ Admin duyệt game. Bạn vẫn có thể chuẩn bị bản nháp." :
            submit ? "Gửi game cho Admin duyệt trước khi công bố phiên bản." :
            game.Status != "Approved" ? "Game chưa được duyệt." :
            build == null && _allBuilds.Count > 0 ? "Không có bản phù hợp. Hãy đổi từ khóa tìm kiếm." :
            build == null ? "Tạo bản nháp để phát hành." :
            Released(build) ? "Đã công bố. Tạo bản nháp mới để cập nhật." :
            build.ScheduledAt != null ? $"Đã hẹn giờ {build.ScheduledAt.Value.ToLocalTime():dd/MM/yyyy HH:mm}" :
            build.PendingReview ? "Bộ cài đang chờ Admin duyệt." :
            build.Channel == "Beta" ? "Beta chỉ dùng nội bộ. Chọn Sửa để chuyển sang Stable." :
            string.IsNullOrWhiteSpace(build.PatchNotes) ? "Bổ sung ghi chú trước khi phát hành." : null;
        _publish.Enabled = !_loading && !_saving && (submit || reason == null);
        bool review = build is { PackageHash: not null, ApprovedAt: null };
        _publish.Text = submit ? "Gửi duyệt game" : build?.PendingReview == true ? "Đang chờ duyệt" :
            Released(build) ? "Đã phát hành" : review ? "Gửi duyệt bộ cài" :
            build is { PackageHash: null, Channel: "Stable" } ? "Đăng ghi chú" : "Phát hành";
        _schedule.Visible = build?.ScheduledAt != null || (!review && reason == null);
        _schedule.Text = build?.ScheduledAt != null ? "Hủy lịch" : "Hẹn giờ";
        _schedule.Enabled = !_loading && !_saving;
        if (reason == null && review) reason = "Gửi bộ cài Stable cho Admin kiểm duyệt.";
        _btnAdd.Enabled = game != null;
        _btnDelete.Enabled = _btnEdit.Enabled = build is { PendingReview: false, ScheduledAt: null } && !Released(build);
        _status.Text = game == null ? reason :
            $"{GameManagementForm.Status(game)}    ·    {reason ?? (build?.PackageHash == null ? "Chỉ đăng ghi chú. Bộ cài hiện tại không thay đổi." : "Sẵn sàng phát hành.")}";
        _caption.Text = build == null ? game?.Title ?? "THÔNG TIN PHÁT HÀNH" :
            $"{build.GameTitle}    /    {build.Version}    /    {build.Channel}    ·    {State(build)}";
        if (game is { Price: > 0, AvailableKeys: int keys })
            _caption.Text += $"    ·    {keys:N0} mã tùy chọn";
        if (build != null)
            _preview.Text = PackageDisplay.Details(build, game?.ReviewFeedback);
        else if (_allBuilds.Count > 0)
        {
            var feedback = string.IsNullOrWhiteSpace(game?.ReviewFeedback) ? "" : $"Phản hồi về game   ·   {game.ReviewFeedback}\r\n";
            _preview.Text = feedback + "Xóa từ khóa để xem lại toàn bộ phiên bản.";
        }
        else
            _preview.Text = game?.ReviewFeedback ?? (game == null ? "Chọn Thêm game để tạo trang sản phẩm." :
                "Chọn Tạo bản nháp để nhập phiên bản và ghi chú. Muốn người chơi tải game, hãy đính kèm bộ cài Stable và gửi duyệt.");
    }

    private static string State(BuildDto build) => Released(build) ? "Đã phát hành" :
        build.Channel == "Beta" ? "Thử nghiệm" : build.ScheduledAt.HasValue ? "Đã hẹn giờ" :
        build.PendingReview ? "Chờ duyệt" : build.Rejection != null ? "Cần sửa" :
        build.ApprovedAt.HasValue ? "Đã duyệt" : "Bản nháp";

    protected override async void OnAddClicked() => await EditAsync(null);

    protected override async void OnEditClicked()
    {
        if (_btnEdit.Enabled && Selected is { } build && !Released(build)) await EditAsync(build);
    }

    private async Task EditAsync(BuildDto? build)
    {
        if (Game is not { } game || _saving || _loading) return;
        using var dialog = new BuildEditForm(_buildService, game.Id, build, game.Title);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        _txtSearch.Clear();
        await LoadAsync(true, dialog.SavedId);
    }

    protected override async void OnDeleteClicked()
    {
        if (Selected is not { } build || Released(build) || _saving || _loading) return;
        if (!Confirm($"Xóa bản nháp {build.Version} của {build.GameTitle}?")) return;
        await SaveAsync(() => _buildService.DeleteBuildAsync(build.Id));
    }

    private bool Confirm(string text) => MessageBox.Show(this, text, Text, MessageBoxButtons.YesNo,
        MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;

    private async Task PublishAsync()
    {
        if (_loading || _saving || Game is not { } game || !_publish.Enabled) return;
        if (game.Status is "Draft" or "Rejected")
        {
            if (Confirm($"Gửi {game.Title} cho Admin duyệt? Các phiên bản vẫn là bản nháp."))
                await SaveAsync(() => _gameService.SubmitForApprovalAsync(game.Id));
            return;
        }
        if (Selected is not { } build) return;
        if (build.PackageHash != null && build.ApprovedAt == null)
        {
            if (Confirm($"Gửi {build.PackageName} của {game.Title} {build.Version} cho Admin duyệt?"))
                await SaveAsync(() => _buildService.SubmitPackageAsync(build.Id, build.UpdatedAt));
            return;
        }
        string file = build.PackageHash != null
            ? $"Người sở hữu game sẽ tải được {PackageDisplay.FileSummary(build)}."
            : "Chỉ đăng ghi chú. Bộ cài hiện tại sẽ được giữ nguyên.";
        if (!Confirm($"Phát hành {game.Title} phiên bản {build.Version}?\n{file}\n\nGhi chú sẽ hiển thị trên cửa hàng và người sở hữu hoặc yêu thích game sẽ nhận thông báo. Bản đã phát hành không thể sửa hoặc xóa.")) return;
        await SaveAsync(() => _buildService.PublishAsync(build.Id, build.UpdatedAt));
    }

    private async Task SaveAsync(Func<Task<Pipe_Hub.BLL.Common.Result>> action)
    {
        _saving = true;
        _toolStrip.Enabled = _schedule.Enabled = _publish.Enabled = _grid.Enabled = false;
        try
        {
            await this.RunSafeAsync(async () =>
            {
                var result = await action();
                if (!IsDisposed && !result.IsSuccess) MessageBox.Show(this, result.ErrorMessage, Text);
            });
        }
        finally { _saving = false; }
        if (!IsDisposed) await OnRefreshClickedAsync();
    }

    protected override Task OnRefreshClickedAsync() => LoadAsync(true, Selected?.Id);

    private async Task LoadAsync(bool refreshGames, int? selectedId = null)
    {
        if (_loading || _saving || _currentUser.UserId is not int userId) return;
        _loading = true;
        _toolStrip.Enabled = _schedule.Enabled = _publish.Enabled = _grid.Enabled = false;
        try
        {
            await this.RunSafeAsync(async () =>
            {
                _allBuilds = [];
                _grid.Rows.Clear();
                if (refreshGames)
                {
                    var id = InitialGameId > 0 ? InitialGameId : Game?.Id;
                    InitialGameId = 0;
                    var games = await _gameService.GetByPublisherAsync(userId);
                    if (IsDisposed) return;
                    _games.ComboBox.DataSource = games.ToList();
                    if (id.HasValue && games.Any(g => g.Id == id)) _games.ComboBox.SelectedValue = id.Value;
                }
                if (Game is { } game) _allBuilds = await _buildService.GetBuildsByGameAsync(game.Id);
                if (!IsDisposed) Bind(selectedId);
            });
        }
        finally
        {
            _loading = false;
            if (!IsDisposed)
            {
                _toolStrip.Enabled = _grid.Enabled = true;
                UpdateActions();
            }
        }
    }

    protected override void OnSearchChanged(string keyword) => Bind(Selected?.Id);

    private void Bind(int? selectedId)
    {
        var term = StoreSearch.Normalize(_txtSearch.Text);
        static DateTime Local(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime();
        _grid.Rows.Clear();
        foreach (var build in _allBuilds)
        {
            var status = State(build);
            if (term.Length > 0 && !StoreSearch.Normalize(
                $"{build.Version} {build.Channel} {status} {build.PackageName} {build.PatchNotes} {build.Rejection}").Contains(term)) continue;
            var index = _grid.Rows.Add(build.Version, build.Channel, status, Local(build.CreatedAt),
                (build.ScheduledAt ?? build.ReleasedAt) is DateTime date ? Local(date) : DBNull.Value,
                build.PackageHash == null ? "Chỉ ghi chú" : PackageDisplay.FileSummary(build));
            var row = _grid.Rows[index];
            row.Tag = build;
            row.Cells[5].ToolTipText = build.PackageName ?? "Không thay đổi bộ cài của người chơi";
            row.Cells[2].Style.ForeColor = row.Cells[2].Style.SelectionForeColor =
                build.Rejection != null ? FrostyTheme.InputError : Released(build) ? FrostyTheme.Lime : FrostyTheme.Accent;
            row.Cells[4].Style.NullValue = "—";
            row.Cells[3].Style.Format = row.Cells[4].Style.Format = "dd/MM/yyyy HH:mm";
            if (build.Id == selectedId) _grid.CurrentCell = row.Cells[0];
        }
        UpdateActions();
    }
}
