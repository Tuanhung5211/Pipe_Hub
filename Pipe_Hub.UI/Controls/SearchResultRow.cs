using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Controls;

/// <summary>Một hàng tìm kiếm, dùng chung cho gợi ý nhanh và trang kết quả.</summary>
internal sealed class SearchResultRow : Button
{
    private const TextFormatFlags Line = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding |
        TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter |
        TextFormatFlags.PreserveGraphicsClipping;
    private readonly bool _compact;
    private readonly bool _seller, _owned, _wishlisted;
    private double? _positive;
    private readonly string _details;
    private readonly string _date;
    private readonly decimal _price;
    private Image? _cover;
    private string _review = "";
    private Color _reviewColor = FrostyTheme.TextMuted;
    private bool _hovered, _selected;
    internal GameDto Game { get; }
    private int Px(int n) => FrostyTheme.StorePixels(n, DeviceDpi);
    internal Rectangle CoverBounds => new(0, 0,
        _seller ? Math.Min(Height * 232 / 90, Width * 22 / 100) : Math.Min(Px(_compact ? 100 : 186), Width / 4), Height);

    internal SearchResultRow(GameDto game, ImageCache cache, bool compact = false, SellerCatalog? sellers = null)
    {
        Game = game;
        _compact = compact;
        _seller = sellers != null;
        _owned = sellers?.Owned(game.Id) == true;
        _wishlisted = sellers?.Wishlisted(game.Id) == true;
        _price = StoreSearch.Price(game, DateTime.UtcNow);
        _date = StoreCharts.ReleaseDate(game)?.ToString("dd/MM/yyyy") ?? game.ReleaseDate ?? "";
        _details = string.Join("   ·   ", new[] { game.Platform,
            string.Join(", ", game.GenreNames.Select(StoreCategory.DisplayName)) }
            .Where(t => !string.IsNullOrWhiteSpace(t)));
        AccessibleName = $"{game.Title}, {FrostyTheme.FormatPrice(_price)}";
        Cursor = Cursors.Hand;
        TabStop = !compact;
        Tag = FrostyTheme.StoreStyled;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        DoubleBuffered = true;
        MouseEnter += (_, _) => { _hovered = true; Invalidate(); };
        MouseLeave += (_, _) => { _hovered = false; Invalidate(); };
        if (game.SteamReviewCount > 0)
        {
            _review = $"{game.SteamReviewCount:N0} đánh giá";
            if (SteamMeta.TryGetPositiveRatio(game.FrostyKey, out var ratio))
            {
                _review = ReviewBadge.GetLevelLabelFromPct(ratio * 100);
                _reviewColor = ReviewBadge.GetLevelColorFromPct(ratio * 100);
                _positive = ratio;
            }
        }
        _ = LoadArtAsync(cache);
    }

    private async Task LoadArtAsync(ImageCache cache)
    {
        var image = await cache.GetCopyAsync(SteamGameCard.ResolveImagePath(Game.CoverImagePath));
        if (IsDisposed || Disposing) { image?.Dispose(); return; }
        _cover = image;
        Invalidate();
    }

    internal void SetSelected(bool value)
    {
        if (_selected == value) return;
        _selected = value;
        Invalidate();
    }

