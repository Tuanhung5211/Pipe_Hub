using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

internal enum WishAction { Add, Cart, Library, Order, SoldOut, Unlisted }

internal sealed record WishEntry(WishlistItemDto Item, GameDto? Game, bool Owned, bool InCart)
{
    internal int Id => Item.GameId;
    internal string Publisher => FrostyTheme.DisplayPublisher(Item.PublisherName,
        Game == null ? null : SteamGameDetails.For(Game)?.Publisher);
    internal decimal Price(DateTime now) => Game == null ? Item.Price : StoreSearch.Price(Game, now);
    internal decimal Discount(DateTime now) => Game is { Price: > 0 } && Price(now) < Game.Price
        ? 1 - Price(now) / Game.Price : 0;

    internal WishAction Action(DateTime now)
    {
        if (Owned) return WishAction.Library;
        if (Game?.HasPendingOrder == true) return WishAction.Order;
        if (InCart) return WishAction.Cart;
        if (Game is not { Status: "Approved" }) return WishAction.Unlisted;
        return WishAction.Add;
    }
}

internal sealed class WishlistRow : UserControl
{
    private readonly PictureBox _cover = new() { Dock = DockStyle.Left };
    private readonly ReviewBadge _reviews = new() { AutoSize = false };
    private readonly PriceBlock _price = new();
    private readonly FrostyButton _primary;
    private readonly Panel _accent = new() { Dock = DockStyle.Left };
    private bool _selected;
    internal WishEntry Entry { get; }
    internal event Action? Selected;
    internal event Action? Open;
    internal event Action? Remove;
    internal event Action? Primary;

