using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Publisher;

public partial class GameManagementForm
{
    private void FitChart()
    {
        int Px(int value) => FrostyTheme.StorePixels(value, DeviceDpi);
        var space = ClientSize.Height - (_feedbackHost.Visible ? _feedbackHost.Height : 0);
        bool expanded = _filters.ShowChart ?? (space >= Px(590));
        _genreHost.Height = Math.Clamp(space / 3, Px(150), Px(250));
        _genreHost.Visible = expanded && _genre != null;
        _filters.ChartState(expanded, _genre != null);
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
        _feedbackHost.Visible = !string.IsNullOrWhiteSpace(game?.ReviewFeedback);
        _feedbackTitle.Text = $"Phản hồi xét duyệt   ·   {game?.Title}";
        _feedback.Text = game?.ReviewFeedback ?? "";
    }

    internal static string Status(GameDto game) => game.Status switch
    {
        "Draft" => "Bản nháp", "Pending" => "Chờ duyệt", "Rejected" => "Cần sửa",
        _ => WorkspaceStyle.StatusText(game.Status)
    };

    private void SelectGame(int? id)
    {
        if (id == null) { UpdateActions(); return; }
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

    protected override void OnSearchChanged(string keyword)
    {
        var term = StoreSearch.Normalize(keyword);
        var id = GetSelectedGame()?.Id;
        var matches = _allGames
            .Where(g => !_outOfStock.Checked || g is { Price: > 0, AvailableKeys: 0, Status: "Approved" })
            .Where(g => term.Length == 0 ||
                StoreSearch.Normalize($"{g.Title} {g.PublisherName} {g.GenresText} {Status(g)} {g.Status} {g.ReviewFeedback}").Contains(term))
            .ToList();
        _filters.Count("", matches.Count);
        foreach (var status in new[] { "Approved", "Pending", "Draft", "Rejected" })
            _filters.Count(status, matches.Count(g => g.Status == status));

        var filtered = matches.Where(g => _filters.Selected == "" || g.Status == _filters.Selected).ToList();
        BindToGrid(filtered);
        SelectGame(id);
        SetCountLabel(filtered.Count);
    }

    private void BindToGrid(List<GameDto> games)
    {
        if (_grid.Columns.Count == 0)
        {
            _grid.AutoGenerateColumns = false;
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colId", Visible = false });
            void Column(string name, string caption, int weight, DataGridViewContentAlignment align = DataGridViewContentAlignment.MiddleLeft)
            {
                _grid.Columns.Add(new DataGridViewTextBoxColumn
                {
                    Name = name, HeaderText = caption, FillWeight = weight,
                    HeaderCell = { Style = { Alignment = align } },
                    DefaultCellStyle = new DataGridViewCellStyle { Alignment = align },
                    SortMode = DataGridViewColumnSortMode.Automatic
                });
            }
            Column("title", "Tên game", 29);
            Column("detail", _currentUser.IsAdmin ? "Nhà phát hành" : "Thể loại", 19);
            Column("price", "Giá (đ)", 12, DataGridViewContentAlignment.MiddleRight);
            Column("state", "Trạng thái", 14);
            Column("stock", "Mã còn lại", 12, DataGridViewContentAlignment.MiddleCenter);
            Column("created", "Ngày tạo", 17);
            _grid.Columns["created"]!.DefaultCellStyle.Format = "dd/MM/yyyy HH:mm";
            _grid.Columns["stock"]!.DefaultCellStyle.NullValue = "—";
            _grid.Columns["price"]!.DefaultCellStyle.Format = "#,##0;(#,##0);'Miễn phí'";
            _grid.Columns["price"]!.DefaultCellStyle.FormatProvider = System.Globalization.CultureInfo.GetCultureInfo("vi-VN");
            _grid.Columns["title"]!.DefaultCellStyle.Font = FrostyTheme.StoreText(DeviceDpi).Nav;
            _grid.Columns["title"]!.DefaultCellStyle.ForeColor = FrostyTheme.StoreWhite;
            _grid.Columns["price"]!.MinimumWidth = TextRenderer.MeasureText("1.000.000.000", _grid.Font).Width + 22;
        }
        var sort = _grid.SortedColumn;
        var order = _grid.SortOrder;
        _grid.Rows.Clear();
        foreach (var game in games)
        {
            var detail = _currentUser.IsAdmin ? game.PublisherName : game.GenresText;
            var index = _grid.Rows.Add(game.Id, game.Title, string.IsNullOrWhiteSpace(detail) ? "—" : detail,
                game.Price, Status(game), DBNull.Value, game.CreatedAt.ToLocalTime());
            var row = _grid.Rows[index];
            row.Cells["stock"].Value = game.Price > 0 ? game.AvailableKeys : null;
            var state = row.Cells["state"];
            state.Style.ForeColor = state.Style.SelectionForeColor = game.Status switch
            {
                "Approved" => FrostyTheme.Accent,
                "Pending" => FrostyTheme.Lime,
                "Rejected" => FrostyTheme.InputError,
                _ => FrostyTheme.Text
            };
            row.Cells["stock"].ToolTipText = game.Price == 0 ? "Game miễn phí" :
                "Mã kích hoạt là tùy chọn. Người mua vẫn nhận game khi hết mã.";
        }
        if (sort != null)
            _grid.Sort(sort, order == SortOrder.Descending ? System.ComponentModel.ListSortDirection.Descending :
                System.ComponentModel.ListSortDirection.Ascending);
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
