using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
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

    private readonly TextBox _preview = new()
    {
        Dock = DockStyle.Bottom, ReadOnly = true, Multiline = true, BorderStyle = BorderStyle.None,
        AccessibleName = "Thông tin game chờ duyệt", ScrollBars = ScrollBars.Vertical
    };
    private List<GameDto> _pendingGames = new();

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
        Load += (_, _) =>
        {
            _preview.Height = FrostyTheme.StorePixels(144, DeviceDpi);
            _preview.Font = FrostyTheme.StoreText(DeviceDpi).Body;
            _preview.BackColor = FrostyTheme.PanelSoft;
            _preview.ForeColor = FrostyTheme.Text;
            Pipe_Hub.UI.Controls.DarkScrollPanel.ApplyDarkScrollTheme(_preview);
        };
        Load += (_, _) => WorkspaceStyle.Table(this, Text, _toolStrip, _grid,
            "game", "Tìm game hoặc nhà phát hành", "Không có game chờ duyệt phù hợp", WorkspaceStyle.AdminWidth);
        Load += async (s, e) => await OnRefreshClickedAsync();
    }

    private void Preview()
    {
        var game = GetSelectedGame();
        _btnEdit.Enabled = _btnDelete.Enabled = _preview.Visible = game != null;
        if (game == null) return;
        var stock = game.Price == 0 ? "Miễn phí" : $"{game.AvailableKeys:N0} mã key tuỳ chọn";
        var sale = game.SalePrice is decimal price ? $"   ·   Giá ưu đãi {price:N0} đ" : "";
        var genres = game.GenreNames.Count > 0 ? $"   ·   {game.GenresText}" : "";
        var description = string.IsNullOrWhiteSpace(game.Description) ? "Chưa có mô tả." : game.Description;
        _preview.Text = $"{game.Title}   ·   {game.PublisherName}   ·   {stock}{sale}{genres}\r\n\r\n{description}";
    }

    protected override void OnAddClicked()
    {
        // Admin không tạo game ở màn duyệt.
    }

    protected override async void OnEditClicked()
    {
        var selected = GetSelectedGame();
        if (selected is null)
        {
            MessageBox.Show("Vui lòng chọn 1 game để duyệt.", "Thông báo",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var confirm = MessageBox.Show(
            $"Duyệt game '{selected.Title}'?",
            "Xác nhận duyệt",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);
        if (confirm != DialogResult.Yes) return;

        await this.RunSafeAsync(async () =>
        {
            var result = await _gameService.ApproveAsync(selected.Id);

            if (!result.IsSuccess)
            {
                MessageBox.Show(result.ErrorMessage ?? "Duyệt game thất bại.", "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            MessageBox.Show($"Đã duyệt game '{selected.Title}'.", "Thành công",
                MessageBoxButtons.OK, MessageBoxIcon.Information);

            await OnRefreshClickedAsync();
        });
    }

    protected override async void OnDeleteClicked()
    {
        var selected = GetSelectedGame();
        if (selected is null)
        {
            MessageBox.Show("Vui lòng chọn 1 game để từ chối.", "Thông báo",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var reason = Shared.DecisionDialog.Rejection(this, "Từ chối game", selected.Title, "nhà phát hành");
        if (reason == null) return;

        await this.RunSafeAsync(async () =>
        {
            var result = await _gameService.RejectAsync(selected.Id, reason);

            if (!result.IsSuccess)
            {
                MessageBox.Show(result.ErrorMessage ?? "Từ chối game thất bại.", "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            MessageBox.Show($"Đã từ chối game '{selected.Title}'.", "Thông báo",
                MessageBoxButtons.OK, MessageBoxIcon.Information);

            await OnRefreshClickedAsync();
        });
    }

    protected override async Task OnRefreshClickedAsync()
    {
        await this.RunSafeAsync(async () =>
        {
            var games = await _gameService.GetPendingAsync();
            if (IsDisposed) return;
            _pendingGames = games.ToList();
            OnSearchChanged(_txtSearch.Text.Trim());
        });
    }

    protected override void OnSearchChanged(string keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword))
        {
            BindToGrid(_pendingGames);
            SetCountLabel(_pendingGames.Count);
            return;
        }

        var filtered = _pendingGames.Where(g =>
            g.Title.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
            g.PublisherName.Contains(keyword, StringComparison.OrdinalIgnoreCase)
        ).ToList();

        BindToGrid(filtered);
        SetCountLabel(filtered.Count);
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
            HeaderText = "Giá",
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
            HeaderText = "Kho mã",
            FillWeight = 13
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Gửi duyệt",
            DataPropertyName = "CreatedAt",
            FillWeight = 20,
            DefaultCellStyle = new DataGridViewCellStyle { Format = "dd/MM/yyyy HH:mm" }
        });

        foreach (var game in games)
        {
            _grid.Rows.Add(game.Id, game.Title, game.PublisherName, game.Price,
                game.Price == 0 ? "Miễn phí" : game.AvailableKeys?.ToString("N0") ?? "—", (game.UpdatedAt ?? game.CreatedAt).ToLocalTime());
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
