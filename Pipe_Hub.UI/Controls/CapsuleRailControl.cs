using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Controls;

/// <summary>
/// Rail capsule một hàng kiểu PipeWeb (Đợt B): tiêu đề + hàng thẻ 4 ô nhìn thấy, chuyển trang bằng
/// nút ‹ › ở đầu mục. Tự vẽ trong một control duy nhất (như DealsGridControl) để cuộn ổn định;
/// ảnh tải lười qua ImageCache dùng chung. Hover/bấm qua hit-test ô.
/// </summary>
public sealed class CapsuleRailControl : Control
{
    private const int VisibleCount = 4;
    private const int Gap = 8;
    private const int HeaderH = 36;
    private const int TagsH = 30;

    private List<GameDto> _games = new();
    private readonly List<Image?> _images = new();
    private ImageCache? _cache;
    private int _offset;
    private int _hoverIndex = -1;

    /// <summary>Tiêu đề mục rail (vd "Gợi ý dựa trên các game bạn chơi").</summary>
    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string RailTitle { get; set; } = string.Empty;

    /// <summary>Hiện hàng pill thể loại dưới ảnh (mục "Bạn đã chơi").</summary>
    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool ShowTags { get; set; }

    /// <summary>Số game đang gắn (để log bố cục).</summary>
    public int GameCount => _games.Count;

    /// <summary>Người dùng bấm vào một ô game.</summary>
    public event Action<GameDto>? GameClicked;

    /// <summary>Đang rê trên ô game (kèm hình chữ nhật màn hình của ô) hoặc rời khỏi mọi ô (game = null).</summary>
    public event Action<GameDto?, Rectangle>? CellHovered;

