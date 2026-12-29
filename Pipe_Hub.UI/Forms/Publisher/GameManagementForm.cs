using LiveChartsCore.Measure;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using LiveChartsCore.SkiaSharpView.WinForms;
using SkiaSharp;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.BLL.Security;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Forms.Base;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Publisher;

/// <summary>
/// Form quản lý game của Publisher — kế thừa BaseCrudForm.
/// Ngoài Thêm/Sửa/Xóa còn có nút "Gửi duyệt" (Draft/Rejected → Pending).
/// </summary>
public partial class GameManagementForm : BaseCrudForm
{
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal int InitialGameId { get; set; }
    private readonly ToolStripButton _outOfStock = new("Chưa có mã") { CheckOnClick = true, ToolTipText = "Chỉ hiện game trả phí đã duyệt chưa có mã key tuỳ chọn" };
    private readonly IGameService _gameService;
    private readonly CurrentUserContext _currentUser;
    private readonly ToolStripButton _btnSubmit;
    private readonly ToolStripButton _builds = new("Phát hành");
    private readonly ToolStripButton _stock = new("Tạo mã");
    private readonly Panel _feedbackHost = new()
    {
        Dock = DockStyle.Bottom, Visible = false, BackColor = FrostyTheme.ReviewCard
    };
    private readonly Label _feedbackTitle = new()
    {
        Dock = DockStyle.Top, ForeColor = FrostyTheme.InputError, AutoEllipsis = true, UseMnemonic = false
    };
    private readonly TextBox _feedback = new()
    {
        Dock = DockStyle.Fill, ReadOnly = true, Multiline = true, BorderStyle = BorderStyle.None,
        ScrollBars = ScrollBars.Vertical, AccessibleName = "Phản hồi duyệt game"
    };

    private readonly ToolStripButton _items = new("Vật phẩm");
    private readonly IReportService _reports;
    private readonly Label _genreTitle = new()
    {
        Text = "Số game theo thể loại", Dock = DockStyle.Top, ForeColor = FrostyTheme.Accent,
        Font = FrostyTheme.HeaderFont, TextAlign = ContentAlignment.MiddleLeft
    };
    private readonly Panel _genreHost = new()
    {
        Dock = DockStyle.Bottom, BackColor = FrostyTheme.Panel, Padding = new Padding(12, 6, 12, 6)
    };
    private readonly WorkspaceFilters _filters = new("biểu đồ",
        ("", "Tất cả"), ("Approved", "Đã duyệt"), ("Pending", "Chờ duyệt"),
        ("Draft", "Bản nháp"), ("Rejected", "Cần sửa"));
    private PieChart? _genre;
    private List<GameDto> _allGames = new();

    public GameManagementForm(IGameService gameService, CurrentUserContext currentUser, IKeyService keys,
        IReportService reports, IInGameItemService items)
    {
        _reports = reports;
        _gameService = gameService;
        _currentUser = currentUser;

        Text = _currentUser.IsAdmin ? "Quản lý game" : "Game của tôi";
        _btnAdd.Text = "Thêm game";
        _btnEdit.Text = "Sửa";

        _btnSubmit = AddAsyncAction("Gửi duyệt", SubmitSelectedAsync);
        AddActions(_stock, _builds);
        _toolStrip.InsertBefore(_btnRefresh, _items);
        _toolStrip.InsertAfter(_btnRefresh, _outOfStock);

        _builds.Click += (_, _) =>
        {
            if (GetSelectedGame() is { } game && TopLevelControl is Main.MainForm main)
                main.OpenBuildPage(game.Id);
        };
        _outOfStock.CheckedChanged += (_, _) =>
        {
            _outOfStock.Text = _outOfStock.Checked ? "✓ Chưa có mã" : "Chưa có mã";
            OnSearchChanged(_txtSearch.Text);
        };
        _stock.Click += async (_, _) =>
        {
            if (GetSelectedGame() is not { } game) return;
            int count = Shared.DecisionDialog.KeyCount(this, game.Title);
            if (count == 0) return;
            await this.RunSafeAsync(async () =>
            {
                var result = await keys.GenerateKeysAsync(game.Id, count);
                if (IsDisposed) return;
                if (!result.IsSuccess) MessageBox.Show(this, result.ErrorMessage, "Kho mã");
                else await OnRefreshClickedAsync();
            });
        };
        _items.Click += (_, _) =>
        {
            if (GetSelectedGame() is not { } game) return;
            using var dialog = new Shared.GameItemsForm(items, game.Id, game.Title, manage: true);
            dialog.ShowDialog(this);
        };
        if (!_currentUser.HasPublisherAccess)
        {
            _btnAdd.Available = _btnSubmit.Available = _stock.Available = _builds.Available = false;
            _outOfStock.Available = false;
        }
        _genreTitle.Height = FrostyTheme.StorePixels(28, DeviceDpi);
        _genreHost.Controls.Add(_genreTitle);
        Controls.Add(_genreHost);
        Controls.SetChildIndex(_genreHost, 1);
        _feedbackHost.Controls.AddRange([_feedback, _feedbackTitle]);
        Controls.Add(_feedbackHost);
        Controls.SetChildIndex(_feedbackHost, 1);
        Controls.Add(_filters);
        Controls.SetChildIndex(_filters, 1);
        _filters.FilterChanged += () => OnSearchChanged(_txtSearch.Text);
        _filters.ChartChanged += FitChart;
        ClientSizeChanged += (_, _) => FitChart();
        _feedbackHost.VisibleChanged += (_, _) => FitChart();
        _grid.SelectionChanged += (_, _) => UpdateActions();
        Load += (_, _) =>
        {
            WorkspaceStyle.Table(this, Text, _toolStrip, _grid, "game", _currentUser.IsAdmin ? "Tìm game, hãng hoặc thể loại" : "Tìm tên, thể loại, trạng thái",
                "Không tìm thấy game phù hợp", WorkspaceStyle.AdminWidth);
            _txtSearch.Overflow = ToolStripItemOverflow.Never;
            int Px(int n) => FrostyTheme.StorePixels(n, DeviceDpi);
            _feedbackHost.Height = Px(88);
            _feedbackHost.Padding = new Padding(Px(14), Px(7), Px(12), Px(6));
            _feedbackTitle.Font = FrostyTheme.StoreText(DeviceDpi).Nav;
            _feedbackTitle.Height = Px(26);
            _grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            _grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.DisplayedCellsExceptHeaders;
            _grid.DefaultCellStyle.Padding = new Padding(Px(8), Px(8), Px(8), Px(8));
            FitChart();
            _feedback.BackColor = _feedbackHost.BackColor;
            _feedback.ForeColor = FrostyTheme.Text;
            _feedback.Font = FrostyTheme.StoreText(DeviceDpi).Body;
            DarkScrollPanel.ApplyDarkScrollTheme(_feedback);
        };
        Load += async (s, e) => await OnRefreshClickedAsync();
    }

