using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Forms.Main;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

internal sealed record CategoryView(string Name, string Search = "", int Filter = 0, int Page = 0, int Scroll = 0);

internal sealed class StoreCategoryForm : Form
{
    private const int PageSize = 12;
    private readonly ImageCache _cache = new(48);
    private readonly HoverTrailerPlayer _player = new();
    private readonly System.Windows.Forms.Timer _delay = new() { Interval = 300 };
    private readonly System.Windows.Forms.Timer _watch = new() { Interval = 100 };
    private readonly DebounceTimer _typing = new(220);
    private readonly DarkScrollPanel _scroll = new() { Dock = DockStyle.Fill };
    private readonly BufferedPanel _page = new() { Dock = DockStyle.Top, BackColor = FrostyTheme.Panel };
    private readonly StoreGenreStrip _strip;
    private readonly DealsGridControl _grid = new() { ShowTitles = true };
    private readonly Label _heading = new() { AutoEllipsis = true, UseMnemonic = false };
    private readonly Label _summary = new() { TextAlign = ContentAlignment.MiddleLeft };
    private readonly TextBox _search = new()
    {
        BorderStyle = BorderStyle.None, PlaceholderText = "Tìm trong danh mục", AccessibleName = "Tìm trong danh mục",
        BackColor = FrostyTheme.StoreSearch, ForeColor = FrostyTheme.StoreWhite
    };
    private readonly BufferedPanel _searchBox = new() { BackColor = FrostyTheme.StoreSearch };
    private readonly Button _home = ActionButton("‹  Cửa hàng");
    private readonly Button _prev = ActionButton("‹  Trang trước");
    private readonly Button _next = ActionButton("Trang sau  ›");
    private readonly Button _reset = ActionButton("Xóa bộ lọc");
    private readonly Button[] _filters = new[] { "Phổ biến", "Đang giảm giá", "Miễn phí", "Giá thấp nhất" }
        .Select(ActionButton).ToArray();
    private readonly MainForm _main;
    private List<StoreCategory> _categories = [];
    private CategoryView _view;
    private GameDto? _hover;
    private Rectangle _cell;
    private bool _binding;
    private int Px(int value) => FrostyTheme.StorePixels(value, DeviceDpi);

    private static Button ActionButton(string text)
    {
        var button = new Button
        {
            Text = text, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
            ForeColor = FrostyTheme.StoreWhite, BackColor = FrostyTheme.StoreWishlist
        };
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = FrostyTheme.AccentDark;
        return button;
    }

    public StoreCategoryForm(MainForm main, IGameService service, CategoryView view)
    {
        _main = main;
        _view = view;
        AutoScaleMode = AutoScaleMode.None;
        Tag = FrostyTheme.StoreStyled;
        _strip = new StoreGenreStrip(_cache);
        _heading.ForeColor = FrostyTheme.StoreWhite;
        _summary.ForeColor = FrostyTheme.Text;
        _scroll.BackColor = FrostyTheme.Panel;
        _searchBox.Controls.Add(_search);
        _page.Controls.AddRange([_home, _heading, _searchBox, _strip, _grid, _summary, _reset, _prev, _next, .. _filters]);
        _scroll.Controls.Add(_page);
        Controls.Add(_scroll);
        _home.Click += (_, _) => main.OpenStorefrontPage();
        _strip.Selected += name => SelectCategory(new CategoryView(name));
        _search.TextChanged += (_, _) =>
        {
            if (!_binding) _typing.Debounce(() =>
            {
                if (!IsDisposed && _view.Search != _search.Text) RefreshResults(0);
            });
        };
        for (int i = 0; i < _filters.Length; i++)
        {
            int filter = i;
            _filters[i].Click += (_, _) => { _view = _view with { Filter = filter }; RefreshResults(0); };
        }
        _reset.Click += (_, _) => SelectCategory(new CategoryView(_view.Name));
        _prev.Click += (_, _) => RefreshResults(_view.Page - 1);
        _next.Click += (_, _) => RefreshResults(_view.Page + 1);
        _grid.GameClicked += game => main.OpenGameDetailPage(game.Id);
        _grid.CellHovered += (game, rect) =>
        {
            if (ReferenceEquals(_hover, game) && _cell == rect) return;
            if (game == null && StillHovering()) return;
            StopPreview();
            if (game == null) return;
            _hover = game;
            _cell = rect;
            _delay.Start();
            _watch.Start();
        };
        _watch.Tick += (_, _) => { if (!StillHovering()) StopPreview(); };
        _delay.Tick += (_, _) =>
        {
            _delay.Stop();
            if (_hover is not null && StillHovering())
                _ = _player.PlayAsync(_grid, _grid.ImageBounds(_grid.RectangleToClient(_cell)), _hover);
            else StopPreview();
        };
        _page.LocationChanged += (_, _) => StopPreview();
        _scroll.ClientSizeChanged += (_, _) => FitPage();
        VisibleChanged += (_, _) => { if (!Visible) StopPreview(); };
        _summary.Text = "Đang tải danh mục…";
        _prev.Visible = _next.Visible = _reset.Visible = false;
        Load += async (_, _) => await this.RunSafeAsync(async () =>
        {
            var games = await service.GetAllVisibleAsync();
            if (IsDisposed) return;
            Bind(games);
        });
        FitPage();
    }

