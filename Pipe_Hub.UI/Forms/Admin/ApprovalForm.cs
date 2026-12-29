using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Forms.Base;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Admin;

/// <summary>
/// Form duyệt game (Admin) — kế thừa BaseCrudForm, chỉ hiển thị game Pending.
/// Nút "Sửa" → Duyệt (ApproveAsync), nút "Xóa" → Từ chối (RejectAsync).
/// </summary>
public class ApprovalForm : BaseCrudForm
{
    private readonly IGameService _gameService;

    private readonly ReviewDetails _preview = new("Thông tin game chờ duyệt");
    private List<GameDto> _pendingGames = new();
    private bool _busy;

    public ApprovalForm(IGameService gameService)
    {
        _gameService = gameService;

        Text = "Duyệt game";
        _btnAdd.Visible = false;
        _btnEdit.Text = "Duyệt";
        _btnDelete.Text = "Từ chối";

        Controls.Add(_preview);
        Controls.SetChildIndex(_preview, 1);
        _grid.SelectionChanged += (_, _) => Preview();
        Load += async (_, _) =>
        {
            WorkspaceStyle.Table(this, Text, _toolStrip, _grid, "game", "Tìm game, hãng hoặc thể loại",
                "Không có game chờ duyệt phù hợp", WorkspaceStyle.AdminWidth);
            _preview.Configure(_grid);
            await OnRefreshClickedAsync();
        };
    }

    private void Preview()
    {
        var game = GetSelectedGame();
        _btnEdit.Enabled = _btnDelete.Enabled = !_busy && game != null;
        if (game == null) { _preview.Display("", ""); return; }
        string Date(DateTime? value) => value.HasValue ? PackageDisplay.Time(value.Value) : "chưa đặt";
        var info = new List<string>
        {
            $"Thể loại   ·   {(game.GenreNames.Count > 0 ? game.GenresText : "Chưa cập nhật")}"
        };
        if (game.Price > 0)
            info.Add($"Mã kích hoạt tùy chọn   ·   {game.AvailableKeys?.ToString("N0") ?? "Chưa rõ"}");
        if (game.SalePrice is decimal sale)
            info.Add($"Ưu đãi   ·   {FrostyTheme.FormatPrice(sale)}    ·    Từ {Date(game.SaleStartAt)} đến {Date(game.SaleEndAt)}");
        if (!string.IsNullOrWhiteSpace(game.Platform)) info.Add($"Nền tảng   ·   {game.Platform}");
        if (!string.IsNullOrWhiteSpace(game.ReleaseDate)) info.Add($"Ngày ra mắt   ·   {game.ReleaseDate}");
        info.Add(string.IsNullOrWhiteSpace(game.Description) ? "Chưa có mô tả." : game.Description);
        _preview.Display($"{game.Title}    ·    {Publisher(game)}    ·    {FrostyTheme.FormatPrice(game.Price)}",
            string.Join(Environment.NewLine, info));
    }

    private static string Publisher(GameDto game) =>
        string.IsNullOrWhiteSpace(game.PublisherName) ? $"Nhà phát hành #{game.PublisherId}" : game.PublisherName;

    protected override void OnAddClicked()
    {
        // Admin không tạo game ở màn duyệt.
    }

    protected override async void OnEditClicked() => await DecideAsync(true);
    protected override async void OnDeleteClicked() => await DecideAsync(false);

    private async Task DecideAsync(bool approve)
    {
        if (_busy || GetSelectedGame() is not { } selected) return;
        string title = $"{selected.Title}   ·   {Publisher(selected)}";
        string? reason = null;
        if (approve)
        {
            if (MessageBox.Show(this, $"Duyệt game {title}?", "Xác nhận duyệt", MessageBoxButtons.YesNo,
                MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        }
        else
        {
            reason = Shared.DecisionDialog.Rejection(this, "Từ chối game", title, "nhà phát hành");
            if (reason == null) return;
        }

        await RunAsync(async () =>
        {
            var result = approve ? await _gameService.ApproveAsync(selected.Id)
                : await _gameService.RejectAsync(selected.Id, reason!);
            if (IsDisposed) return;
            if (result.IsSuccess)
            {
                _pendingGames.RemoveAll(g => g.Id == selected.Id);
                OnSearchChanged(_txtSearch.Text);
                MessageBox.Show(this, approve ? $"Đã duyệt {title}." : $"Đã từ chối {title}.", Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else MessageBox.Show(this, result.ErrorMessage ?? "Không thể xử lý game.", Text,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            await ReloadAsync();
        });
    }

    protected override Task OnRefreshClickedAsync() => RunAsync(ReloadAsync);

    private async Task RunAsync(Func<Task> action)
    {
        if (_busy || IsDisposed) return;
        _busy = true;
        _toolStrip.Enabled = _grid.Enabled = false;
        try { await this.RunSafeAsync(action); }
        finally
        {
            _busy = false;
            if (!IsDisposed)
            {
                _toolStrip.Enabled = _grid.Enabled = true;
                Preview();
            }
        }
    }

    private async Task ReloadAsync()
    {
        var games = await _gameService.GetPendingAsync();
        if (IsDisposed) return;
        _pendingGames = games.ToList();
        OnSearchChanged(_txtSearch.Text);
    }

    protected override void OnSearchChanged(string keyword)
    {
        var term = StoreSearch.Normalize(keyword);
        var filtered = _pendingGames.Where(g => term.Length == 0 ||
            StoreSearch.Normalize($"{g.Title} {Publisher(g)} {g.GenresText} {g.Platform}").Contains(term)).ToList();
        BindToGrid(filtered);
        SetCountLabel(filtered.Count);
    }

    private void BindToGrid(List<GameDto> games)
    {
        var selectedId = GetSelectedGame()?.Id;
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
            FillWeight = 40
        });

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Nhà phát hành",
            DataPropertyName = "PublisherName",
            FillWeight = 25
        });

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Giá (đ)",
            HeaderCell = { Style = { Alignment = DataGridViewContentAlignment.MiddleRight } },
            DataPropertyName = "Price",
            FillWeight = 15,
            DefaultCellStyle = new DataGridViewCellStyle
            {
                Format = "#,##0;(#,##0);'Miễn phí'",
                FormatProvider = System.Globalization.CultureInfo.GetCultureInfo("vi-VN"),
                Alignment = DataGridViewContentAlignment.MiddleRight
            }
        });

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Kho mã",
            FillWeight = 13
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Cập nhật lúc",
            DataPropertyName = "UpdatedAt",
            FillWeight = 20,
            DefaultCellStyle = new DataGridViewCellStyle { Format = "dd/MM/yyyy HH:mm" }
        });

        foreach (var game in games)
        {
            var index = _grid.Rows.Add(game.Id, game.Title, Publisher(game), game.Price,
                game.Price == 0 ? "—" : game.AvailableKeys?.ToString("N0") ?? "—", (game.UpdatedAt ?? game.CreatedAt).ToLocalTime());
            if (selectedId == game.Id) _grid.CurrentCell = _grid.Rows[index].Cells[1];
        }
        Preview();
    }

    private GameDto? GetSelectedGame()
    {
        if (_grid.SelectedRows.Count == 0) return null;

        var idCell = _grid.SelectedRows[0].Cells["colId"].Value;
        if (idCell is null) return null;

        var id = (int)idCell;
        return _pendingGames.FirstOrDefault(g => g.Id == id);
    }
}
