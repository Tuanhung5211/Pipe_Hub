using LiveChartsCore.Measure;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using LiveChartsCore.SkiaSharpView.WinForms;
using SkiaSharp;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.BLL.Security;
using Pipe_Hub.UI.Forms.Base;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Publisher;

/// <summary>
/// Form quản lý game của Publisher — kế thừa BaseCrudForm.
/// Ngoài Thêm/Sửa/Xóa còn có nút "Gửi duyệt" (Draft/Rejected → Pending).
/// </summary>
public class GameManagementForm : BaseCrudForm
{
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal int InitialGameId { get; set; }
    private readonly ToolStripButton _outOfStock = new("Chưa có mã") { CheckOnClick = true, ToolTipText = "Chỉ hiện game trả phí đã duyệt chưa có mã key tuỳ chọn" };
    private readonly IGameService _gameService;
    private readonly CurrentUserContext _currentUser;
    private readonly ToolStripButton _btnSubmit;
    private readonly ToolStripButton _builds = new("Phát hành");
    private readonly ToolStripButton _stock = new("Tạo mã");
    private readonly TextBox _feedback = new()
    {
        Dock = DockStyle.Bottom, ReadOnly = true, Multiline = true, BorderStyle = BorderStyle.None,
        ScrollBars = ScrollBars.Vertical, AccessibleName = "Phản hồi duyệt game", Visible = false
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
    private PieChart? _genre;
    private List<GameDto> _allGames = new();

    public GameManagementForm(IGameService gameService, CurrentUserContext currentUser, IKeyService keys,
        IReportService reports, IInGameItemService items)
    {
        _reports = reports;
        _gameService = gameService;
        _currentUser = currentUser;

        Text = "Quản lý game";
        _btnAdd.Text = "Thêm game";
        _btnEdit.Text = "Sửa";

        _btnSubmit = new ToolStripButton("Gửi duyệt")
        {
            DisplayStyle = ToolStripItemDisplayStyle.Text
        };
        _btnSubmit.Click += async (s, e) => await SubmitSelectedAsync();

        // Chèn ngay sau nút "Xóa", trước separator.
        _toolStrip.Items.Insert(_toolStrip.Items.IndexOf(_btnDelete) + 1, _btnSubmit);

        _toolStrip.Items.Insert(_toolStrip.Items.IndexOf(_btnSubmit) + 1, _stock);
        _toolStrip.Items.Insert(_toolStrip.Items.IndexOf(_stock) + 1, _builds);
        _builds.Click += (_, _) =>
        {
            if (GetSelectedGame() is { } game && TopLevelControl is Main.MainForm main)
                main.OpenBuildPage(game.Id);
        };
        _toolStrip.Items.Insert(_toolStrip.Items.IndexOf(_btnRefresh) + 1, _outOfStock);
        _outOfStock.CheckedChanged += (_, _) =>
        {
            _outOfStock.Text = _outOfStock.Checked ? "✓ Hết mã" : "Hết mã";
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
        _toolStrip.Items.Insert(_toolStrip.Items.IndexOf(_btnRefresh), _items);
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
        void ResizeChart() => _genreHost.Height = Math.Min(ClientSize.Height / 3, FrostyTheme.StorePixels(320, DeviceDpi));
        ClientSizeChanged += (_, _) => ResizeChart();
        ResizeChart();
        Controls.Add(_feedback);
        Controls.SetChildIndex(_feedback, 1);
        _grid.SelectionChanged += (_, _) => UpdateActions();
        Load += (_, _) =>
        {
            WorkspaceStyle.Table(this, Text, _toolStrip, _grid, "game", "Tìm tên hoặc trạng thái",
                "Không tìm thấy game phù hợp", WorkspaceStyle.AdminWidth);
            _feedback.Height = FrostyTheme.StorePixels(110, DeviceDpi);
            _feedback.BackColor = FrostyTheme.PanelSoft;
            _feedback.ForeColor = FrostyTheme.Text;
            _feedback.Font = FrostyTheme.StoreText(DeviceDpi).Body;
            Pipe_Hub.UI.Controls.DarkScrollPanel.ApplyDarkScrollTheme(_feedback);
        };
        Load += async (s, e) => await OnRefreshClickedAsync();
    }

    private void UpdateActions()
    {
        var game = GetSelectedGame();
        _items.Enabled = game != null;
        _btnEdit.Enabled = game is { Status: not "Pending" };
        _btnSubmit.Enabled = game?.Status is "Draft" or "Rejected";
        _btnDelete.Enabled = game != null;
        _builds.Enabled = game != null;
        _stock.Enabled = game is { Price: > 0 };
        _feedback.Visible = !string.IsNullOrEmpty(game?.ReviewFeedback);
        _feedback.Text = game?.ReviewFeedback ?? "";
    }

    internal static string Status(GameDto game) => game.Status switch
    {
        "Draft" => "Bản nháp", "Pending" => "Chờ duyệt", "Rejected" => "Cần sửa",
        _ => WorkspaceStyle.StatusText(game.Status)
    };

    private void SelectGame(int? id)
    {
        foreach (DataGridViewRow row in _grid.Rows)
        {
            if (row.Cells["colId"].Value is int value && value == id)
            {
                _grid.CurrentCell = row.Cells[1];
                break;
            }
        }
        UpdateActions();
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
            _genreTitle.Text = $"Số game theo thể loại    ·    {genres.Count} thể loại    ·    {games.Count(g => g.Status == "Pending")} game chờ duyệt";
            // LiveCharts đo khung ngay khi tạo handle. Gán đủ dữ liệu trước khi đưa vào Form.
            _genre?.Dispose();
            _genre = new PieChart
            {
                Dock = DockStyle.Fill, LegendPosition = LegendPosition.Right,
                LegendTextPaint = new SolidColorPaint(new SKColor((uint)FrostyTheme.Text.ToArgb())),
                AnimationsSpeed = TimeSpan.Zero,
                Series = genres.Select(d => new PieSeries<int>
                {
                    Values = [d.GameCount], Name = $"{d.GenreName}  ·  {d.GameCount}",
                    DataLabelsPaint = new SolidColorPaint(SKColors.White),
                    DataLabelsPosition = PolarLabelsPosition.Middle, DataLabelsSize = 12
                }).ToArray()
            };
            _genreHost.Controls.Add(_genre);
            _genre.BringToFront();
            _genreHost.Visible = genres.Count > 0;
            var id = InitialGameId > 0 ? InitialGameId : GetSelectedGame()?.Id;
            InitialGameId = 0;
            _allGames = games.ToList();
            OnSearchChanged(_txtSearch.Text);
            SelectGame(id);
        });
    }