    public CapsuleRailControl()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        TabStop = false;
        BackColor = FrostyTheme.Page;
    }

    /// <summary>Gán danh sách game và tải ảnh bìa cho toàn bộ ô (tối đa ~8 ảnh).</summary>
    public void Bind(IReadOnlyList<GameDto> games, ImageCache cache)
    {
        _cache = cache;
        _games = games.ToList();
        foreach (var img in _images) img?.Dispose();
        _images.Clear();
        for (var i = 0; i < _games.Count; i++) _images.Add(null);
        _offset = 0;
        _hoverIndex = -1;
        for (var i = 0; i < _games.Count; i++) LoadCellImage(i, _games[i]);
        Invalidate();
    }

    private async void LoadCellImage(int index, GameDto game)
    {
        if (_cache is null) return;
        var img = await _cache.GetCopyAsync(SteamGameCard.ResolveImagePath(game.CoverImagePath));
        if (img is null) return;
        if (IsDisposed || index >= _images.Count || !ReferenceEquals(_games[index], game))
        {
            img.Dispose();
            return;
        }
        _images[index]?.Dispose();
        _images[index] = img;
        Invalidate(CellRect(index));
    }

    // Cột nội dung căn giữa như PipeWeb (tối đa 1400px), trùng cột hero/ưu đãi ở StorefrontForm.
    private static int ColumnWidth(int fullWidth)
    {
        if (fullWidth >= 1500) return 1400;
        return Math.Min(1400, Math.Max(280, fullWidth - 32));
    }

    private Rectangle InnerRect()
    {
        var colW = ColumnWidth(Math.Max(280, ClientSize.Width));
        var x = Math.Max(0, (ClientSize.Width - colW) / 2);
        return new Rectangle(x, 0, colW, ClientSize.Height);
    }

    private int CardWidthFor(int colW) => Math.Max(80, (colW - (VisibleCount - 1) * Gap) / VisibleCount);
    private static int CardHeightFor(int cardW) => Math.Max(40, cardW * 353 / 616);

    /// <summary>Chiều cao cần thiết cho một chiều rộng cho trước (form cha dùng để đặt chiều cao mục).</summary>
    public int PreferredHeightForWidth(int width)
    {
        if (_games.Count == 0) return RailTitle.Length > 0 ? HeaderH : 0;
        var cardH = CardHeightFor(CardWidthFor(ColumnWidth(Math.Max(280, width))));
        return HeaderH + cardH + (ShowTags ? TagsH : 0) + 8;
    }

    private Rectangle CellRect(int visibleSlot)
    {
        var inner = InnerRect();
        var cardW = CardWidthFor(inner.Width);
        var cardH = CardHeightFor(cardW);
        return new Rectangle(inner.X + visibleSlot * (cardW + Gap), HeaderH, cardW, cardH);
    }

    private int VisibleOnScreen => Math.Min(VisibleCount, Math.Max(0, _games.Count - _offset));

    private Rectangle PrevButtonRect()
    {
        var inner = InnerRect();
        return new Rectangle(inner.Right - 68, 4, 30, 28);
    }

    private Rectangle NextButtonRect()
    {
        var inner = InnerRect();
        return new Rectangle(inner.Right - 34, 4, 30, 28);
    }

    private bool CanPageRight => _offset + VisibleCount < _games.Count;
    private bool CanPageLeft => _offset > 0;

    private int IndexAt(Point p)
    {
        if (p.Y < HeaderH) return -1;
        for (var slot = 0; slot < VisibleOnScreen; slot++)
        {
            if (CellRect(slot).Contains(p)) return _offset + slot;
        }
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var idx = IndexAt(e.Location);
        var onButton = PrevButtonRect().Contains(e.Location) || NextButtonRect().Contains(e.Location);
        Cursor = idx >= 0 || onButton ? Cursors.Hand : Cursors.Default;
        if (idx == _hoverIndex) return;
        _hoverIndex = idx;
        CellHovered?.Invoke(
            idx >= 0 ? _games[idx] : null,
            idx >= 0 ? RectangleToScreen(CellRect(idx - _offset)) : Rectangle.Empty);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoverIndex >= 0)
        {
            _hoverIndex = -1;
            Cursor = Cursors.Default;
            CellHovered?.Invoke(null, Rectangle.Empty);
        }
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left) return;
        if (PrevButtonRect().Contains(e.Location) && CanPageLeft)
        {
            _offset = Math.Max(0, _offset - VisibleCount);
            _hoverIndex = -1;
            Invalidate();
            return;
        }
        if (NextButtonRect().Contains(e.Location) && CanPageRight)
        {
            _offset = Math.Min(_games.Count - VisibleCount, _offset + VisibleCount);
            _hoverIndex = -1;
            Invalidate();
            return;
        }
        var idx = IndexAt(e.Location);
        if (idx >= 0) GameClicked?.Invoke(_games[idx]);
    }

    private static int DiscountPercent(GameDto g) =>
        g.Price > 0 && g.SalePrice.HasValue && g.SalePrice.Value < g.Price
            ? (int)Math.Round((1 - (double)g.SalePrice.Value / (double)g.Price) * 100)
            : 0;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(FrostyTheme.Page);
        var inner = InnerRect();

        using var titleFont = new Font("Segoe UI", 13F, FontStyle.Bold);
        using var arrowFont = new Font("Segoe UI", 14F, FontStyle.Bold);
        using var badgeFont = new Font("Segoe UI", 9F, FontStyle.Bold);
        using var oldFont = new Font("Segoe UI", 9F, FontStyle.Strikeout);
        using var newFont = new Font("Segoe UI", 10F, FontStyle.Bold);
        using var pillFont = new Font("Segoe UI", 8.5F);

        if (RailTitle.Length > 0)
        {
            TextRenderer.DrawText(g, RailTitle, titleFont,
                new Rectangle(inner.X + 2, 6, Math.Max(10, inner.Width - 80), 24),
                Color.White, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }

        foreach (var (rect, label, enabled) in new[]
        {
            (PrevButtonRect(), "‹", CanPageLeft),
            (NextButtonRect(), "›", CanPageRight)
        })
        {
            using var brush = new SolidBrush(enabled ? FrostyTheme.Panel : FrostyTheme.PanelSoft);
            g.FillRectangle(brush, rect);
            TextRenderer.DrawText(g, label, arrowFont, rect,
                enabled ? FrostyTheme.Text : FrostyTheme.TextMuted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        if (_games.Count == 0) return;

        for (var slot = 0; slot < VisibleOnScreen; slot++)
        {
            var i = _offset + slot;
            var game = _games[i];
            var rect = CellRect(slot);
            var img = i < _images.Count ? _images[i] : null;
            if (img is not null)
            {
                var scale = Math.Max((double)rect.Width / img.Width, (double)rect.Height / img.Height);
                var w = (int)(img.Width * scale);
                var h = (int)(img.Height * scale);
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
                g.DrawImage(img, rect.X - (w - rect.Width) / 2, rect.Y - (h - rect.Height) / 2, w, h);
            }
            else
            {
                GeneratedCover.Draw(g, rect, game.Title);
            }

            // Khối giá đè góc dưới-phải như thẻ Ưu đãi.
            var pct = DiscountPercent(game);
            var effective = pct > 0 ? game.SalePrice!.Value : game.Price;
            var priceTexts = new List<(string Text, Font Font, Color Color, Color? ChipBg)>();
            if (pct > 0)
            {
                priceTexts.Add(($"-{pct}%", badgeFont, FrostyTheme.Lime, FrostyTheme.DiscountBg));
                priceTexts.Add((FrostyTheme.FormatPrice(game.Price), oldFont, FrostyTheme.TextMuted, null));
            }
            priceTexts.Add((effective <= 0 ? "Miễn phí" : FrostyTheme.FormatPrice(effective),
                newFont, effective <= 0 ? Color.White : FrostyTheme.Lime, null));

            var totalW = 0;
            foreach (var (text, font, _, chip) in priceTexts)
                totalW += TextRenderer.MeasureText(text, font, new Size(int.MaxValue, 0), TextFormatFlags.NoPadding).Width + (chip is not null ? 10 : 6);
            var priceRect = new Rectangle(rect.Right - totalW - 10, rect.Bottom - 28, totalW, 22);
            using (var brush = new SolidBrush(Color.FromArgb(200, 13, 18, 24)))
                g.FillRectangle(brush, priceRect);

            var x = priceRect.X + 5;
            foreach (var (text, font, color, chip) in priceTexts)
            {
                var tw = TextRenderer.MeasureText(text, font, new Size(int.MaxValue, 0), TextFormatFlags.NoPadding).Width;
                if (chip is not null)
                {
                    using var brush = new SolidBrush(chip.Value);
                    g.FillRectangle(brush, x, priceRect.Y + 3, tw + 8, priceRect.Height - 6);
                    TextRenderer.DrawText(g, text, font, new Rectangle(x + 4, priceRect.Y + 2, tw, priceRect.Height - 4),
                        color, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                    x += tw + 8 + 5;
                }
                else
                {
                    TextRenderer.DrawText(g, text, font, new Rectangle(x, priceRect.Y + 2, tw, priceRect.Height - 4),
                        color, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                    x += tw + 6;
                }
            }

            if (ShowTags)
            {
                var pillY = rect.Bottom + 6;
                var px = rect.X;
                foreach (var genre in game.GenreNames.Take(5))
                {
                    var tw = TextRenderer.MeasureText(genre, pillFont, new Size(int.MaxValue, 0), TextFormatFlags.NoPadding).Width;
                    var pillW = tw + 12;
                    if (px + pillW > rect.Right) break;
                    using (var brush = new SolidBrush(FrostyTheme.PanelSoft))
                        g.FillRectangle(brush, px, pillY, pillW, 18);
                    TextRenderer.DrawText(g, genre, pillFont,
                        new Rectangle(px + 6, pillY + 2, tw, 16), FrostyTheme.Text,
                        TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                    px += pillW + 4;
                }
            }
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            foreach (var img in _images) img?.Dispose();
            _images.Clear();
        }
        base.Dispose(disposing);
    }
}