    internal WishlistRow(WishEntry entry, ImageCache cache, DateTime now)
    {
        Entry = entry;
        var item = entry.Item;
        var game = entry.Game;
        var action = entry.Action(now);
        var fonts = FrostyTheme.StoreText(DeviceDpi);
        int Px(int n) => FrostyTheme.StorePixels(n, DeviceDpi);
        AutoScaleMode = AutoScaleMode.None;
        Tag = FrostyTheme.StoreStyled;
        DoubleBuffered = true;
        AccessibleName = item.GameTitle;
        Size = new Size(Px(1000), Px(134));
        _accent.Width = Px(3);
        _cover.Width = Px(244);
        _cover.Paint += PaintCover;
        _ = cache.LoadIntoAsync(_cover, DealsGridControl.CapsulePath(item.CoverImagePath));

        var copy = new BufferedPanel { Dock = DockStyle.Fill, Padding = new Padding(Px(16), Px(9), Px(6), 0) };
        Label Line(string text, Font font, Color color, int height) => new()
        {
            Text = text, AutoEllipsis = true, UseMnemonic = false, TextAlign = ContentAlignment.MiddleLeft,
            Font = font, ForeColor = color, Dock = DockStyle.Top, Height = Px(height)
        };
        var title = Line(item.GameTitle, fonts.Price, FrostyTheme.StoreWhite, 32);
        var meta = string.Join("   ·   ", new[] { entry.Publisher, game?.GenresText, game?.Platform }
            .Where(s => !string.IsNullOrWhiteSpace(s)));
        var description = Line(meta, fonts.Caption, FrostyTheme.Text, 24);
        _reviews.Font = fonts.Nav;
        _reviews.Dock = DockStyle.Top;
        _reviews.Height = Px(26);
        _reviews.Text = "Chưa đủ đánh giá";
        _reviews.ForeColor = FrostyTheme.TextMuted;
        string added = $"Đã thêm {item.AddedAt.ToLocalTime():dd/MM/yyyy}";
        if (entry.Discount(now) > 0 && game?.SaleEndAt is DateTime end)
            added += $"   ·   Giảm đến {end.ToLocalTime():dd/MM/yyyy}";
        var date = Line(added, fonts.Caption, FrostyTheme.TextMuted, 29);
        copy.Controls.AddRange([date, _reviews, description, title]);

        var right = new BufferedPanel { Dock = DockStyle.Right, Width = Px(326), Padding = new Padding(0, 0, Px(14), 0) };
        var commands = new Panel { Dock = DockStyle.Bottom, Height = Px(55), Padding = new Padding(0, 0, 0, Px(14)) };
        var remove = new FrostyButton { Text = "Gỡ", Font = fonts.Nav, Dock = DockStyle.Left,
            Width = Px(58), AccessibleName = $"Gỡ {item.GameTitle} khỏi Yêu thích" };
        var detail = new FrostyButton { Text = "Chi tiết", Font = fonts.Nav, Dock = DockStyle.Left,
            Width = Px(84), Enabled = game != null, AccessibleName = $"Xem chi tiết {item.GameTitle}" };
        _primary = new FrostyButton(primary: true, buy: action == WishAction.Add)
        {
            Font = fonts.Nav, Dock = DockStyle.Fill,
            Enabled = action is not (WishAction.SoldOut or WishAction.Unlisted),
            Text = action switch
            {
                WishAction.Library => "Mở thư viện",
                WishAction.Order => "Xem đơn chờ",
                WishAction.Cart => "Xem giỏ hàng",
                WishAction.SoldOut => "Tạm hết mã",
                WishAction.Unlisted => "Ngừng bán",
                _ => "Thêm vào giỏ"
            }
        };
        _primary.AccessibleName = $"{_primary.Text} · {item.GameTitle}";
        remove.Click += (_, _) => Remove?.Invoke();
        detail.Click += (_, _) => Open?.Invoke();
        _primary.Click += (_, _) => Primary?.Invoke();
        Panel Gap() => new() { Width = Px(7), Dock = DockStyle.Left };
        commands.Controls.AddRange([_primary, Gap(), detail, Gap(), remove]);

        var top = new Panel { Dock = DockStyle.Fill };
        _price.SetPrice(game?.Price ?? item.Price, entry.Discount(now) > 0 ? entry.Price(now) : null);
        _price.LayoutCheckout(Px(40));
        _price.Visible = game != null;
        var status = action switch
        {
            WishAction.Library => "Đã sở hữu",
            WishAction.Order => "Chờ xác nhận",
            WishAction.Cart => "Trong giỏ",
            WishAction.SoldOut => "Hết mã",
            WishAction.Unlisted => "Không có trên cửa hàng",
            _ => ""
        };
        var state = Line(status, fonts.Nav, action is WishAction.SoldOut or WishAction.Unlisted
            ? FrostyTheme.ReviewNegative : FrostyTheme.Accent, 32);
        state.Dock = DockStyle.None;
        state.TextAlign = ContentAlignment.MiddleRight;
        top.Controls.AddRange([_price, state]);
        top.Resize += (_, _) =>
        {
            _price.Location = new Point(top.Width - _price.Width, (top.Height - _price.Height) / 2);
            state.SetBounds(0, 0, game == null ? top.Width : Math.Max(1, _price.Left - Px(10)), top.Height);
        };
        right.Controls.AddRange([top, commands]);
        Controls.AddRange([copy, right, _cover, _accent]);
        Resize += (_, _) => _cover.Width = Math.Min(Px(244), Width / 4);
        Attach(this);
        Enter += (_, _) => Selected?.Invoke();
        SetSelected(false);

        void Attach(Control c)
        {
            if (c is Button) return;
            c.Cursor = Cursors.Hand;
            c.Click += (_, _) => { Focus(); Selected?.Invoke(); };
            c.DoubleClick += (_, _) => Open?.Invoke();
            c.MouseEnter += (_, _) => BackColor = FrostyTheme.SearchGlow;
            c.MouseLeave += (_, _) => SetSelected(_selected);
            foreach (Control child in c.Controls) Attach(child);
        }
    }

    internal void SetSelected(bool active)
    {
        _selected = active;
        _accent.BackColor = active ? FrostyTheme.Accent : FrostyTheme.SearchResult;
        BackColor = active ? FrostyTheme.StoreTab : FrostyTheme.SearchResult;
    }

    internal void SetReviews(int positive, int total, double? ratio)
    {
        int count = Entry.Game?.SteamReviewCount ?? 0;
        _reviews.SetReviews(positive, total, count > 0 ? count : total, ratio);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Open?.Invoke(); }
    }

    private void PaintCover(object? sender, PaintEventArgs e)
    {
        var area = _cover.ClientRectangle;
        if (_cover.Image is not { } image)
        {
            GeneratedCover.Draw(e.Graphics, area, Entry.Item.GameTitle);
            return;
        }
        double scale = Math.Min(1.2, Math.Min((double)area.Width / image.Width, (double)area.Height / image.Height));
        int w = (int)Math.Round(image.Width * scale), h = (int)Math.Round(image.Height * scale);
        e.Graphics.Clear(FrostyTheme.StorePrice);
        if (w <= 0 || h <= 0) return;
        e.Graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
        e.Graphics.DrawImage(image, (area.Width - w) / 2, (area.Height - h) / 2, w, h);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _cover.Image?.Dispose();
        base.Dispose(disposing);
    }
}
