using Microsoft.Extensions.DependencyInjection;
using Pipe_Hub.BLL.Common;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Forms.Main;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

/// <summary>Giỏ hàng và tổng ước tính. Giá và quyền mua được kiểm tra lại khi xác nhận đơn.</summary>
public class CartForm : Form
{
    private readonly ICartService _cartService;
    private readonly IGameService _games;
    private readonly IWalletService _wallet;
    private readonly IServiceProvider _services;
    private readonly ImageCache _cache = new(40);
    private readonly DarkScrollPanel _scroll = new() { Dock = DockStyle.Fill, Tag = FrostyTheme.StoreStyled };
    private readonly BufferedPanel _column = new() { Dock = DockStyle.Top };
    private readonly BufferedPanel _left = new() { Dock = DockStyle.Fill };
    private readonly BufferedPanel _side = new() { Dock = DockStyle.Right };
    private readonly BufferedPanel _summary = new() { Dock = DockStyle.Top };
    private readonly CapsuleRailControl _suggestions = new()
    {
        Dock = DockStyle.Top, FitParent = true, Columns = 3, RailTitle = "Khám phá game miễn phí", Visible = false
    };
    private readonly BufferedPanel _lines = new() { Dock = DockStyle.Top };
    private readonly List<CartItemDto> _items = [];
    private readonly Dictionary<int, GameDto> _details = [];
    private readonly Dictionary<int, string> _issues = [];
    private List<GameDto> _suggestedGames = [];
    private readonly Label _notice;
    private readonly Label _count;
    private readonly Panel _originalRow;
    private readonly Panel _savingRow;
    private readonly Label _subtotal;
    private readonly Label _saving;
    private readonly Label _total;
    private readonly Label _balance;
    private readonly Label _warning;
    private readonly FrostyButton _pay;
    private readonly FrostyButton _topUp;
    private readonly FrostyButton _clear;
    private readonly Panel _actions;
    private bool _busy;
    private bool _ready;
    private decimal _funds;
    private MainForm? Shell => TopLevelControl as MainForm;
    private int Px(int n) => FrostyTheme.StorePixels(n, DeviceDpi);
    private FrostyTheme.StoreFonts Fonts => FrostyTheme.StoreText(DeviceDpi);
    private static string Money(decimal value) => value == 0 ? "0đ" : FrostyTheme.FormatPrice(value);

