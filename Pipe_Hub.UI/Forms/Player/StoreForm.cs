using Microsoft.Extensions.DependencyInjection;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Forms.Base;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

public class StoreForm : BaseCrudForm
{
    private readonly IGameService _gameService;
    private readonly IServiceProvider _serviceProvider;

    private List<GameDto> _allGames = new();

    public StoreForm(IGameService gameService, IServiceProvider serviceProvider)
    {
        _gameService = gameService;
        _serviceProvider = serviceProvider;

        Text = "Cửa hàng game";
        _btnAdd.Visible = false;
        _btnEdit.Visible = true;
        _btnEdit.Text = "Chi tiết / Mua";
        _btnDelete.Visible = false;

        // Giá 0đ hiển thị "Miễn phí" thay vì số 0 trên lưới.
        _grid.CellFormatting += (s, e) =>
        {
            if (e.ColumnIndex < 0) return;
            var colName = _grid.Columns[e.ColumnIndex].Name;
            if ((colName == "colPrice" || colName == "colSale") && e.Value is not null)
            {
                e.Value = FrostyTheme.FormatPrice(Convert.ToDecimal(e.Value));
                e.FormattingApplied = true;
            }
        };

        Load += (_, _) => WorkspaceStyle.Table(this, Text, _toolStrip, _grid, "game", "Tìm game  (Ctrl+F)", "Không có game phù hợp");
        Load += async (s, e) => await OnRefreshClickedAsync();
    }

    protected override void OnAddClicked()
    {
        // Player không có quyền thêm game
    }

    private bool TryOpenDetailPage(int gameId)
    {
        for (Control? c = this; c is not null; c = c.Parent)
        {
            if (c is Pipe_Hub.UI.Forms.Main.MainForm main)
            {
                main.OpenGameDetailPage(gameId);
                return true;
            }
        }
        return false;
    }

    protected override void OnEditClicked()
    {
        var selected = GetSelectedGame();
        if (selected is null)
        {
            MessageBox.Show("Vui lòng chọn 1 game.", "Thông báo",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        // Mở trang chi tiết dạng trang lớn (thay thế trang hiện tại); không tìm thấy MainForm
        // (chạy form độc lập) thì mở hộp thoại như trước.
        if (!TryOpenDetailPage(selected.Id))
        {
            using var detailForm = ActivatorUtilities.CreateInstance<GameDetailForm>(
                _serviceProvider, selected.Id);
            detailForm.ShowDialog(this);
        }

        // Reload sau khi đóng detail (balance có thể đã thay đổi)
        _ = OnRefreshClickedAsync();
    }

    protected override void OnDeleteClicked()
    {
        // Player không có quyền xóa
    }

    protected override async Task OnRefreshClickedAsync()
    {
        await this.RunSafeAsync(async () =>
        {
            var games = await _gameService.GetAllVisibleAsync();
            _allGames = games.ToList();
            BindToGrid(_allGames);
            SetCountLabel(_allGames.Count);
        });
    }

    protected override void OnSearchChanged(string keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword))
        {
            BindToGrid(_allGames);
            SetCountLabel(_allGames.Count);
            return;
        }

        var filtered = _allGames.Where(g =>
            g.Title.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
            g.PublisherName.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
            g.GenreNames.Any(n => n.Contains(keyword, StringComparison.OrdinalIgnoreCase))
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
            FillWeight = 25
        });

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Nhà phát hành",
            DataPropertyName = "PublisherName",
            FillWeight = 15
        });

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "colPrice",
            HeaderText = "Giá",
            DataPropertyName = "Price",
            FillWeight = 12,
            DefaultCellStyle = new DataGridViewCellStyle
            {
                Format = "N0",
                Alignment = DataGridViewContentAlignment.MiddleRight
            }
        });

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "colSale",
            HeaderText = "Giá sale",
            DataPropertyName = "SalePrice",
            FillWeight = 12,
            DefaultCellStyle = new DataGridViewCellStyle
            {
                Format = "N0",
                Alignment = DataGridViewContentAlignment.MiddleRight
            }
        });

        // (Bỏ cột Trạng thái cho người chơi — thông tin kiểm duyệt nội bộ, trang Cửa hàng không cần.)

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Lượt đánh giá",
            DataPropertyName = "SteamReviewCount",
            FillWeight = 12,
            DefaultCellStyle = new DataGridViewCellStyle
            {
                Format = "N0",
                Alignment = DataGridViewContentAlignment.MiddleRight
            }
        });

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Thể loại",
            DataPropertyName = "GenresText",
            FillWeight = 24
        });

        _grid.DataSource = new SortableBindingList<GameDto>(games);
    }

    private GameDto? GetSelectedGame()
    {
        if (_grid.SelectedRows.Count == 0) return null;

        var selectedRow = _grid.SelectedRows[0];
        var idCell = selectedRow.Cells["colId"].Value;
        if (idCell is null) return null;

        var id = (int)idCell;
        return _allGames.FirstOrDefault(g => g.Id == id);
    }
}
