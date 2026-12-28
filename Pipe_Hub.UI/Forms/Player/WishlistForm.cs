using Microsoft.Extensions.DependencyInjection;
using Pipe_Hub.BLL.Common;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Forms.Main;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

internal sealed record WishlistView(string Query, int Filter, int Sort, int GameId, int Scroll);

public class WishlistForm : Form
{
    private readonly IWishlistService _wishlist;
    private readonly IGameService _games;
    private readonly IReviewService _reviews;
    private readonly IServiceProvider _services;
    private readonly ImageCache _cache = new(80);
    private readonly DebounceTimer _delay = new(160);
    private readonly TextBox _search;
    private readonly DarkChoiceBox _filter;
    private readonly DarkChoiceBox _sort;
    private readonly TableLayoutPanel _toolbar;
    private readonly Label _count;
    private readonly Label _empty;
    private readonly Panel _emptyPanel;
    private readonly FrostyButton _emptyAction;
    private readonly FrostyButton _reset;
    private readonly FrostyButton _cart;
    private readonly DarkScrollPanel _list = new() { Dock = DockStyle.Fill, BackColor = FrostyTheme.Panel };
    private readonly List<WishEntry> _entries = [];
    private readonly Dictionary<int, (int Positive, int Total)> _ratings = [];
    private bool _busy, _loaded, _restoring;
    private int _selected;
    private int _restoreScroll;
    private MainForm? Shell => TopLevelControl as MainForm;
    private int Px(int n) => FrostyTheme.StorePixels(n, DeviceDpi);
    private FrostyTheme.StoreFonts Fonts => FrostyTheme.StoreText(DeviceDpi);