    protected override void OnSearchChanged(string keyword)
    {
        var term = StoreSearch.Normalize(keyword);
        var filtered = _allGames
            .Where(g => !_outOfStock.Checked || g is { Price: > 0, AvailableKeys: 0, Status: "Approved" })
            .Where(g => term.Length == 0 ||
            StoreSearch.Normalize($"{g.Title} {Status(g)} {g.Status} {g.ReviewFeedback}").Contains(term)).ToList();

        BindToGrid(filtered);
        UpdateActions();
        SetCountLabel(filtered.Count);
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

    private void BindToGrid(List<GameDto> games)
    {
        _grid.DataSource = null;
        _grid.Columns.Clear();
        _grid.AutoGenerateColumns = false;

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "colId",
            DataPropertyName = "Id",
            Visible = false
        });

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Tên game",
            DataPropertyName = "Title",
            FillWeight = 35
        });

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Giá (đ)",
            DataPropertyName = "Price",
            FillWeight = 15,
            DefaultCellStyle = new DataGridViewCellStyle
            {
                Format = "N0",
                Alignment = DataGridViewContentAlignment.MiddleRight
            }
        });

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Trạng thái",
            DataPropertyName = "Status",
            FillWeight = 15
        });

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Mã còn lại",
            FillWeight = 13
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Ngày tạo",
            DataPropertyName = "CreatedAt",
            FillWeight = 20,
            DefaultCellStyle = new DataGridViewCellStyle { Format = "dd/MM/yyyy HH:mm" }
        });

        foreach (var game in games)
        {
            var index = _grid.Rows.Add(
                game.Id,
                game.Title,
                game.Price,
                Status(game),
                game.Price == 0 ? "Miễn phí" : game.AvailableKeys?.ToString("N0") ?? "—",
                game.CreatedAt.ToLocalTime());
            var row = _grid.Rows[index];
            if (game.Status == "Rejected") row.Cells[3].Style.ForeColor = FrostyTheme.ReviewNegative;
            if (game is { Price: > 0, AvailableKeys: 0 }) row.Cells[4].Style.ForeColor = FrostyTheme.ReviewNegative;
        }
    }

    private GameDto? GetSelectedGame()
    {
        if (_grid.SelectedRows.Count == 0) return null;

        var idCell = _grid.SelectedRows[0].Cells["colId"].Value;
        if (idCell is null) return null;

        var id = (int)idCell;
        return _allGames.FirstOrDefault(g => g.Id == id);
    }
}
