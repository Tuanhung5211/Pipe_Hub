using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

public sealed partial class MarketForm
{
    private sealed record GameChoice(int Id, string Title)
    {
        public override string ToString() => Title;
    }

    private sealed record Row(int Id, int ItemId, int GameId, string Game, string Name, string? Description,
        int Quantity, decimal Price, string State, DateTime Date, bool OwnGame = true, bool Enabled = true);

    private IEnumerable<Row> Rows(MarketSnapshot data)
    {
        if (Tab == "")
        {
            // Không dùng tin của chính mình để tính giá mua thấp nhất.
            foreach (var group in data.Listings.Where(l => l.Tradable && !l.Mine && l.ClosedAt == null)
                .GroupBy(l => l.ItemId).OrderByDescending(g => g.Count()).ThenBy(g => g.Key))
            {
                var offer = group.OrderBy(l => l.Price).ThenBy(l => l.Id).First();
                yield return new Row(offer.Id, offer.ItemId, offer.GameId, offer.Game, offer.Name, offer.Description,
                    group.Count(), offer.Price, offer.OwnGame ? "Có thể mua" : "Cần có game", offer.CreatedAt, offer.OwnGame);
            }
        }
        else if (Tab == Inventory || Tab == Store)
        {
            foreach (var item in data.Items.Where(i => Tab == Store ? !i.IsDeleted : i.OwnedQuantity > 0)
                         .OrderBy(i => i.GameTitle).ThenBy(i => i.Name))
            {
                int free = item.OwnedQuantity - item.ListedQuantity;
                string status = item.IsDeleted ? "Ngừng bán" : item.RequiresGame ? "Cần có game" : Tab == Store ? "Chính thức" :
                    item.ListedQuantity > 0 ? $"Đang rao {item.ListedQuantity}" : "Có thể bán";
                yield return new Row(item.Id, item.Id, item.GameId, item.GameTitle, item.Name, item.Description,
                    Tab == Inventory ? free : item.OwnedQuantity, item.Price, status, default,
                    OwnGame: !item.RequiresGame, Enabled: !item.IsDeleted && (Tab == Store || free > 0));
            }
        }
        else
        {
            var listings = Tab == Selling ? data.Listings.Where(l => l.Mine && l.ClosedAt == null) :
                data.Listings.Where(l => l.ClosedAt != null);
            foreach (var l in listings.OrderByDescending(l => l.ClosedAt ?? l.CreatedAt))
            {
                string status = Tab == Selling ? l.Tradable ? "Đang rao" : "Tạm ẩn" :
                    !l.Sold ? "Đã hủy" : l.Mine ? "Đã bán" : "Đã mua";
                yield return new Row(l.Id, l.ItemId, l.GameId, l.Game, l.Name, l.Description, 1, l.Price,
                    status, (l.ClosedAt ?? l.CreatedAt).ToLocalTime(), Enabled: Tab == Selling);
            }
        }
    }

    private void Bind()
    {
        if (_busy || _data == null) return;
        var selectedId = Selected?.Id;
        int game = (_games.SelectedItem as GameChoice)?.Id ?? 0;
        var term = StoreSearch.Normalize(_search.Text);
        var rows = Rows(_data).Where(r => (game == 0 || r.GameId == game) &&
            (term.Length == 0 || StoreSearch.Normalize($"{r.Name} {r.Game} {r.Description} {r.State}").Contains(term))).ToList();
        _tabs.Count(Inventory, _data.Items.Sum(i => i.OwnedQuantity));
        _tabs.Count(Selling, _data.Listings.Count(l => l.Mine && l.ClosedAt == null));
        _grid.Columns["price"]!.HeaderText = Tab switch
        {
            "" => "Giá thấp nhất", Inventory => "Giá gốc", History => "Giá giao dịch", _ => "Giá bán"
        };
        _grid.Columns["quantity"]!.HeaderText = Tab switch
        {
            Inventory => "Chưa rao", Store => "Đã có", _ => "Số lượng"
        };
        _grid.Columns["quantity"]!.Visible = Tab != Selling && Tab != History;
        _grid.Columns["date"]!.Visible = Tab is Selling or History;
        _grid.DataSource = new SortableBindingList<Row>(rows);
        int index = rows.FindIndex(r => r.Id == selectedId);
        if (index >= 0)
            _grid.CurrentCell = _grid.Rows[index].Cells[0];
        _status.Text = Tab switch
        {
            "" => $"{rows.Count:N0} loại vật phẩm   ·   Giá thấp nhất từ người chơi khác",
            Inventory => "Mỗi tin giữ một vật phẩm. Giá bán do bạn đặt.",
            Store => "Mua trực tiếp từ nhà phát hành khi đã sở hữu game.",
            Selling => "Hủy tin để đưa vật phẩm về kho có thể bán.",
            _ => "Giao dịch giữa người chơi và các tin đã hủy."
        };
        Preview();
    }