    internal CategoryView CaptureView() => _categories.Count == 0 ? _view :
        _view with { Search = _search.Text, Scroll = -_scroll.AutoScrollPosition.Y };

    internal void Bind(IEnumerable<GameDto> games)
    {
        _categories = StoreCategory.Build(games);
        _strip.BindCategories(_categories);
        SelectCategory(_view);
        _scroll.AutoScrollPosition = new Point(0, _view.Scroll);
    }

    private void SelectCategory(CategoryView view)
    {
        _view = view;
        _binding = true;
        _search.Text = view.Search;
        _binding = false;
        _strip.SelectCategory(view.Name);
        _heading.Text = Text = view.Name;
        RefreshResults(view.Page);
    }

    private void RefreshResults(int page)
    {
        StopPreview();
        var category = _categories.FirstOrDefault(c => c.Name == _view.Name);
        var term = _search.Text.Trim();
        var now = DateTime.UtcNow;
        var matches = (category?.Games ?? []).Where(g => g.Title.Contains(term, StringComparison.OrdinalIgnoreCase))
            .Select(g => g.SalePrice.HasValue && (g.SaleStartAt > now || g.SaleEndAt < now)
                ? g with { SalePrice = null } : g);
        static decimal Price(GameDto g) => Math.Min(g.Price, g.SalePrice ?? g.Price);
        var results = (_view.Filter switch
        {
            1 => matches.Where(g => Price(g) < g.Price),
            2 => matches.Where(g => Price(g) == 0),
            3 => matches.OrderBy(Price),
            _ => matches
        }).ToList();
        int pages = Math.Max(1, (results.Count + PageSize - 1) / PageSize);
        page = Math.Clamp(page, 0, pages - 1);
        _view = _view with { Page = page, Search = _search.Text };
        for (int i = 0; i < _filters.Length; i++)
        {
            _filters[i].BackColor = i == _view.Filter ? FrostyTheme.StoreAction : FrostyTheme.StoreWishlist;
            _filters[i].ForeColor = i == _view.Filter ? FrostyTheme.StorePrice : FrostyTheme.StoreWhite;
        }
        _prev.Visible = _next.Visible = pages > 1;
        _prev.Enabled = page > 0;
        _next.Enabled = page + 1 < pages;
        _reset.Visible = term.Length > 0 || _view.Filter != 0;
        _summary.Text = results.Count == 0 ? "Không có trò chơi phù hợp."
            : $"{results.Count} trò chơi    ·    Trang {page + 1}/{pages}";
        _grid.Bind(results.Skip(page * PageSize).Take(PageSize).ToList(), _cache);
        _scroll.AutoScrollPosition = Point.Empty;
        FitPage();
    }

    private bool _fitting;
    private void FitPage()
    {
        if (_fitting || _scroll.Width < 200) return;
        _fitting = true;
        try
        {
            StopPreview();
            int left = FrostyTheme.StoreInset(_scroll.Width, DeviceDpi);
            int width = _scroll.Width - left * 2;
            int right = left + width, gap = Px(8), h = Px(34);
            var fonts = FrostyTheme.StoreText(DeviceDpi);
            foreach (var button in _filters.Concat([_home, _reset, _prev, _next])) button.Font = fonts.Nav;
            _heading.Font = fonts.DetailTitle;
            _summary.Font = _search.Font = fonts.Body;
            _home.SetBounds(left, Px(14), Px(120), h);
            _heading.SetBounds(left, _home.Bottom + gap, width - Px(310), Px(48));
            _searchBox.SetBounds(right - Px(288), _heading.Top + gap, Px(288), h);
            _search.SetBounds(gap, Math.Max(0, (h - _search.PreferredHeight) / 2), _searchBox.Width - gap * 2, h);
            _strip.SetBounds(0, _heading.Bottom, _scroll.Width, _strip.Fit(left, width));
            int y = _strip.Bottom + Px(16), x = left;
            foreach (var button in _filters)
            {
                int w = TextRenderer.MeasureText(button.Text, button.Font).Width + Px(26);
                button.SetBounds(x, y, w, h);
                x += w + gap;
            }
            _reset.SetBounds(right - Px(118), y, Px(118), h);
            _summary.SetBounds(left, y + h + gap, width - Px(295), h);
            _next.SetBounds(right - Px(130), _summary.Top, Px(130), h);
            _prev.SetBounds(_next.Left - gap - Px(130), _summary.Top, Px(130), h);
            _grid.SetBounds(left, _summary.Bottom + gap, width, _grid.PreferredHeightForWidth(width));
            _page.Height = _grid.Bottom + Px(30);
        }
        finally { _fitting = false; }
    }

    private bool StillHovering() => _hover != null && Visible && _main.ContainsFocus &&
        _cell.Contains(Cursor.Position) && _scroll.RectangleToScreen(_scroll.ClientRectangle).Contains(Cursor.Position);

    private void StopPreview()
    {
        if (_hover == null) return;
        _delay.Stop();
        _watch.Stop();
        _hover = null;
        _player.Stop();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            StopPreview();
            _delay.Dispose();
            _watch.Dispose();
            _typing.Dispose();
            _player.Dispose();
            _cache.Dispose();
        }
        base.Dispose(disposing);
    }
}
