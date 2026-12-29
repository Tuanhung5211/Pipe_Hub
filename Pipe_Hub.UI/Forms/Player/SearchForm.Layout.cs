using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

public partial class SearchForm
{
    private Button ActionButton(string text, int width, DockStyle dock, Action click)
    {
        var button = new Button
        {
            Text = text, UseMnemonic = false, Dock = dock, Width = Px(width), Font = Fonts.Nav,
            ForeColor = FrostyTheme.Text, BackColor = FrostyTheme.StoreWishlist, Cursor = Cursors.Hand,
            FlatStyle = FlatStyle.Flat, AutoEllipsis = true, Height = Px(32)
        };
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = FrostyTheme.AccentDark;
        button.Click += (_, _) => click();
        return button;
    }

    private void BuildPage()
    {
        _column.BackColor = FrostyTheme.Panel;
        var header = new BufferedPanel { Dock = DockStyle.Top, Height = Px(64), Padding = new Padding(0, Px(16), 0, Px(16)) };
        header.Paint += (_, e) => FrostyTheme.DrawVerticalGradient(e.Graphics, header.ClientRectangle, FrostyTheme.SearchGlow, FrostyTheme.Panel);
        var home = ActionButton("‹  Cửa hàng", 110, DockStyle.Left, () => Shell?.OpenStorefrontPage());
        _keyword = ActionButton("", 250, DockStyle.Left, () => { SetSearchText(""); _txtSearch.Focus(); });
        _keyword.BackColor = FrostyTheme.SearchToolbar;
        _keyword.ForeColor = FrostyTheme.Accent;
        _keyword.Visible = false;
        _btnModeTable = ActionButton("Bảng", 75, DockStyle.Right, () => ChangeMode(true));
        _btnModeList = ActionButton("Danh sách ảnh", 135, DockStyle.Right, () => ChangeMode(false));
        header.Controls.AddRange([_keyword, home, _btnModeList, _btnModeTable]);
        if (_bestSellers) StyleSellerHeading(header, home);

        var results = new BufferedPanel { Dock = DockStyle.Fill, BackColor = FrostyTheme.Panel };
        var bar = new BufferedPanel { Dock = DockStyle.Top, Height = Px(48), Padding = new Padding(Px(8)), BackColor = FrostyTheme.SearchToolbar };
        var input = new BufferedPanel { Dock = DockStyle.Fill, BackColor = FrostyTheme.StoreSearch };
        _txtSearch.Font = Fonts.Body;
        input.Resize += (_, _) => input.Padding = new Padding(Px(8), Math.Max(0, (input.Height - _txtSearch.PreferredHeight) / 2), Px(5), 0);
        input.Controls.Add(_txtSearch);
        var go = ActionButton("Tìm kiếm", 100, DockStyle.Right, ApplySearch);
        go.ForeColor = FrostyTheme.Accent;
        _sort.Dock = DockStyle.Right;
        _sort.Width = Px(185);
        _sort.SetItems(["Độ liên quan", "Tên A → Z", "Giá tăng dần", "Giá giảm dần", "Nhiều đánh giá nhất", "Ngày phát hành", "Mức giảm cao nhất"]);
        var sortLabel = new Label { Text = "Xếp theo", Dock = DockStyle.Right, TextAlign = ContentAlignment.MiddleCenter,
            Width = Px(90), ForeColor = FrostyTheme.BuyBoxText };
        bar.Resize += (_, _) => sortLabel.Visible = bar.Width >= Px(610);
        bar.Controls.AddRange([input, go, sortLabel, _sort]);
        _txtSearch.TextChanged += (_, _) =>
        {
            if (_updating) return;
            if (_index == null)
            {
                _view = _view with { Keyword = _txtSearch.Text.Trim(), Page = 1, SelectedId = 0, Scroll = 0 };
                return;
            }
            _debounce.Debounce(() => { if (!IsDisposed) ApplySearch(); });
        };
        _txtSearch.KeyDown += (_, e) =>
        {
            if (e.KeyCode is not (Keys.Enter or Keys.Escape)) return;
            e.SuppressKeyPress = true;
            if (e.KeyCode == Keys.Escape) _txtSearch.Clear();
            ApplySearch();
        };
        var summary = new BufferedPanel { Dock = DockStyle.Top, Height = Px(38), Padding = new Padding(Px(9), Px(4), Px(4), Px(4)),
            BackColor = FrostyTheme.SearchResult };
        var reset = ActionButton("Xóa bộ lọc", 110, DockStyle.Right, () =>
            RestoreControls(new SearchView(_txtSearch.Text.Trim(), Table: _view.Table)
                { Sellers = _view.Sellers is { } s ? new SellerFilters(s.ChartOnly) : null }));
        if (_bestSellers)
        {
            summary.Height = Px(48);
            _count.Font = Fonts.Body;
            _txtSearch.PlaceholderText = "Nhập tên game hoặc nhãn";
        }
        summary.Controls.AddRange([_count, reset]);
        ConfigureGrid();
        _empty.BackColor = FrostyTheme.Panel;
        _empty.Font = Fonts.Section;
        results.Controls.AddRange([_list, _grid, _empty, BuildPaging(), summary, bar]);
        _column.Controls.AddRange([results, BuildFilterRail(), header]);
        if (_bestSellers) MountSellerPage();
        else Controls.AddRange([_info, _column]);
        foreach (var picker in new[] { _price, _genre, _language, _sort })
        {
            picker.Font = Fonts.Nav;
            picker.Changed += picker == _price ? ApplyPriceFilter : ApplySearch;
        }
        _sale.CheckedChanged += (_, _) => ApplySearch();
        _hideFree.CheckedChanged += (_, _) =>
        {
            // SyncSlider tự bỏ chọn khi chuyển sang Miễn phí.
            if (_price.Index != 4) ApplySearch();
        };
        _limit.Scroll += (_, _) =>
        {
            ReadOnlySpan<int> priceOptions = [4, 5, 1, 6, 7, 0];
            _price.SelectIndex(priceOptions[_limit.Value]);
            ApplyPriceFilter();
        };
    }

