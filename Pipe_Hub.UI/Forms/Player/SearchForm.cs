using Microsoft.Extensions.DependencyInjection;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;
using Pipe_Hub.UI.Forms.Main;

namespace Pipe_Hub.UI.Forms.Player;

/// <summary>Trang kết quả dùng chung cho ô tìm tại cửa hàng và menu Tìm kiếm game.</summary>
public partial class SearchForm : Form
{
    private const int PageSize = 20;
    private readonly IGameService _gameService;
    private readonly IReviewService _reviews;
    private readonly IServiceProvider _services;
    private readonly ImageCache _cache = new();
    private readonly DebounceTimer _debounce = new(220);
    private readonly HoverTrailerPlayer _player = new();
    private readonly System.Windows.Forms.Timer _delay = new() { Interval = 300 };
    private readonly System.Windows.Forms.Timer _watch = new() { Interval = 100 };
    private readonly GameHoverInfo _info = new() { Visible = false };
    private readonly Dictionary<int, (int Positive, int Total)> _reviewCounts = [];
    private SearchResultRow? _hover;
    private readonly List<SearchResultRow> _rows = [];
    private StoreSearch? _index;
    private SearchView _view = new("");
    private List<GameDto> _results = [];
    private int _version;
    private bool _updating;

    private readonly BufferedPanel _column = new() { Dock = DockStyle.Fill };
    private readonly DarkScrollPanel _list = new() { Dock = DockStyle.Fill, BackColor = FrostyTheme.Panel };
    private readonly DataGridView _grid = new() { Dock = DockStyle.Fill, Visible = false };
    private readonly TextBox _txtSearch = new()
    {
        Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, BackColor = FrostyTheme.StoreSearch,
        ForeColor = FrostyTheme.StoreWhite, PlaceholderText = "Tên game, thể loại, nhãn hoặc nhà phát hành",
        AccessibleName = "Từ khóa tìm kiếm"
    };
    private readonly Label _count = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, UseMnemonic = false };
    private readonly Label _page = new() { Dock = DockStyle.Left, TextAlign = ContentAlignment.MiddleCenter };
    private readonly Label _selected = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, UseMnemonic = false };
    private readonly Label _empty = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Text = "Đang tải kết quả…" };
    private readonly CheckBox _sale = new() { Text = "Giảm giá và sự kiện" };
    private readonly CheckBox _hideFree = new() { Text = "Ẩn game miễn phí" };
    private readonly TrackBar _limit = new() { TickStyle = TickStyle.None, Minimum = 0, Maximum = 5, Value = 5, AutoSize = false, AccessibleName = "Mức giá tối đa" };
    private readonly StorePicker _sort = new("Sắp xếp");
    private readonly StorePicker _genre = new("Thể loại");
    private readonly StorePicker _language = new("Ngôn ngữ");
    private readonly StorePicker _price = new("Khoảng giá");
    private Button _keyword = null!, _btnModeList = null!, _btnModeTable = null!;
    private Button _prev = null!, _next = null!, _detail = null!, _cart = null!;
    private int Px(int n) => FrostyTheme.StorePixels(n, DeviceDpi);
    private FrostyTheme.StoreFonts Fonts => FrostyTheme.StoreText(DeviceDpi);
    private MainForm? Shell => TopLevelControl as MainForm;

    public SearchForm(IGameService gameService, IReviewService reviewService,
        IServiceProvider serviceProvider, string? initialKeyword = null, bool bestSellers = false)
    {
        _gameService = gameService;
        _reviews = reviewService;
        _services = serviceProvider;
        _view = new SearchView(initialKeyword ?? "");
        _bestSellers = bestSellers;
        Text = bestSellers ? "Bán chạy nhất" : "Kết quả tìm kiếm";
        Tag = FrostyTheme.StoreStyled;
        AutoScaleMode = AutoScaleMode.None;
        Font = Fonts.Body;
        ForeColor = FrostyTheme.Text;
        BackColor = FrostyTheme.Panel;
        DoubleBuffered = true;
        ClientSize = new Size(1280, 760);
        SuspendLayout();
        BuildPage();
        ResumeLayout();
        Load += async (_, _) => await ReloadAsync();
        Resize += (_, _) => FitColumn();
        DpiChangedAfterParent += (_, _) => FitColumn();
        FitColumn();
        _list.Resize += (_, _) => SizeRows();
        _list.Scroll += (_, _) => StopPreview();
        _list.MouseWheel += (_, _) => StopPreview();
        _delay.Tick += (_, _) => Preview();
        _watch.Tick += (_, _) => { if (!StillHovering()) StopPreview(); };
        VisibleChanged += (_, _) => { if (!Visible) StopPreview(); };
        this.RegisterShortcut(Keys.Control | Keys.F, () =>
        {
            if (_sellerBody != null) _sellerBody.AutoScrollPosition = Point.Empty;
            _txtSearch.Focus();
            _txtSearch.SelectAll();
        });
        this.RegisterShortcut(Keys.F5, async () => await ReloadAsync());
    }

    internal void Restore(SearchView view) => _view = view;
    internal SearchView CaptureView() => _index == null ? _view : _view with
    {
        Keyword = _txtSearch.Text.Trim(), SelectedId = SelectedId(),
        Scroll = -(_sellerBody ?? _list).AutoScrollPosition.Y, Sellers = ReadSellerFilters()
    };

    public void SetSearchText(string text)
    {
        _txtSearch.Text = text;
        if (_index == null) _view = _view with { Keyword = text };
        else ApplySearch();
    }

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
            picker.Changed += ApplySearch;
        }
        _sale.CheckedChanged += (_, _) => ApplySearch();
        _hideFree.CheckedChanged += (_, _) => ApplySearch();
        _price.Changed += SyncSlider;
        _limit.Scroll += (_, _) =>
        {
            _price.SelectIndex(new[] { 4, 5, 1, 6, 7, 0 }[_limit.Value]);
            ApplySearch();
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
        _grid.SelectionChanged += (_, _) =>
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

    private async Task ReloadAsync()
    {
        int version = ++_version;
        _debounce.Cancel();
        StopPreview();
        await this.RunSafeAsync(async () =>
        {
            var games = await _gameService.GetAllVisibleAsync();
            if (IsDisposed || version != _version) return;
            if (_bestSellers)
            {
                var library = await _services.GetRequiredService<ILibraryService>().GetMyLibraryAsync();
                if (IsDisposed || version != _version) return;
                var wishlist = await _services.GetRequiredService<IWishlistService>().GetMyWishlistAsync();
                if (IsDisposed || version != _version) return;
                _catalog = new SellerCatalog(games, library.Select(g => g.GameId), wishlist.Select(g => g.GameId));
            }
            _index = new StoreSearch(games);
            _reviewCounts.Clear();
            static string[] Choices(IEnumerable<string> names) => names
                .Where(n => !string.IsNullOrWhiteSpace(n)).Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase).ToArray();
            _genre.SetItems(["Tất cả thể loại", .. Choices(games.SelectMany(g => g.GenreNames))], StoreCategory.DisplayName);
            var languages = Choices(games.SelectMany(g => g.LanguageNames));
            _language.SetItems([languages.Length > 0 ? "Tất cả ngôn ngữ" : "Chưa có dữ liệu ngôn ngữ", .. languages]);
            _language.Enabled = languages.Length > 0;
            RestoreControls(_view);
        });
    }

    private void RestoreControls(SearchView state)
    {
        _updating = true;
        try
        {
            _txtSearch.Text = state.Keyword;
            _genre.SelectValue(state.Genre);
            _language.SelectValue(state.Language);
            _price.SelectIndex(state.Price);
            _sort.SelectIndex(state.Sort);
            _sale.Checked = state.SaleOnly;
            _hideFree.Checked = state.HideFree;
            SyncSlider();
            _view = state;
            if (state.Sellers is { } filters) RestoreSellerFilters(filters);
        }
        finally { _updating = false; }
        ApplySearch(state.Page, state.Scroll, state.SelectedId);
    }

    private void ApplySearch()
    {
        int scroll = _sellerBody != null && _sellerRail.ContainsFocus ? -_sellerBody.AutoScrollPosition.Y : 0;
        ApplySearch(1, scroll, 0);
    }

    private void ApplySearch(int page, int scroll, int selectedId)
    {
        if (_updating || IsDisposed) return;
        _debounce.Cancel();
        StopPreview();
        _view = new SearchView(_txtSearch.Text.Trim(), _genre.Value, _language.Value, _price.Index,
            _sale.Checked, _hideFree.Checked && _price.Index != 4, _sort.Index, page, _view.Table, scroll, selectedId)
            { Sellers = ReadSellerFilters() };
        if (_index == null) return;
        _results = _index.Find(_view);
        if (_catalog != null && _view.Sellers is { } sellers)
            _results = _catalog.Filter(_results, sellers);
        _view = _view with { Page = Math.Clamp(page, 1, TotalPages) };
        _keyword.Visible = _view.Keyword.Length > 0;
        _keyword.Text = $"“{_view.Keyword}”   ×";
        _keyword.Width = Math.Clamp(TextRenderer.MeasureText(_keyword.Text, _keyword.Font).Width + Px(28), Px(76), Px(350));
        _count.Text = $"{_results.Count:N0} kết quả" + (_view.Keyword.Length == 0 ? " trong cửa hàng" : $" cho “{_view.Keyword}”");
        if (_bestSellers)
        {
            _sellerHeading.Invalidate();
            _keyword.Visible = false;
            if (_view.Sort == 0 && _view.Keyword.Length == 0) _count.Text += "    ·    Xếp theo lượt đánh giá";
        }
        _empty.Text = "Không tìm thấy game phù hợp.\nThử từ khóa khác hoặc xóa bộ lọc.";
        var now = DateTime.UtcNow;
        var items = _results.Select(g => new GameSearchDto
        {
            Id = g.Id, Title = g.Title, GenresText = string.Join(", ", g.GenreNames.Select(StoreCategory.DisplayName)),
            Price = g.Price, SalePrice = StoreSearch.Price(g, now), SteamReviewCount = g.SteamReviewCount
        }).ToList();
        _grid.DataSource = new SortableBindingList<GameSearchDto>(items);
        ChangeMode(_view.Table);
    }

    private int TotalPages => Math.Max(1, (_results.Count + PageSize - 1) / PageSize);

    private void ChangeMode(bool table)
    {
        StopPreview();
        if (table != _view.Table)
            _view = _view with { SelectedId = SelectedId(), Table = table };
        _grid.Visible = table && _results.Count > 0;
        _list.Visible = !table && _results.Count > 0;
        _empty.Visible = _results.Count == 0;
        _btnModeList.BackColor = table ? FrostyTheme.SearchToolbar : FrostyTheme.StoreTab;
        _btnModeTable.BackColor = table ? FrostyTheme.StoreTab : FrostyTheme.SearchToolbar;
        _btnModeTable.ForeColor = table ? FrostyTheme.Accent : FrostyTheme.Text;
        _btnModeList.ForeColor = table ? FrostyTheme.Text : FrostyTheme.Accent;
        _detail.Enabled = _cart.Enabled = _results.Count > 0;
        _prev.Visible = _next.Visible = _page.Visible = !table;
        _selected.Text = "";
        if (table)
        {
            FitSellerPage();
            foreach (DataGridViewRow row in _grid.Rows)
                if (row.DataBoundItem is GameSearchDto game && game.Id == _view.SelectedId)
                {
                    _grid.CurrentCell = row.Cells[1];
                    break;
                }
            _selected.Text = (_grid.CurrentRow?.DataBoundItem as GameSearchDto)?.Title ?? "";
        }
        else
        {
            int selected = _results.FindIndex(g => g.Id == _view.SelectedId);
            if (selected >= 0) _view = _view with { Page = selected / PageSize + 1 };
            RenderRows();
        }
    }

    private void GoToPage(int step)
    {
        _view = _view with { Page = Math.Clamp(_view.Page + step, 1, TotalPages), Scroll = 0, SelectedId = 0 };
        RenderRows();
    }

    private void RenderRows()
    {
        StopPreview();
        _page.Text = $"{_view.Page} / {TotalPages}";
        _prev.Enabled = _view.Page > 1;
        _next.Enabled = _view.Page < TotalPages;
        _list.SuspendLayout();
        try
        {
            _list.AutoScrollPosition = Point.Empty;
            foreach (var old in _rows) old.Dispose();
            _rows.Clear();
            int i = 0;
            foreach (var game in _results.Skip((_view.Page - 1) * PageSize).Take(PageSize))
            {
                var row = new SearchResultRow(game, _cache, sellers: _catalog);
                row.SetBounds(0, i++ * RowStep, ListWidth, RowStep - Px(5));
                row.Click += (_, _) => OpenDetail(game.Id);
                row.Enter += (_, _) => SelectRow(row);
                row.MouseEnter += (_, _) =>
                {
                    StopPreview();
                    _hover = row;
                    _delay.Start();
                    _watch.Start();
                };
                row.MouseLeave += (_, _) => { if (_hover == row && !StillHovering()) StopPreview(); };
                _list.Controls.Add(row);
                _rows.Add(row);
            }
        }
        finally { _list.ResumeLayout(true); }
        SizeRows();
        var selected = _rows.FirstOrDefault(r => r.Game.Id == _view.SelectedId) ?? _rows.FirstOrDefault();
        if (selected != null) SelectRow(selected);
        FitSellerPage();
        (_sellerBody ?? _list).AutoScrollPosition = new Point(0, _results.Count == 0 ? 0 : _view.Scroll);
        _ = LoadReviewsAsync(_rows.ToArray());
    }

    private int ListWidth => Math.Max(1, _list.ClientSize.Width - Px(3));
    private int RowStep => _bestSellers ? Math.Clamp(_column.Width * 64 / 1000, Px(76), Px(96)) : Px(77);
    private void SizeRows()
    {
        int y = _list.AutoScrollPosition.Y;
        int step = RowStep;
        foreach (var row in _rows)
        {
            if (!row.IsDisposed) row.SetBounds(0, y, ListWidth, step - Px(5));
            y += step;
        }
    }

    private void SelectRow(SearchResultRow row)
    {
        _view = _view with { SelectedId = row.Game.Id };
        _selected.Text = row.Game.Title;
        foreach (var item in _rows) item.SetSelected(item == row);
    }

    private async Task LoadReviewsAsync(SearchResultRow[] rows)
    {
        foreach (var row in rows)
        {
            if (IsDisposed || row.IsDisposed) return;
            int id = row.Game.Id;
            if (row.Game.SteamReviewCount > 0 && SteamMeta.TryGetPositiveRatio(row.Game.FrostyKey, out _)) continue;
            if (!_reviewCounts.TryGetValue(id, out var counts))
            {
                try
                {
                    var reviews = await _reviews.GetByGameAsync(id);
                    if (IsDisposed || row.IsDisposed) return;
                    counts = (reviews.Count(r => r.IsRecommended == true), reviews.Count);
                    _reviewCounts[id] = counts;
                }
                catch { continue; }
            }
            row.SetSampleReviews(counts.Positive, counts.Total);
        }
    }

    private void BuildGridColumns()
    {
        _grid.Columns.Clear();
        _grid.AutoGenerateColumns = false;
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colId", DataPropertyName = "Id", Visible = false });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Tên game", DataPropertyName = "Title", FillWeight = 26 });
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


    private bool StillHovering() => _hover is { IsDisposed: false, Visible: true } row && Visible &&
        TopLevelControl is Form { ContainsFocus: true } &&
        row.RectangleToScreen(row.ClientRectangle).Contains(Cursor.Position) &&
        _list.RectangleToScreen(_list.ClientRectangle).Contains(Cursor.Position) &&
        (_sellerBody == null || _sellerBody.RectangleToScreen(_sellerBody.ClientRectangle).Contains(Cursor.Position));

    private void Preview()
    {
        _delay.Stop();
        if (!StillHovering() || _hover is not { } row) { StopPreview(); return; }
        SelectRow(row);
        _info.ShowBeside(row.Game, row.RectangleToScreen(row.ClientRectangle));
        _ = _player.PlayAsync(row, row.CoverBounds, row.Game);
    }

    private void StopPreview()
    {
        if (_hover == null) return;
        _hover = null;
        _info.Visible = false;
        _delay.Stop();
        _watch.Stop();
        _player.Stop();
    }

    private int SelectedId() => _view.Table ? (_grid.CurrentRow?.DataBoundItem as GameSearchDto)?.Id ?? 0 : _view.SelectedId;

    private void OpenDetail(int id)
    {
        if (!_results.Any(g => g.Id == id)) return;
        StopPreview();
        if (Shell is { } main)
        {
            _view = _view with { SelectedId = id };
            main.OpenGameDetailPage(id);
            return;
        }
        using var detail = ActivatorUtilities.CreateInstance<GameDetailForm>(_services, id);
        detail.ShowDialog(this);
    }

    private async Task AddToCartAsync()
    {
        int id = SelectedId();
        if (!_results.Any(g => g.Id == id)) return;
        StopPreview();
        await this.RunSafeAsync(async () =>
        {
            var game = await _gameService.GetByIdAsync(id);
            if (IsDisposed) return;
            using var cart = ActivatorUtilities.CreateInstance<CartForm>(_services);
            if (!await cart.AddGameAsync(game) || IsDisposed) return;
            if (Shell is { } main) main.OpenCartPage();
            else cart.ShowDialog(this);
        });
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            ++_version;
            StopPreview();
            _delay.Dispose();
            _watch.Dispose();
            _player.Dispose();
            _debounce.Dispose();
            _cache.Dispose();
        }
        base.Dispose(disposing);
    }

}