    private void Preview()
    {
        var row = Selected;
        _action.Visible = true;
        if (row == null)
        {
            _selectedName.Text = _search.TextLength > 0 || _games.SelectedIndex > 0 ? "Không có kết quả phù hợp" : Tab switch
            {
                "" => "Chưa có người chơi khác rao bán", Inventory => "Kho của bạn đang trống",
                Selling => "Bạn chưa đăng tin nào", Store => "Chưa có vật phẩm đang bán",
                _ => "Chưa có lịch sử giao dịch"
            };
            _detail.Text = Tab == Store ? "Thử chọn trò chơi khác hoặc xóa bộ lọc tìm kiếm." :
                "Bạn có thể mua từ nhà phát hành hoặc đăng bán vật phẩm trong kho.";
            _action.Text = Tab is "" or Inventory ? "Nhà phát hành" : "Xem chợ";
            _action.Enabled = !_busy;
            return;
        }
        _selectedName.Text = $"{row.Name}   ·   {row.Game}";
        _detail.Text = row.Description ?? "";
        _action.Enabled = !_busy && row.Enabled;
        if (Tab is History or Selling)
        {
            _detail.Text = $"Tin #{row.Id}   ·   {row.State}   ·   {row.Date:dd/MM/yyyy HH:mm}   ·   {row.Price:N0} đ";
            _action.Text = "Hủy tin";
            _action.Visible = Tab == Selling;
        }
        else if (Tab == Inventory)
        {
            _action.Text = row.Enabled ? "Đặt giá bán" : row.State;
            _detail.Text = $"{row.Quantity:N0} chưa rao   ·   {row.State}   ·   {row.Description}";
        }
        else if (!row.OwnGame)
        {
            _action.Text = "Xem trò chơi";
            _detail.Text = $"Sở hữu {row.Game} để mua vật phẩm này.   {row.Description}";
        }
        else
        {
            _action.Text = row.Price > _data!.Balance ? "Nạp ví" : row.Price == 0 ? "Nhận miễn phí" : $"Mua   {row.Price:N0} đ";
            _detail.Text = (Tab == Store ? "Từ nhà phát hành" : $"Tin #{row.Id}   ·   Mua một vật phẩm giá thấp nhất") +
                (string.IsNullOrWhiteSpace(row.Description) ? "" : $"   ·   {row.Description}");
        }
    }

    private void ConfigureGrid()
    {
        _grid.Dock = DockStyle.Fill;
        _grid.ReadOnly = true;
        _grid.AutoGenerateColumns = _grid.MultiSelect = _grid.RowHeadersVisible = false;
        _grid.AllowUserToAddRows = _grid.AllowUserToDeleteRows = _grid.AllowUserToResizeRows = false;
        _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        WorkspaceStyle.Grid(_grid, "Chưa có vật phẩm trong danh sách này.");
        _grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
        var font = FrostyTheme.StoreText(DeviceDpi);
        _grid.RowTemplate.Height = Math.Max(Px(64), font.Section.Height + font.Body.Height + Px(16));
        void Column(string key, string caption, string field, int width, bool number = false)
        {
            var align = number ? DataGridViewContentAlignment.MiddleRight : DataGridViewContentAlignment.MiddleLeft;
            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = key, HeaderText = caption, DataPropertyName = field, Width = Px(width),
                AutoSizeMode = key == "item" ? DataGridViewAutoSizeColumnMode.Fill : DataGridViewAutoSizeColumnMode.None,
                SortMode = DataGridViewColumnSortMode.Automatic, HeaderCell = { Style = { Alignment = align } },
                DefaultCellStyle = new DataGridViewCellStyle { Alignment = align }
            });
        }
        Column("item", "Vật phẩm", nameof(Row.Name), 310);
        Column("state", "Trạng thái", nameof(Row.State), 164);
        Column("quantity", "Số lượng", nameof(Row.Quantity), 132, true);
        Column("date", "Thời gian", nameof(Row.Date), 184);
        Column("price", "Giá", nameof(Row.Price), 192, true);
        _grid.Columns["price"]!.MinimumWidth = Px(170);
        _grid.Columns["price"]!.DefaultCellStyle.Font = font.Section;
        _grid.Columns["price"]!.DefaultCellStyle.ForeColor = FrostyTheme.Lime;
        _grid.Columns["price"]!.DefaultCellStyle.Format = "#,##0' đ';(#,##0);'Miễn phí'";
        _grid.Columns["price"]!.DefaultCellStyle.FormatProvider = System.Globalization.CultureInfo.GetCultureInfo("vi-VN");
        _grid.Columns["date"]!.DefaultCellStyle.Format = "dd/MM/yyyy HH:mm";
        _grid.CellPainting += PaintItem;
    }

    private void PaintItem(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.ColumnIndex != 0 || e.RowIndex < 0 || e.Graphics == null ||
            _grid.Rows[e.RowIndex].DataBoundItem is not Row row) return;
        e.PaintBackground(e.CellBounds, true);
        e.Paint(e.CellBounds, DataGridViewPaintParts.Border | DataGridViewPaintParts.Focus);
        var bounds = e.CellBounds;
        var font = FrostyTheme.StoreText(DeviceDpi);
        int size = bounds.Height - Px(14);
        MarketIcon.Draw(e.Graphics, new Rectangle(bounds.Left + Px(12), bounds.Top + Px(7), size, size), row.ItemId);
        var x = bounds.Left + size + Px(25);
        var rect = new Rectangle(x, bounds.Top + (bounds.Height - font.Section.Height - font.Body.Height) / 2,
            Math.Max(1, bounds.Right - x - Px(6)), font.Section.Height);
        const TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;
        TextRenderer.DrawText(e.Graphics, row.Name, font.Section, rect, FrostyTheme.StoreWhite, flags);
        rect.Y += font.Section.Height;
        rect.Height = font.Body.Height;
        TextRenderer.DrawText(e.Graphics, row.Game, font.Body, rect, FrostyTheme.Accent, flags);
        e.Handled = true;
    }
}
