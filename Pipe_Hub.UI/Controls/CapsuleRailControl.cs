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
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal int Columns { get; init; } = 4;
    private int VisibleCount => Math.Max(1, Columns);
    private int Gap => FrostyTheme.StorePixels(12, DeviceDpi);
    private int HeaderH => FrostyTheme.StorePixels(50, DeviceDpi);
    private int TagsH => FrostyTheme.StorePixels(32, DeviceDpi);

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
        var img = await _cache.GetCopyAsync(DealsGridControl.CapsulePath(game.CoverImagePath));
        if (img is null) return;
        if (IsDisposed || index >= _images.Count || !ReferenceEquals(_games[index], game))
        {
            img.Dispose();
            return;
        }
        _images[index]?.Dispose();
        _images[index] = img;
        if (index >= _offset && index < _offset + VisibleOnScreen)
            Invalidate(CellRect(index - _offset));
    }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal bool FitParent { get; init; }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal bool Showcase { get; init; }
    private int Inset => Showcase ? FrostyTheme.StorePixels(46, DeviceDpi) : 0;
    private Rectangle InnerRect() => FitParent ? Rectangle.Inflate(ClientRectangle, -Inset, 0)
        : FrostyTheme.StoreSectionBounds(this, Width);

    private int CardWidthFor(int colW) => Math.Max(80, (colW - (VisibleCount - 1) * Gap) / VisibleCount);
    private int CardHeightFor(int cardW) => Math.Max(40, cardW * 353 / 616) + DealsGridControl.PriceHeight(DeviceDpi);

    /// <summary>Chiều cao cần thiết cho một chiều rộng cho trước (form cha dùng để đặt chiều cao mục).</summary>
    public int PreferredHeightForWidth(int width)
    {
        if (_games.Count == 0) return RailTitle.Length > 0 ? HeaderH : 0;
        var cardH = CardHeightFor(CardWidthFor(FitParent ? width - 2 * Inset : FrostyTheme.StoreSectionBounds(this, width).Width));
        return HeaderH + cardH + (ShowTags ? TagsH : 0) + (Showcase ? Gap * 3 : 8);
    }

    private Rectangle CellRect(int visibleSlot)
    {
        var inner = InnerRect();
        var cardW = CardWidthFor(inner.Width);
        var cardH = CardHeightFor(cardW);
        return new Rectangle(inner.X + visibleSlot * (cardW + Gap), HeaderH, cardW, cardH);
    }

    private int VisibleOnScreen => Math.Min(VisibleCount, Math.Max(0, _games.Count - _offset));

    private Rectangle SideArrow(bool right)
    {
        int half = Gap * 3;
        var cell = CellRect(0);
        return new Rectangle(right ? Width - Inset + Gap / 2 : 0, cell.Top + cell.Height / 2 - half,
            Inset - Gap / 2, half * 2);
    }

    private Rectangle PrevButtonRect()
    {
        var inner = InnerRect();
        if (Showcase) return SideArrow(false);
        return new Rectangle(inner.Right - 68, HeaderH - 35, 30, 28);
    }

    private Rectangle NextButtonRect()
    {
        var inner = InnerRect();
        if (Showcase) return SideArrow(true);
        return new Rectangle(inner.Right - 34, HeaderH - 35, 30, 28);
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
        if (idx < 0 && _hoverIndex < 0) return;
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
            _offset = Showcase ? (_offset - 1) / VisibleCount * VisibleCount : Math.Max(0, _offset - VisibleCount);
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

    internal static int DiscountPercent(GameDto g) =>
        g.Price > 0 && g.SalePrice.HasValue && g.SalePrice.Value < g.Price
            && (g.SaleStartAt is null || g.SaleStartAt <= DateTime.UtcNow)
            && (g.SaleEndAt is null || g.SaleEndAt >= DateTime.UtcNow)
            ? (int)Math.Round((1 - (double)g.SalePrice.Value / (double)g.Price) * 100)
            : 0;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(FrostyTheme.Panel);
        var inner = InnerRect();
        var fonts = FrostyTheme.StoreText(DeviceDpi);
        var titleFont = fonts.Price;
        var arrowFont = fonts.Section;
        var pillFont = fonts.Caption;

        if (Showcase && _games.Count > 0)
        {
            var panel = Rectangle.Inflate(ClientRectangle, Gap - Inset, 0);
            if (panel.Width > 0 && panel.Height > 0)
            {
                using var fill = new System.Drawing.Drawing2D.LinearGradientBrush(panel, FrostyTheme.DetailRail,
                    FrostyTheme.HoverPanel, 90f);
                g.FillRectangle(fill, panel);
                int trackY = Height - Gap * 3 / 2;
                using var track = new SolidBrush(FrostyTheme.Panel);
                using var progress = new SolidBrush(FrostyTheme.TextMuted);
                g.FillRectangle(track, inner.Left, trackY, inner.Width, 3);
                g.FillRectangle(progress, inner.Left + inner.Width * _offset / _games.Count, trackY,
                    inner.Width * VisibleOnScreen / _games.Count, 3);
            }
        }

        if (RailTitle.Length > 0)
        {
            TextRenderer.DrawText(g, RailTitle, titleFont,
                new Rectangle(inner.X, 9, Math.Max(10, inner.Width - 80), HeaderH - 12),
                FrostyTheme.StoreWhite, TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }

        if (_games.Count > VisibleCount)
        foreach (var (rect, label, enabled) in new[]
        {
            (PrevButtonRect(), "‹", CanPageLeft),
            (NextButtonRect(), "›", CanPageRight)
        })
        {
            if (Showcase)
            {
                int x = rect.Left + rect.Width / 2, y = rect.Top + rect.Height / 2;
                int dx = label == "‹" ? Gap / 2 : -Gap / 2;
                using var pen = new Pen(enabled ? FrostyTheme.Text : FrostyTheme.HoverPanel, Gap / 3f);
                var state = g.Save();
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.DrawLines(pen, new Point[] { new(x + dx, y - Gap), new(x - dx, y), new(x + dx, y + Gap) });
                g.Restore(state);
                continue;
            }
            using var brush = new SolidBrush(enabled ? FrostyTheme.StoreWishlist : FrostyTheme.PanelSoft);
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
            if (e.ClipRectangle.IntersectsWith(rect))
            {
                var art = rect;
                art.Height -= DealsGridControl.PriceHeight(DeviceDpi);
                if (Showcase)
                {
                    using var strip = new SolidBrush(FrostyTheme.StorePrice);
                    g.FillRectangle(strip, rect);
                }
                if (_images[i] is { } img) FrostyTheme.DrawStoreImage(g, img, art);
                else GeneratedCover.Draw(g, art, game.Title);
                DealsGridControl.DrawPrice(g, rect, game, DiscountPercent(game), DeviceDpi);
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
                    int tagH = pillFont.Height + 4;
                    using (var brush = new SolidBrush(FrostyTheme.StoreWishlist))
                        g.FillRectangle(brush, px, pillY, pillW, tagH);
                    TextRenderer.DrawText(g, genre, pillFont,
                        new Rectangle(px + 6, pillY + 2, tw, pillFont.Height), FrostyTheme.Text,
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