    internal void SetSampleReviews(int recommended, int count)
    {
        if (count == 0 || Game.SteamReviewCount > 0 && SteamMeta.TryGetPositiveRatio(Game.FrostyKey, out _)) return;
        _review = ReviewBadge.GetLevelLabel(recommended, count);
        _reviewColor = ReviewBadge.GetLevelColor(recommended, count);
        _positive = (double)recommended / count;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var fonts = FrostyTheme.StoreText(DeviceDpi);
        var art = CoverBounds;
        g.Clear(_hovered || Focused || _selected && !_seller ? FrostyTheme.AccentDark : FrostyTheme.SearchResult);
        if (art.Width <= 0 || Height <= 0) return;
        if (_cover != null) FrostyTheme.DrawStoreImage(g, _cover, art);
        else GeneratedCover.Draw(g, art, Game.Title);
        if (_seller && (_owned || _wishlisted))
        {
            using var shade = new SolidBrush(FrostyTheme.StoreShadow);
            g.FillRectangle(shade, art);
            var flag = new Rectangle(0, Px(10), Px(25), Px(22));
            using var fill = new SolidBrush(FrostyTheme.StoreAction);
            g.FillRectangle(fill, flag);
            TextRenderer.DrawText(g, _owned ? "✓" : "♥", fonts.Nav, flag, FrostyTheme.StorePrice, Line | TextFormatFlags.HorizontalCenter);
        }

        int left = art.Right + Px(10), right = Width - Px(10);
        int priceWidth = Math.Min(Px(_compact ? 96 : 150), Math.Max(0, (right - left) / 3));
        int textWidth = Math.Max(1, right - priceWidth - left - Px(8));
        bool sale = !_compact && _price < Game.Price;
        var price = new Rectangle(right - priceWidth, 0, priceWidth, Height);
        if (sale)
        {
            int badgeW = Px(52);
            if (price.Width >= Px(125))
            {
                var badge = new Rectangle(price.X, (Height - Px(30)) / 2, badgeW, Px(30));
                using var fill = new SolidBrush(FrostyTheme.DiscountBg);
                g.FillRectangle(fill, badge);
                TextRenderer.DrawText(g, $"-{1 - _price / Game.Price:0%}", fonts.Nav, badge,
                    FrostyTheme.DiscountBright, Line | TextFormatFlags.HorizontalCenter);
                price.X += badgeW;
                price.Width -= badgeW;
            }
            price.Height /= 2;
            TextRenderer.DrawText(g, FrostyTheme.FormatPrice(Game.Price), fonts.OldPrice, price, FrostyTheme.TextMuted,
                (Line & ~TextFormatFlags.VerticalCenter) | TextFormatFlags.Right | TextFormatFlags.Bottom);
            price.Y += price.Height;
        }
        TextRenderer.DrawText(g, FrostyTheme.FormatPrice(_price), _seller ? fonts.ChartGame : fonts.Nav, price,
            _seller ? FrostyTheme.StoreWhite : sale ? FrostyTheme.Lime : FrostyTheme.StoreWhite,
            (sale ? Line & ~TextFormatFlags.VerticalCenter : Line) | TextFormatFlags.Right);

        int middle = Height / 2;
        var title = new Rectangle(left, _compact ? 0 : Px(5), textWidth, _compact ? Height : middle - Px(4));
        if (_seller) title.Offset(0, Px(4));
        TextRenderer.DrawText(g, Game.Title, _seller ? fonts.ChartGame : _compact ? fonts.Nav : fonts.Section, title,
            _seller ? FrostyTheme.Text : FrostyTheme.StoreWhite, Line);
        if (_seller) PaintSellerInfo(g, fonts, left, middle, textWidth);
        else if (!_compact)
        {
            int y = middle, h = Height - middle - Px(5);
            int reviewW = textWidth >= Px(315) && _review.Length > 0 ? Px(126) : 0;
            int dateW = textWidth - reviewW >= Px(170) && _date.Length > 0 ? Px(89) : 0;
            TextRenderer.DrawText(g, _details, fonts.Caption, new Rectangle(left, y, textWidth - reviewW - dateW, h),
                FrostyTheme.Text, Line);
            if (dateW > 0)
                TextRenderer.DrawText(g, _date, fonts.Caption, new Rectangle(left + textWidth - reviewW - dateW, y, dateW, h),
                    FrostyTheme.BuyBoxText, Line | TextFormatFlags.HorizontalCenter);
            if (reviewW > 0)
                TextRenderer.DrawText(g, _review, fonts.Caption, new Rectangle(left + textWidth - reviewW, y, reviewW, h),
                    _reviewColor, Line | TextFormatFlags.Right);
        }
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, ClientRectangle);
    }

    private void PaintSellerInfo(Graphics g, FrostyTheme.StoreFonts fonts, int x, int y, int width)
    {
        int cy = y + Height / 5;
        int right = x + width - Px(14);
        if (_positive is double ratio && width >= Px(143))
        {
            int size = Px(18);
            var badge = new Rectangle(right - size, cy - size / 2, size, size);
            using var background = new SolidBrush(FrostyTheme.StoreWishlist);
            using var ink = new SolidBrush(_reviewColor);
            g.FillRectangle(background, badge);
            Point At(int a, int b) => new(badge.X + Px(a), badge.Y + Px(ratio >= .7 ? b : 18 - b));
            if (ratio is >= .4 and < .7)
                TextRenderer.DrawText(g, "≈", fonts.Nav, badge, _reviewColor, Line | TextFormatFlags.HorizontalCenter);
            else
            {
                g.FillRectangle(ink, badge.X + Px(2), badge.Y + Px(ratio >= .7 ? 8 : 3), Px(3), Px(7));
                g.FillPolygon(ink, new Point[] { At(6,8), At(9,4), At(9,2), At(11,2), At(11,7),
                    At(16,7), At(14,15), At(6,15) });
            }
            right = badge.Left - Px(8);
        }
        if (_date.Length > 0 && right - x >= Px(134))
        {
            var date = new Rectangle(right - Px(100), y, Px(100), Height * 2 / 5);
            TextRenderer.DrawText(g, _date, fonts.Body, date, FrostyTheme.BuyBoxText, Line | TextFormatFlags.Right);
            right = date.Left;
        }
        var platform = Game.Platform ?? "";
        if (platform.StartsWith("PC", StringComparison.OrdinalIgnoreCase))
        {
            using var panes = new SolidBrush(FrostyTheme.TextMuted);
            int half = Px(8);
            for (int i = 0; i < 4; i++)
                g.FillRectangle(panes, x + i % 2 * (half + 1), cy - half + i / 2 * (half + 1), half, half);
            x += 2 * half + Px(8);
            platform = platform[2..].TrimStart(' ', '/');
        }
        if (right > x) TextRenderer.DrawText(g, platform, fonts.Caption, new Rectangle(x, y, right - x, Height * 2 / 5),
            FrostyTheme.TextMuted, Line);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _cover?.Dispose(); _cover = null; }
        base.Dispose(disposing);
    }
}