    public CartForm(ICartService cartService, IGameService gameService, IWalletService walletService,
        IServiceProvider serviceProvider)
    {
        _cartService = cartService;
        _games = gameService;
        _wallet = walletService;
        _services = serviceProvider;
        Text = "Giỏ hàng";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(1100, 640);
        MinimumSize = new Size(800, 460);
        AutoScaleMode = AutoScaleMode.None;
        FrostyTheme.Apply(this);
        _scroll.BackColor = _column.BackColor = _left.BackColor = _suggestions.BackColor = FrostyTheme.Panel;
        _summary.BackColor = FrostyTheme.SearchResult;

        var header = new BufferedPanel { Dock = DockStyle.Top, Height = Px(94), Padding = new Padding(0, Px(10), 0, 0) };
        var trail = Line("Cửa hàng    ›    Giỏ hàng", Fonts.Caption, FrostyTheme.TextMuted, 26);
        trail.Cursor = Cursors.Hand;
        trail.Click += (_, _) => Store();
        var title = Line("Giỏ hàng của bạn", Fonts.DetailTitle, FrostyTheme.StoreWhite, 44);
        var refresh = ActionButton("Làm mới", () => RunAsync(ReloadAsync));
        refresh.Dock = DockStyle.Right;
        refresh.Width = Px(108);
        var shortcuts = new Panel { Dock = DockStyle.Right, Width = Px(280), Padding = new Padding(0, Px(24), 0, Px(22)) };
        var wishlist = new FrostyButton(secondary: true) { Text = "Yêu thích", Dock = DockStyle.Left, Width = Px(156), Font = Fonts.Nav };
        wishlist.Click += (_, _) => OpenWishlist();
        shortcuts.Controls.AddRange([wishlist, refresh]);
        header.Controls.AddRange([title, trail, shortcuts]);

        _notice = Line("Đang tải giỏ hàng…", Fonts.Body, FrostyTheme.Text, 54);
        _notice.Padding = new Padding(Px(14), 0, Px(14), 0);
        _notice.BackColor = FrostyTheme.SearchResult;
        _actions = new Panel { Dock = DockStyle.Top, Height = Px(65), Padding = new Padding(0, Px(10), 0, Px(15)) };
        var more = new FrostyButton { Dock = DockStyle.Left, Width = Px(182), Text = "Tiếp tục mua sắm", Font = Fonts.Nav };
        more.Click += (_, _) => Store();
        _clear = ActionButton("Xóa tất cả", () => RunAsync(ClearCartAsync));
        _clear.Dock = DockStyle.Right;
        _clear.Width = Px(130);
        _actions.Controls.AddRange([more, _clear]);
        _suggestions.GameClicked += game => OpenDetail(game.Id);
        _left.Controls.AddRange([_suggestions, _actions, _lines, _notice]);

        _count = Line("Tổng ước tính", Fonts.Section, FrostyTheme.StoreWhite, 36);
        _originalRow = Amount("Giá gốc", Fonts.Body, FrostyTheme.Text, 28, out _subtotal);
        _savingRow = Amount("Tiết kiệm", Fonts.Body, FrostyTheme.Lime, 30, out _saving);
        var totalRow = Amount("Tổng cộng", Fonts.Section, FrostyTheme.StoreWhite, 46, out _total);
        var balanceRow = Amount("Số dư ví", Fonts.Body, FrostyTheme.TextMuted, 30, out _balance);
        _warning = Line("", Fonts.Body, FrostyTheme.ReviewNegative, 58);
        _pay = ActionButton("Thanh toán", () => RunAsync(CheckoutAsync), true);
        _topUp = new FrostyButton(secondary: true) { Text = "Nạp ví", Dock = DockStyle.Top, Height = Px(42), Font = Fonts.Nav };
        _topUp.Click += (_, _) => OpenWallet();
        var gap = new Panel { Dock = DockStyle.Top, Height = Px(8) };
        _topUp.VisibleChanged += (_, _) => gap.Visible = _topUp.Visible;
        var history = new FrostyButton { Text = "Lịch sử đơn hàng", Dock = DockStyle.Top, Height = Px(42), Font = Fonts.Nav };
        history.Click += (_, _) => OpenOrders();
        var divider = new Panel { Dock = DockStyle.Top, Height = Px(1), BackColor = FrostyTheme.StoreDivider };
        _summary.Padding = new Padding(Px(16));
        _summary.Controls.AddRange([history, new Panel { Dock = DockStyle.Top, Height = Px(8) }, _topUp, gap,
            _pay, _warning, balanceRow, totalRow, divider, _savingRow, _originalRow, _count]);
        _summary.Visible = false;
        _lines.Height = 0;
        _actions.Visible = false;
        var content = new BufferedPanel { Dock = DockStyle.Fill };
        _side.Controls.Add(_summary);
        content.Controls.AddRange([_left, _side]);
        _column.Controls.AddRange([content, header]);
        _scroll.Controls.Add(_column);
        Controls.Add(_scroll);
        _scroll.ClientSizeChanged += (_, _) => Fit();
        Load += async (_, _) =>
        {
            Fit();
            await RunAsync(ReloadAsync);
            if (!IsDisposed && _ready) await this.RunSafeAsync(LoadSuggestionsAsync);
        };
        this.RegisterShortcut(Keys.F5, async () => await RunAsync(ReloadAsync));
    }

    private Label Line(string text, Font font, Color color, int height) => new()
    {
        Text = text, Font = font, ForeColor = color, Dock = DockStyle.Top, Height = Px(height),
        TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false, AutoEllipsis = true
    };

    private Panel Amount(string caption, Font font, Color color, int height, out Label amount)
    {
        var row = new Panel { Dock = DockStyle.Top, Height = Px(height) };
        var label = Line(caption, font, color, height);
        label.Dock = DockStyle.Left;
        label.Width = TextRenderer.MeasureText(caption, font).Width + Px(8);
        amount = Line("", font, color, height);
        amount.Dock = DockStyle.Fill;
        amount.TextAlign = ContentAlignment.MiddleRight;
        row.Controls.AddRange([amount, label]);
        return row;
    }

    private FrostyButton ActionButton(string text, Func<Task> action, bool buy = false)
    {
        var button = new FrostyButton(primary: buy, buy: buy)
        {
            Text = text, Dock = DockStyle.Top, Height = Px(42), Font = Fonts.Nav
        };
        button.Click += async (_, _) => await action();
        return button;
    }

    private void Fit()
    {
        if (IsDisposed || _actions == null) return;
        int inset = Math.Max(Px(18), (_scroll.ClientSize.Width - 1200) / 2);
        _scroll.Padding = new Padding(inset, 0, inset, Px(18));
        int width = _scroll.ClientSize.Width - inset * 2;
        _side.Width = Math.Clamp(width * 31 / 100, Px(305), Px(376));
        _left.Padding = new Padding(0, 0, Px(18), 0);
        int railWidth = Math.Max(1, width - _side.Width - _left.Padding.Right);
        _suggestions.Height = _suggestions.GameCount == 0 ? 0 : _suggestions.PreferredHeightForWidth(railWidth);
        var leftHeight = _lines.Height + _actions.Height + _suggestions.Height + (_notice.Visible ? _notice.Height : 0);
        int rightHeight = _summary.Padding.Vertical + _summary.Controls.Cast<Control>().Where(c => c.Visible).Sum(c => c.Height);
        _summary.Height = rightHeight;
        _column.Height = Px(94) + Math.Max(leftHeight, rightHeight);
    }