    private Panel BuildPaging()
    {
        var bottom = new BufferedPanel { Dock = DockStyle.Bottom, Height = Px(48), Padding = new Padding(0, Px(8), 0, Px(6)), BackColor = FrostyTheme.Panel };
        _prev = ActionButton("‹ Trước", 72, DockStyle.Left, () => GoToPage(-1));
        _next = ActionButton("Sau ›", 68, DockStyle.Left, () => GoToPage(1));
        _page.Width = Px(84);
        _detail = ActionButton("Chi tiết / Mua", 126, DockStyle.Right, () => OpenDetail(SelectedId()));
        _cart = ActionButton("Thêm vào giỏ hàng", 166, DockStyle.Right, () => _ = AddToCartAsync());
        _cart.BackColor = FrostyTheme.StoreCart;
        _cart.ForeColor = FrostyTheme.StoreWhite;
        _selected.Padding = new Padding(Px(8), 0, Px(4), 0);
        _selected.Font = Fonts.Caption;
        bottom.Resize += (_, _) =>
        {
            bool compact = bottom.Width < Px(666);
            _cart.Text = compact ? "Thêm vào giỏ" : "Thêm vào giỏ hàng";
            _cart.Width = Px(compact ? 120 : 166);
            _detail.Width = Px(compact ? 100 : 126);
        };
        bottom.Controls.AddRange([_selected, _next, _page, _prev, _detail, _cart]);
        return bottom;
    }

    private Panel BuildFilterRail()
    {
        var rail = new DarkScrollPanel
        {
            Dock = DockStyle.Right, Width = Px(310), Padding = new Padding(Px(14), 0, 0, 0),
            BackColor = FrostyTheme.Panel
        };
        var stack = new BufferedPanel { Dock = DockStyle.Top, Height = 1, BackColor = FrostyTheme.Panel };
        if (_bestSellers) _sellerRail = rail;
        int y = 0;
        void Place(Control control, int height, int inset = 0)
        {
            control.SetBounds(Px(inset), y, Math.Max(1, stack.Width - 2 * Px(inset)), Px(height));
            control.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            stack.Controls.Add(control);
            y += Px(height);
        }
        void Heading(string text)
        {
            Place(new Label { Text = text, BackColor = FrostyTheme.SearchFilterHeader, ForeColor = FrostyTheme.StoreWhite,
                TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(Px(10), 0, 0, 0) }, 32);
            y += Px(9);
        }

        Heading("Thu hẹp theo giá");
        _limit.BackColor = FrostyTheme.Panel;
        Place(_limit, 32, 8);
        _price.SetItems(["Giá bất kỳ", "Dưới 200.000đ", "200.000đ – 500.000đ", "Trên 500.000đ",
            "Miễn phí", "Dưới 100.000đ", "Đến 500.000đ", "Đến 1.000.000đ"]);
        Place(_price, 32, 8);
        y += Px(8);
        foreach (var box in new[] { _sale, _hideFree })
        {
            box.FlatStyle = FlatStyle.Flat;
            box.Cursor = Cursors.Hand;
            box.ForeColor = FrostyTheme.Text;
            Place(box, 30, 12);
        }
        y += Px(14);
        if (_bestSellers) AddSellerFilters(Place, Heading);
        Heading("Thu hẹp theo thể loại");
        Place(_genre, 32, 8);
        y += Px(18);
        Heading("Ngôn ngữ hỗ trợ");
        Place(_language, 32, 8);
        stack.Height = y + Px(16);
        rail.Controls.Add(stack);
        return rail;
    }