    public WishlistForm(IWishlistService wishlistService, IGameService gameService, IReviewService reviewService,
        IServiceProvider serviceProvider)
    {
        _wishlist = wishlistService;
        _games = gameService;
        _reviews = reviewService;
        _services = serviceProvider;
        Text = "Danh sách yêu thích";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(1280, 760);
        MinimumSize = new Size(900, 520);
        AutoScaleMode = AutoScaleMode.None;
        FrostyTheme.Apply(this);

        var page = new BufferedPanel { Dock = DockStyle.Fill, BackColor = FrostyTheme.Panel, Tag = FrostyTheme.StoreStyled };
        var header = new Panel { Dock = DockStyle.Top, Height = Px(92), Padding = new Padding(0, Px(24), 0, Px(26)) };
        var title = new Label { Dock = DockStyle.Fill, Text = Text, Font = Fonts.DetailTitle,
            TextAlign = ContentAlignment.MiddleLeft, ForeColor = FrostyTheme.StoreWhite, AutoEllipsis = true };
        var refresh = new FrostyButton { Dock = DockStyle.Right, Width = Px(108), Text = "Làm mới", Font = Fonts.Nav };
        refresh.Click += async (_, _) => await ReloadAsync();
        _cart = new FrostyButton(primary: true, buy: true) { Dock = DockStyle.Right, Width = Px(166), Text = "Giỏ hàng", Font = Fonts.Nav };
        _cart.Click += async (_, _) => await OpenCartAsync();
        header.Controls.AddRange([title, refresh, new Panel { Dock = DockStyle.Right, Width = Px(10) }, _cart]);

        _toolbar = new TableLayoutPanel
        {
            Dock = DockStyle.Top, Height = Px(62), Padding = new Padding(Px(10), Px(8), Px(10), Px(8)),
            ColumnCount = 4, RowCount = 1, BackColor = FrostyTheme.SearchToolbar
        };
        _toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (var width in new[] { 208, 216, 126 })
            _toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Px(width)));
        _search = new TextBox
        {
            PlaceholderText = "Tìm tên game, thể loại, nhà phát hành", AccessibleName = "Tìm trong Yêu thích",
            Dock = DockStyle.Top, Margin = new Padding(0, Px(9), Px(12), 0),
            BackColor = FrostyTheme.StoreSearch, ForeColor = FrostyTheme.StoreWhite,
            BorderStyle = BorderStyle.FixedSingle, Font = Fonts.Body
        };
        _filter = Choice("Lọc game", "Tất cả game", "Đang giảm giá", "Miễn phí", "Có thể thêm vào giỏ",
            "Trong giỏ hàng", "Đã sở hữu", "Đơn chờ xác nhận", "Hết mã hoặc ngừng bán");
        _sort = Choice("Sắp xếp", "Mới thêm gần đây", "Thêm lâu nhất", "Giá thấp đến cao", "Giá cao đến thấp",
            "Giảm nhiều nhất", "Tên game A – Z");
        _reset = new FrostyButton { Dock = DockStyle.Fill, Text = "Xóa bộ lọc", Font = Fonts.Nav };
        _reset.Click += (_, _) => ResetFilters();
        _toolbar.Controls.Add(_search, 0, 0);
        _toolbar.Controls.Add(_filter, 1, 0);
        _toolbar.Controls.Add(_sort, 2, 0);
        _toolbar.Controls.Add(_reset, 3, 0);

        _count = new Label { Dock = DockStyle.Top, Height = Px(46), Font = Fonts.Body, ForeColor = FrostyTheme.TextMuted,
            Text = "Đang tải danh sách…", TextAlign = ContentAlignment.MiddleLeft };
        _empty = new Label { Dock = DockStyle.Top, Height = Px(92), Font = Fonts.Section, ForeColor = FrostyTheme.Text,
            TextAlign = ContentAlignment.MiddleCenter, Visible = false };
        _emptyAction = new FrostyButton(secondary: true) { Text = "Về cửa hàng", Width = Px(190), Height = Px(40), Font = Fonts.Nav };
        _emptyPanel = new Panel { Dock = DockStyle.Fill, Visible = false };
        _emptyPanel.Controls.AddRange([_emptyAction, _empty]);
        _emptyPanel.Resize += (_, _) => _emptyAction.Location = new Point((_emptyPanel.Width - _emptyAction.Width) / 2, _empty.Bottom);
        _emptyAction.Click += async (_, _) =>
        {
            if (_entries.Count != 0) ResetFilters();
            else if (Shell is { } shell) shell.OpenStorefrontPage();
            else await ShowPageAsync<StorefrontForm>();
        };
        page.Controls.AddRange([_list, _emptyPanel, _count, _toolbar, header]);
        Controls.Add(page);
        void Fit() => Padding = new Padding(FrostyTheme.StoreInset(ClientSize.Width, DeviceDpi), 0,
            FrostyTheme.StoreInset(ClientSize.Width, DeviceDpi), Px(12));
        ClientSizeChanged += (_, _) => Fit();
        Fit();
        _search.TextChanged += (_, _) =>
        {
            if (!_restoring && _loaded) _delay.Debounce(() => Render(0));
        };
        _filter.SelectedIndexChanged += (_, _) => ApplyFilter();
        _sort.SelectedIndexChanged += (_, _) => ApplyFilter();
        this.RegisterShortcut(Keys.Control | Keys.F, () => { _search.Focus(); _search.SelectAll(); });
        this.RegisterShortcut(Keys.F5, async () => await ReloadAsync());
        Load += async (_, _) => await ReloadAsync();
    }

    private DarkChoiceBox Choice(string label, params string[] choices)
    {
        var box = new DarkChoiceBox
        {
            DarkFrame = true, AccessibleName = label, Dock = DockStyle.Top, Margin = new Padding(0, Px(8), Px(12), 0),
            DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, Font = Fonts.Body,
            BackColor = FrostyTheme.StoreWishlist, ForeColor = FrostyTheme.StoreWhite
        };
        box.Items.AddRange(choices);
        box.SelectedIndex = 0;
        DarkScrollPanel.ApplyDarkScrollTheme(box);
        return box;
    }

    internal WishlistView CaptureView() =>
        new(_search.Text, _filter.SelectedIndex, _sort.SelectedIndex, _selected, -_list.AutoScrollPosition.Y);

    internal void Restore(WishlistView view)
    {
        _restoring = true;
        _search.Text = view.Query;
        _filter.SelectedIndex = view.Filter;
        _sort.SelectedIndex = view.Sort;
        _selected = view.GameId;
        _restoreScroll = view.Scroll;
        _restoring = false;
    }

    private void ResetFilters()
    {
        Restore(new WishlistView("", 0, 0, 0, 0));
        ApplyFilter();
        _search.Focus();
    }

    private void ApplyFilter()
    {
        if (_restoring || !_loaded) return;
        _delay.Cancel();
        Render(0);
    }

    private async Task ReloadAsync()
    {
        if (_busy || IsDisposed) return;
        _busy = true;
        try { await this.RunSafeAsync(LoadItemsAsync); }
        finally
        {
            _busy = false;
            if (!IsDisposed && !_loaded) _count.Text = "Không tải được danh sách. Nhấn F5 để thử lại.";
        }
    }

    private async Task LoadItemsAsync()
    {
        var saved = await _wishlist.GetMyWishlistAsync();
        if (IsDisposed) return;
        var cart = await _services.GetRequiredService<ICartService>().GetAsync();
        if (IsDisposed) return;
        var owned = await _services.GetRequiredService<ILibraryService>().GetMyLibraryAsync();
        if (IsDisposed) return;
        var cartIds = cart.Select(c => c.GameId).ToHashSet();
        var libraryIds = owned.Select(i => i.GameId).ToHashSet();

        // Chỉ lấy chi tiết game đã lưu. Giới hạn số truy vấn đồng thời khi danh sách dài.
        var entries = new List<WishEntry>();
        foreach (var batch in saved.Chunk(4))
        {
            var rows = await Task.WhenAll(batch.Select(async item =>
            {
                GameDto? game;
                try { game = await _games.GetByIdAsync(item.GameId); }
                catch (AppException) { game = null; }
                return new WishEntry(item, game, libraryIds.Contains(item.GameId), cartIds.Contains(item.GameId));
            }));
            if (IsDisposed) return;
            entries.AddRange(rows);
        }
        _entries.Clear();
        _entries.AddRange(entries);
        _ratings.Clear();
        _cart.Text = $"Giỏ hàng  ({cart.Count})";
        Render(_loaded ? -_list.AutoScrollPosition.Y : _restoreScroll);
        _loaded = true;
    }

    private List<WishEntry> Results(DateTime now)
    {
        var term = StoreSearch.Normalize(_search.Text);
        var matches = _entries.Where(e => term.Length == 0 || StoreSearch.Normalize(
            $"{e.Item.GameTitle} {e.Publisher} {e.Game?.GenresText} {e.Game?.Platform}").Contains(term))
            .Where(e => _filter.SelectedIndex switch
            {
                1 => e.Discount(now) > 0,
                2 => e.Game != null && e.Price(now) == 0,
                3 => e.Action(now) == WishAction.Add,
                4 => e.InCart,
                5 => e.Owned,
                6 => e.Game?.HasPendingOrder == true,
                7 => e.Action(now) is WishAction.Unlisted or WishAction.SoldOut,
                _ => true
            });
        var sorted = _sort.SelectedIndex switch
        {
            1 => matches.OrderBy(e => e.Item.AddedAt),
            2 => matches.OrderBy(e => e.Price(now)),
            3 => matches.OrderByDescending(e => e.Price(now)),
            4 => matches.OrderByDescending(e => e.Discount(now)),
            5 => matches.OrderBy(e => e.Item.GameTitle, StringComparer.CurrentCultureIgnoreCase),
            _ => matches.OrderByDescending(e => e.Item.AddedAt)
        };
        return sorted.ThenByDescending(e => e.Item.Id).ToList();
    }

    private void Render(int scroll)
    {
        if (IsDisposed) return;
        var now = DateTime.UtcNow;
        var matches = Results(now);
        if (_entries.Count == 0 && (_filter.SelectedIndex != 0 || _search.TextLength > 0 || _sort.SelectedIndex != 0))
        {
            _delay.Cancel();
            Restore(new WishlistView("", 0, 0, 0, 0));
        }
        _toolbar.Visible = _count.Visible = _entries.Count != 0;
        _reset.Enabled = _search.TextLength != 0 || _filter.SelectedIndex != 0 || _sort.SelectedIndex != 0;
        var shown = matches.Count == _entries.Count ? $"{matches.Count}" : $"{matches.Count} / {_entries.Count}";
        var deals = matches.Count(e => e.Discount(now) > 0);
        _count.Text = $"{shown} game" + (deals > 0 ? $"     ·     {deals} đang giảm giá" : "");
        _list.SuspendLayout();
        try
        {
            _list.AutoScrollPosition = Point.Empty;
            while (_list.Controls.Count > 0) _list.Controls[0].Dispose();
            _list.Visible = matches.Count > 0;
            _emptyPanel.Visible = _empty.Visible = matches.Count == 0;
            _emptyAction.Text = _entries.Count == 0 ? "Về cửa hàng" : "Xóa bộ lọc";
            _empty.Text = _entries.Count == 0 ? "Danh sách yêu thích đang trống.\r\nMở trang chi tiết game và chọn Yêu thích để lưu vào đây." : "Không có game phù hợp với bộ lọc.";
            if (!matches.Any(e => e.Id == _selected)) _selected = matches.FirstOrDefault()?.Id ?? 0;
            foreach (var entry in matches.AsEnumerable().Reverse())
            {
                var row = new WishlistRow(entry, _cache, now);
                row.Selected += () => SelectGame(entry.Id);
                row.Open += async () => await OpenDetailAsync(entry);
                row.Primary += async () => await ActAsync(entry);
                row.Remove += async () => await RemoveAsync(entry);
                row.SetSelected(entry.Id == _selected);
                _list.Controls.Add(new Panel { Dock = DockStyle.Top, Height = Px(9) });
                _list.Controls.Add(row);
                row.Dock = DockStyle.Top;
            }
        }
        finally { _list.ResumeLayout(true); }
        if (scroll > 0) _list.AutoScrollPosition = new Point(0, scroll);
        _ = LoadRatingsAsync(_list.Controls.OfType<WishlistRow>().Reverse().ToList());
    }

    private void SelectGame(int id)
    {
        _selected = id;
        foreach (var row in _list.Controls.OfType<WishlistRow>()) row.SetSelected(row.Entry.Id == id);
    }

    private async Task LoadRatingsAsync(List<WishlistRow> rows)
    {
        foreach (var row in rows)
        {
            if (IsDisposed || row.IsDisposed) return;
            if (row.Entry.Game is not { } game) continue;
            if (game.SteamReviewCount > 0 &&
                (SteamMeta.TryGetPositiveRatio(game.FrostyKey, out var ratio)
                 || SteamMeta.TryGetPositiveRatioForCoverPath(game.CoverImagePath, out ratio)))
            {
                row.SetReviews(0, 0, ratio);
                continue;
            }
            if (!_ratings.TryGetValue(game.Id, out var stats))
            {
                try
                {
                    var sample = await _reviews.GetByGameAsync(game.Id);
                    if (IsDisposed || row.IsDisposed) return;
                    _ratings[game.Id] = stats = (sample.Count(r => r.IsRecommended == true), sample.Count);
                }
                catch (Exception ex)
                {
                    Serilog.Log.Warning(ex, "Không tải được đánh giá cho game {Id}", game.Id);
                    continue;
                }
            }
            row.SetReviews(stats.Positive, stats.Total, null);
        }
    }

    private async Task OpenDetailAsync(WishEntry entry)
    {
        if (_busy || entry.Game == null) return;
        SelectGame(entry.Id);
        if (Shell is { } main) main.OpenGameDetailPage(entry.Id);
        else await ShowPageAsync<GameDetailForm>(entry.Id);
    }

    private async Task ShowPageAsync<T>(params object[] args) where T : Form
    {
        using var form = ActivatorUtilities.CreateInstance<T>(_services, args);
        form.ShowDialog(this);
        if (!IsDisposed) await ReloadAsync();
    }

    private async Task OpenCartAsync()
    {
        if (_busy) return;
        if (Shell is { } main) main.OpenCartPage();
        else await ShowPageAsync<CartForm>();
    }

    private async Task ActAsync(WishEntry entry)
    {
        if (_busy) return;
        SelectGame(entry.Id);
        switch (entry.Action(DateTime.UtcNow))
        {
            case WishAction.Library:
                if (Shell is { } main) main.OpenLibraryPage(entry.Id);
                else
                {
                    using var library = ActivatorUtilities.CreateInstance<LibraryForm>(_services);
                    library.InitialGameId = entry.Id;
                    library.ShowDialog(this);
                    if (!IsDisposed) await ReloadAsync();
                }
                return;
            case WishAction.Order:
                if (Shell is { } shell) shell.OpenOrderHistoryPage();
                else await ShowPageAsync<OrderHistoryForm>();
                return;
            case WishAction.Cart:
                await OpenCartAsync();
                return;
            case WishAction.Add:
                break;
            default:
                return;
        }

        bool added = false;
        _busy = true;
        try
        {
            await this.RunSafeAsync(async () =>
            {
                var current = await _games.GetByIdAsync(entry.Id);
                if (IsDisposed) return;
                using var cart = ActivatorUtilities.CreateInstance<CartForm>(_services);
                added = await cart.AddGameAsync(current);
            });
        }
        finally { _busy = false; }
        if (IsDisposed) return;
        if (added) await OpenCartAsync();
        else await ReloadAsync();
    }

    private async Task RemoveAsync(WishEntry entry)
    {
        if (_busy) return;
        _busy = true;
        try
        {
            await this.RunSafeAsync(async () =>
            {
                var result = await _wishlist.RemoveAsync(entry.Id);
                if (IsDisposed) return;
                if (!result.IsSuccess) throw new AppException(result.ErrorMessage ?? "Không thể gỡ game khỏi Yêu thích.");
                int scroll = -_list.AutoScrollPosition.Y;
                _entries.Remove(entry);
                Render(scroll);
            });
        }
        finally { _busy = false; }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _delay.Dispose();
            _cache.Dispose();
        }
        base.Dispose(disposing);
    }
}
