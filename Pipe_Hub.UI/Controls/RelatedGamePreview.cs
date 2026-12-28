using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Controls;

internal sealed class RelatedGamePreview : Control
{
    private readonly Button _star = new()
    {
        FlatStyle = FlatStyle.Flat, BackColor = FrostyTheme.StoreWishlist,
        Tag = FrostyTheme.StoreStyled, TabStop = false, Cursor = Cursors.Hand
    };
    private GameDto? _game;
    private Image? _picture, _capsule;
    private int _version;
    private int PriceHeight => Px(44);
    internal Control WishButton => _star;
    private string[] _tags = [];
    private string _review = "", _release = "";
    private Color _reviewColor;
    private int Px(int value) => FrostyTheme.StorePixels(value, DeviceDpi);
    internal Rectangle MediaBounds => new(0, 0, Width, Width * 9 / 16);
    internal event Action<GameDto>? OpenGame;
    internal event Action<int>? ToggleWish;

    internal RelatedGamePreview()
    {
        DoubleBuffered = ResizeRedraw = true;
        Tag = FrostyTheme.StoreStyled;
        BackColor = FrostyTheme.DetailCard;
        Cursor = Cursors.Hand;
        TabStop = false;
        _star.FlatAppearance.BorderSize = 0;
        _star.FlatAppearance.MouseOverBackColor = FrostyTheme.StoreAction;
        _star.Click += (_, _) => { if (_game != null) ToggleWish?.Invoke(_game.Id); };
        Controls.Add(_star);
        MouseClick += (_, e) => { if (e.Button == MouseButtons.Left && _game != null) OpenGame?.Invoke(_game); };
    }

    internal void SetWished(int id, bool wished)
    {
        if (_game?.Id != id) return;
        _star.AccessibleName = wished ? "Gỡ khỏi danh sách yêu thích" : "Thêm vào danh sách yêu thích";
        _star.Text = wished ? "★" : "☆";
        _star.ForeColor = wished ? FrostyTheme.Accent : FrostyTheme.StoreWhite;
    }

    internal void ShowCard(GameDto game, Rectangle screenRect, Rectangle visibleArea, bool wished, ImageCache cache)
    {
        if (Parent == null) return;
        ClearPicture();
        var view = Parent.RectangleToClient(visibleArea);
        var cell = Parent.RectangleToClient(screenRect);
        int w = Math.Min(view.Width, cell.Width * 115 / 100);
        int h = w * 9 / 16 + PriceHeight + Px(120);
        if (w <= 0 || h > view.Height) return;
        Bounds = new Rectangle(Math.Clamp(cell.Left + (cell.Width - w) / 2, view.Left, view.Right - w),
            Math.Clamp(cell.Bottom + Px(46) - h, view.Top, view.Bottom - h), w, h);
        AccessibleName = game.Title;
        _game = game;
        _star.SetBounds(w - Px(40), Px(6), Px(34), Px(34));
        _star.Font = FrostyTheme.StoreText(DeviceDpi).Price;
        SetWished(game.Id, wished);
        _tags = SteamGameDetails.TagsFor(game).Concat(game.GenreNames).Select(StoreCharts.DisplayTag).Distinct().Take(4).ToArray();
        _release = string.Join("   ·   ", new[] { game.Platform, StoreCharts.ReleaseDate(game)?.ToString("dd/MM/yyyy")
            ?? game.ReleaseDate }.Where(s => !string.IsNullOrWhiteSpace(s)));
        _review = game.SteamReviewCount > 0 ? $"{game.SteamReviewCount:N0} đánh giá" : "Chưa có đánh giá";
        _reviewColor = FrostyTheme.TextMuted;
        if (game.SteamReviewCount > 0 && SteamMeta.TryGetPositiveRatio(game.FrostyKey, out double ratio))
        {
            _review = $"{ReviewBadge.GetLevelLabelFromPct(ratio * 100)}  ({game.SteamReviewCount:N0})";
            _reviewColor = ReviewBadge.GetLevelColorFromPct(ratio * 100);
        }
        Visible = true;
        BringToFront();
        Invalidate();
        _ = LoadPictureAsync(cache, DealsGridControl.CapsulePath(game.CoverImagePath), true);
    }

    internal Task ShowPictureAsync(ImageCache cache, string path) => LoadPictureAsync(cache, path, false);

    private async Task LoadPictureAsync(ImageCache cache, string? path, bool capsule)
    {
        int version = _version;
        var image = await cache.GetCopyAsync(path);
        if (image == null) return;
        if (IsDisposed || version != _version) { image.Dispose(); return; }
        if (capsule) { _capsule?.Dispose(); _capsule = image; }
        else { _picture?.Dispose(); _picture = image; }
        Invalidate();
    }

    internal void ClearPicture()
    {
        ++_version;
        _game = null;
        _picture?.Dispose();
        _capsule?.Dispose();
        _picture = _capsule = null;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (_game is not { } game) return;
        var g = e.Graphics;
        var fonts = FrostyTheme.StoreText(DeviceDpi);
        var media = MediaBounds;
        if ((_picture ?? _capsule) is { } image) FrostyTheme.DrawStoreImage(g, image, media);
        else GeneratedCover.Draw(g, media, game.Title);
        var strip = new Rectangle(0, media.Bottom, Width, PriceHeight);
        using var black = new SolidBrush(FrostyTheme.StorePrice);
        g.FillRectangle(black, strip);
        int coverWidth = Math.Min(Width * 32 / 100, Px(116));
        if (_capsule != null && Width - coverWidth >= Px(190))
        {
            int coverHeight = coverWidth * 353 / 616;
            FrostyTheme.DrawStoreImage(g, _capsule, new Rectangle(0, strip.Bottom - coverHeight, coverWidth, coverHeight));
        }
        int priceHeight = DealsGridControl.PriceHeight(DeviceDpi);
        var price = new Rectangle(0, strip.Top + (PriceHeight - priceHeight) / 2, Width, priceHeight);
        DealsGridControl.DrawPrice(g, price, game, CapsuleRailControl.DiscountPercent(game), DeviceDpi);

        int pad = Px(10), y = strip.Bottom + Px(5);
        const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix |
            TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
        Rectangle Line(int top, int height) => new(pad, top, Width - pad * 2, Px(height));
        TextRenderer.DrawText(g, game.Title, fonts.Section, Line(y, 26), FrostyTheme.StoreWhite, flags);
        int x = pad;
        using var chip = new SolidBrush(FrostyTheme.HoverPanel);
        foreach (var tag in _tags)
        {
            int w = TextRenderer.MeasureText(g, tag, fonts.Caption, Size.Empty, TextFormatFlags.NoPadding).Width + pad;
            if (x + w > Width - pad && x > pad) continue;
            var rect = new Rectangle(x, y + Px(32), Math.Min(w, Width - pad - x), Px(21));
            g.FillRectangle(chip, rect);
            TextRenderer.DrawText(g, tag, fonts.Caption, rect, FrostyTheme.Text, flags | TextFormatFlags.HorizontalCenter);
            x = rect.Right + Px(4);
        }
        TextRenderer.DrawText(g, _review, fonts.Nav, Line(y + Px(60), 23), _reviewColor, flags);
        TextRenderer.DrawText(g, _release, fonts.Caption, Line(y + Px(85), 21), FrostyTheme.TextMuted, flags);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) ClearPicture();
        base.Dispose(disposing);
    }
}