    private async Task RunAsync(Func<Task> operation)
    {
        if (_busy || IsDisposed) return;
        _busy = true;
        _pay.Enabled = false;
        try { await this.RunSafeAsync(operation); }
        finally
        {
            _busy = false;
            if (!IsDisposed) _pay.Enabled = _ready && _items.Count > 0 && _issues.Count == 0;
        }
    }

    private async Task ReloadAsync()
    {
        _ready = false;
        var items = await _cartService.GetAsync();
        if (IsDisposed) return;
        var wallet = await _wallet.GetMyWalletAsync();
        if (IsDisposed) return;
        var details = new Dictionary<int, GameDto>();
        foreach (var item in items)
        {
            try { details[item.GameId] = await _games.GetByIdAsync(item.GameId); }
            catch (AppException) { /* Game đã bị ẩn vẫn phải có thể xóa khỏi giỏ. */ }
            if (IsDisposed) return;
        }

        _items.Clear();
        _items.AddRange(items);
        _funds = wallet.Balance;
        _details.Clear();
        _issues.Clear();
        foreach (var item in items)
        {
            var game = details.GetValueOrDefault(item.GameId);
            if (game != null) _details.Add(item.GameId, game);
            if (game == null || game.Status != "Approved") _issues[item.GameId] = "Đã ngừng bán";
            else if (game.HasPendingOrder) _issues[item.GameId] = "Có đơn chờ thanh toán";
        }
        _ready = true;
        Render();
    }

    private void Render()
    {
        _lines.SuspendLayout();
        try
        {
            while (_lines.Controls.Count > 0) _lines.Controls[0].Dispose();
            int height = 0;
            foreach (var item in _items.AsEnumerable().Reverse())
            {
                var row = new CartRowControl { Dock = DockStyle.Top };
                row.Bind(item, _details.GetValueOrDefault(item.GameId), _issues.GetValueOrDefault(item.GameId), _cache);
                row.GameClicked += OpenDetail;
                row.DeleteClicked += async id => await RunAsync(() => RemoveAsync(id, false));
                row.MoveClicked += async id => await RunAsync(() => RemoveAsync(id, true));
                var gap = new Panel { Dock = DockStyle.Top, Height = Px(8) };
                _lines.Controls.AddRange([gap, row]);
                height += row.Height + gap.Height;
            }
            _lines.Height = height;
        }
        finally { _lines.ResumeLayout(true); }

        var total = _items.Sum(item => item.UnitPrice);
        var saving = _items.Sum(item => Math.Max(0m, (_details.GetValueOrDefault(item.GameId)?.Price ?? 0m) - item.UnitPrice));
        bool empty = _items.Count == 0;
        bool shortfall = _issues.Count == 0 && total > _funds;
        _notice.Visible = empty;
        _notice.Text = "Giỏ hàng của bạn đang trống.";
        _clear.Visible = !empty;
        _actions.Visible = _summary.Visible = true;
        _count.Text = $"Tổng ước tính  ·  {_items.Count} game";
        _subtotal.Text = Money(total + saving);
        _saving.Text = Money(saving);
        _originalRow.Visible = _savingRow.Visible = saving > 0;
        _total.Text = empty ? Money(0) : FrostyTheme.FormatPrice(total);
        _balance.Text = Money(_funds);
        _warning.Visible = _issues.Count != 0 || shortfall;
        _warning.Text = _issues.Count != 0
            ? $"Có {_issues.Count} game chưa thể mua. Hãy chuyển sang Yêu thích hoặc xóa khỏi giỏ."
            : $"Ví còn thiếu {Money(total - _funds)}. Bạn có thể nạp ví hoặc chọn VietQR.";
        _topUp.Visible = shortfall;
        _pay.Visible = !empty;
        _pay.Text = _issues.Count > 0 ? "Chưa thể thanh toán" :
            shortfall ? "Thanh toán qua VietQR" : total == 0 ? "Nhận miễn phí" : "Tiến hành thanh toán";
        ShowSuggestions();
    }

    private async Task LoadSuggestionsAsync()
    {
        var library = await _services.GetRequiredService<ILibraryService>().GetMyLibraryAsync();
        if (IsDisposed) return;
        var owned = library.Select(x => x.GameId).ToHashSet();
        var games = await _games.GetAllVisibleAsync();
        if (IsDisposed) return;
        _suggestedGames = games.Where(g => g.Price == 0 && g.Status == "Approved" && !owned.Contains(g.Id))
            .OrderByDescending(g => g.SteamReviewCount).ToList();
        ShowSuggestions();
    }