    private void ApplyPriceFilter()
    {
        SyncSlider();
        ApplySearch();
    }

    private void SyncSlider()
    {
        _limit.Value = _price.Index switch { 4 => 0, 5 => 1, 1 => 2, 2 or 6 => 3, 7 => 4, _ => 5 };
        _hideFree.Enabled = _price.Index != 4;
        if (!_hideFree.Enabled) _hideFree.Checked = false;
    }

    private void ConfigureGrid()
    {
        _grid.AllowUserToAddRows = _grid.AllowUserToDeleteRows = _grid.MultiSelect = _grid.RowHeadersVisible = false;
        _grid.ReadOnly = true;
        _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _grid.RowTemplate.Height = Px(32);
        _grid.ColumnHeadersHeight = Px(34);
        FrostyTheme.ApplyGrid(_grid);
        DarkScrollPanel.ApplyDarkScrollTheme(_grid);
        BuildGridColumns();
        foreach (DataGridViewColumn column in _grid.Columns) column.SortMode = DataGridViewColumnSortMode.Automatic;
        _grid.CellFormatting += (_, e) =>
        {
            if (e.ColumnIndex < 0 || e.Value is not decimal price) return;
            e.Value = FrostyTheme.FormatPrice(price);
            e.FormattingApplied = true;
        };
        _grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) OpenDetail(SelectedId()); };
        _grid.CurrentCellChanged += (_, _) =>
        {
            if (_view.Table && _grid.CurrentRow?.DataBoundItem is GameSearchDto game)
                _selected.Text = game.Title;
        };
    }

    private void FitColumn()
    {
        StopPreview();
        int inset = FrostyTheme.StoreInset(ClientSize.Width, DeviceDpi);
        if (_bestSellers)
        {
            inset = Math.Max(Px(16), (ClientSize.Width - 1500) / 2);
            int width = ClientSize.Width - 2 * inset;
            _sellerRail.Width = Math.Clamp(width * 27 / 100, Px(245), Px(405));
            _sellerHeading.Height = Math.Clamp(ClientSize.Height / 6, Px(92), Px(158));
        }
        Padding = new Padding(inset, 0, inset, 0);
        FitSellerPage();
    }

    private void BuildGridColumns()
    {
        _grid.Columns.Clear();
        _grid.AutoGenerateColumns = false;
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colId", DataPropertyName = "Id", Visible = false });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colTitle", HeaderText = "Tên game", DataPropertyName = "Title", FillWeight = 26 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Thể loại", DataPropertyName = "GenresText", FillWeight = 20 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "colPrice",
            HeaderText = "Giá gốc",
            DataPropertyName = "Price",
            FillWeight = 11,
            DefaultCellStyle = new DataGridViewCellStyle { Format = "N0", Alignment = DataGridViewContentAlignment.MiddleRight }
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "colSale",
            HeaderText = "Giá áp dụng",
            DataPropertyName = "SalePrice",
            FillWeight = 11,
            DefaultCellStyle = new DataGridViewCellStyle { Format = "N0", Alignment = DataGridViewContentAlignment.MiddleRight }
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Đánh giá",
            DataPropertyName = "SteamReviewCount",
            FillWeight = 12,
            DefaultCellStyle = new DataGridViewCellStyle { Format = "N0", Alignment = DataGridViewContentAlignment.MiddleRight }
        });
        // (Bỏ cột Trạng thái cho người chơi — trang Tìm kiếm không cần thông tin kiểm duyệt.)
    }
}
