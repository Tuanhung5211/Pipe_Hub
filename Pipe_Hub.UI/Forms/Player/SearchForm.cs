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
    internal SearchView CaptureView()
    {
        if (_index == null) return _view;
        // F5 hoặc rời trang khi bộ hẹn giờ chưa kịp lọc từ khóa mới.
        string keyword = _txtSearch.Text.Trim();
        bool changed = keyword != _view.Keyword;
        return _view with
        {
            Keyword = keyword, Page = changed ? 1 : _view.Page,
            SelectedId = changed ? 0 : SelectedId(),
            Scroll = changed ? 0 : -(_sellerBody ?? _list).AutoScrollPosition.Y,
            Sellers = ReadSellerFilters()
        };
    }

    public void SetSearchText(string text)
    {
        _txtSearch.Text = text;
        if (_index == null) _view = _view with { Keyword = text };
        else ApplySearch();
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
            var state = CaptureView();
            _index = new StoreSearch(games);
            _reviewCounts.Clear();
            static string[] Choices(IEnumerable<string> names) => names
                .Where(n => !string.IsNullOrWhiteSpace(n)).Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase).ToArray();
            _genre.SetItems(["Tất cả thể loại", .. Choices(games.SelectMany(g => g.GenreNames))], StoreCategory.DisplayName);
            var languages = Choices(games.SelectMany(g => g.LanguageNames));
            _language.SetItems([languages.Length > 0 ? "Tất cả ngôn ngữ" : "Chưa có dữ liệu ngôn ngữ", .. languages]);
            _language.Enabled = languages.Length > 0;
            RestoreControls(state);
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
        ShowResults(resultsChanged: true);
    }

    private void BindTable()
    {
        var now = DateTime.UtcNow;
        var items = _results.Select(g => new GameSearchDto
        {
            Id = g.Id, Title = g.Title, GenresText = string.Join(", ", g.GenreNames.Select(StoreCategory.DisplayName)),
            Price = g.Price, SalePrice = StoreSearch.Price(g, now), SteamReviewCount = g.SteamReviewCount
        }).ToList();
        _grid.DataSource = new SortableBindingList<GameSearchDto>(items);
    }

    private int TotalPages => Math.Max(1, (_results.Count + PageSize - 1) / PageSize);

    private void ChangeMode(bool table)
    {
        if (table == _view.Table) return;
        StopPreview();
        _view = _view with { SelectedId = SelectedId(), Table = table };
        ShowResults();
    }

    private void ShowResults(bool resultsChanged = false)
    {
        bool table = _view.Table;
        // Giữ thứ tự người dùng đã sắp xếp khi chỉ chuyển qua lại hai chế độ.
        if (resultsChanged && !table) _grid.DataSource = null;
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
            ClearRows();
            if (resultsChanged || _grid.DataSource == null) BindTable();
            FitSellerPage();
            SelectTableRow(_view.SelectedId);
        }
        else
        {
            int selected = _results.FindIndex(g => g.Id == _view.SelectedId);
            if (selected >= 0) _view = _view with { Page = selected / PageSize + 1 };
            RenderRows();
        }
    }

    private void SelectTableRow(int gameId)
    {
        if (_grid.Rows.Count == 0 || _grid.DataSource is not SortableBindingList<GameSearchDto> items) return;

        // Tìm trên dữ liệu theo thứ tự hiện tại của bảng. Nếu game đã mất, chọn dòng đầu.
        int index = 0;
        if (gameId != 0)
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].Id != gameId) continue;
                index = i;
                break;
            }
        }
        _grid.CurrentCell = _grid.Rows[index].Cells["colTitle"];
        _selected.Text = items[index].Title;
    }

    private void GoToPage(int step)
    {
        _view = _view with { Page = Math.Clamp(_view.Page + step, 1, TotalPages), Scroll = 0, SelectedId = 0 };
        RenderRows();
    }

    private void ClearRows()
    {
        foreach (var row in _rows) row.Dispose();
        _rows.Clear();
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
            ClearRows();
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