    private void ShowSuggestions()
    {
        var picks = _suggestedGames.Where(g => !_items.Any(i => i.GameId == g.Id)).Take(9).ToList();
        _suggestions.Bind(picks, _cache);
        _suggestions.Visible = picks.Count > 0;
        _suggestions.BringToFront();
        Fit();
    }

    public async Task<bool> AddGameAsync(GameDto game)
    {
        if (game.HasPendingOrder)
        {
            MessageBox.Show("Game đã có trong đơn chờ thanh toán.",
                "Giỏ hàng", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return false;
        }
        var result = await _cartService.AddAsync(game.Id);
        if (result.IsSuccess) return true;
        MessageBox.Show(result.ErrorMessage ?? "Không thể thêm game vào giỏ.", "Giỏ hàng",
            MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return false;
    }

    private async Task RemoveAsync(int id, bool save)
    {
        if (save)
        {
            var wishlist = _services.GetRequiredService<IWishlistService>();
            if (!await wishlist.IsInWishlistAsync(id))
            {
                var added = await wishlist.AddAsync(id);
                if (!added.IsSuccess) throw new AppException(added.ErrorMessage ?? "Không thể lưu game vào Yêu thích.");
            }
        }
        var result = await _cartService.RemoveAsync(id);
        if (IsDisposed) return;
        await ReloadAsync();
        if (!result.IsSuccess) throw new AppException(result.ErrorMessage ?? "Không thể xóa game khỏi giỏ.");
    }

    private async Task ClearCartAsync()
    {
        if (_items.Count == 0 || MessageBox.Show(this, $"Xóa tất cả {_items.Count} game khỏi giỏ hàng?",
                "Xác nhận xóa", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        try
        {
            foreach (var item in _items)
            {
                var result = await _cartService.RemoveAsync(item.GameId);
                if (!result.IsSuccess) throw new AppException(result.ErrorMessage ?? "Không thể xóa game khỏi giỏ.");
            }
        }
        finally { if (!IsDisposed) await ReloadAsync(); }
    }

    private async Task CheckoutAsync()
    {
        var previous = _items.ToArray();
        await ReloadAsync();
        if (IsDisposed || _items.Count == 0 || _issues.Count > 0) return;
        if (!_items.SequenceEqual(previous))
        {
            _notice.Text = "Giỏ hàng hoặc giá bán đã thay đổi. Vui lòng kiểm tra lại trước khi thanh toán.";
            _notice.Visible = true;
            Fit();
            return;
        }

        using var checkout = ActivatorUtilities.CreateInstance<CheckoutForm>(_services, _items.ToList());
        bool completed = checkout.ShowDialog(this) == DialogResult.OK;
        if (IsDisposed) return;
        if (completed && Shell is { } main)
        {
            await main.LoadWalletBalanceAsync();
            if (IsDisposed) return;
            if (checkout.Receipt?.IsCompleted == true) main.OpenLibraryPage(previous[0].GameId);
            else main.OpenOrderHistoryPage();
            return;
        }
        await ReloadAsync();
        if (completed && !IsDisposed) await LoadSuggestionsAsync();
    }

    private void OpenDetail(int id)
    {
        if (_busy || (_items.Any(i => i.GameId == id) && !_details.ContainsKey(id))) return;
        if (Shell is { } main) { main.OpenGameDetailPage(id); return; }
        using var detail = ActivatorUtilities.CreateInstance<GameDetailForm>(_services, id);
        detail.ShowDialog(this);
        if (!IsDisposed) _ = RunAsync(ReloadAsync);
    }

    private void Store()
    {
        if (Shell is { } main) main.OpenStorefrontPage();
        else Close();
    }

    private void OpenWallet()
    {
        if (Shell is { } main) { main.OpenWalletPage(); return; }
        using var wallet = ActivatorUtilities.CreateInstance<WalletForm>(_services);
        wallet.ShowDialog(this);
        if (!IsDisposed) _ = RunAsync(ReloadAsync);
    }

    private void OpenOrders()
    {
        if (Shell is { } main) { main.OpenOrderHistoryPage(); return; }
        using var orders = ActivatorUtilities.CreateInstance<OrderHistoryForm>(_services);
        orders.ShowDialog(this);
        if (!IsDisposed) _ = RunAsync(ReloadAsync);
    }

    private void OpenWishlist()
    {
        if (Shell is { } main) { main.OpenWishlistPage(); return; }
        using var wishlist = ActivatorUtilities.CreateInstance<WishlistForm>(_services);
        wishlist.ShowDialog(this);
        if (!IsDisposed) _ = RunAsync(ReloadAsync);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _cache.Dispose();
        base.Dispose(disposing);
    }
}