    protected override async void OnAddClicked()
    {
        using var dialog = new GameEditForm(_gameService);
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            InitialGameId = dialog.SavedGameId ?? 0;
            await OnRefreshClickedAsync();
        }
    }

    protected override async void OnEditClicked()
    {
        var selected = GetSelectedGame();
        if (selected is null)
        {
            MessageBox.Show("Vui lòng chọn 1 game để sửa.", "Thông báo",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (selected.Status == "Pending") return;
        if (selected.IsDeleted)
        {
            MessageBox.Show("Game đã bị xóa, không thể sửa.", "Thông báo",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        using var dialog = new GameEditForm(_gameService, selected);
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            InitialGameId = dialog.SavedGameId ?? selected.Id;
            await OnRefreshClickedAsync();
        }
    }

    protected override async void OnDeleteClicked()
    {
        var selected = GetSelectedGame();
        if (selected is null)
        {
            MessageBox.Show("Vui lòng chọn 1 game để xóa.", "Thông báo",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var confirm = MessageBox.Show(
            $"Bạn có chắc muốn xóa game '{selected.Title}'?",
            "Xác nhận",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);
        if (confirm != DialogResult.Yes) return;

        await this.RunSafeAsync(async () =>
        {
            var result = await _gameService.SoftDeleteAsync(selected.Id);

            if (!result.IsSuccess)
            {
                MessageBox.Show(result.ErrorMessage ?? "Xóa game thất bại.", "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            await OnRefreshClickedAsync();
        });
    }

    protected override async Task OnRefreshClickedAsync()
    {
        await this.RunSafeAsync(async () =>
        {
            if (_currentUser.UserId is not int publisherId)
            {
                MessageBox.Show("Bạn chưa đăng nhập.", "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var games = _currentUser.IsAdmin ? await _gameService.GetManagedGamesAsync()
                : await _gameService.GetByPublisherAsync(publisherId);
            var genres = await _reports.GetGameCountByGenreAsync();
            if (IsDisposed) return;
            _genreTitle.Text = $"Số game theo thể loại    ·    {genres.Count} thể loại    ·    Toàn bộ danh sách";
            _genre?.Dispose();
            _genre = null;
            if (genres.Count > 0)
            {
                _genre = new PieChart
                {
                    Dock = DockStyle.Fill, LegendPosition = LegendPosition.Right,
                    LegendTextPaint = new SolidColorPaint(new SKColor((uint)FrostyTheme.Text.ToArgb())),
                    AnimationsSpeed = TimeSpan.Zero,
                    Series = genres.Select(d => new PieSeries<int>
                    {
                        Values = [d.GameCount], Name = $"{d.GenreName}  ·  {d.GameCount}",
                        InnerRadius = FrostyTheme.StorePixels(32, DeviceDpi)
                    }).ToArray()
                };
                _genreHost.Controls.Add(_genre);
                _genre.BringToFront();
            }
            FitChart();
            var id = InitialGameId > 0 ? InitialGameId : GetSelectedGame()?.Id;
            if (InitialGameId > 0)
            {
                _filters.SelectFilter("");
                _txtSearch.Clear();
                _outOfStock.Checked = false;
            }
            InitialGameId = 0;
            _allGames = games.ToList();
            OnSearchChanged(_txtSearch.Text);
            SelectGame(id);
        });
    }

    private async Task SubmitSelectedAsync()
    {
        var selected = GetSelectedGame();
        if (selected is null)
        {
            MessageBox.Show("Vui lòng chọn 1 game để gửi duyệt.", "Thông báo",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var confirm = MessageBox.Show(
            $"Bạn có chắc muốn gửi duyệt game '{selected.Title}'? Sau khi gửi, bạn sẽ không thể sửa cho đến khi Admin duyệt.",
            "Xác nhận",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);
        if (confirm != DialogResult.Yes) return;

        await this.RunSafeAsync(async () =>
        {
            var result = await _gameService.SubmitForApprovalAsync(selected.Id);

            if (!result.IsSuccess)
            {
                MessageBox.Show(result.ErrorMessage ?? "Gửi duyệt game thất bại.", "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            await OnRefreshClickedAsync();
        });
    }
}
