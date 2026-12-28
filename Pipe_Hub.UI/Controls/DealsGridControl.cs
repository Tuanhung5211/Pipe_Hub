using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Controls;

/// <summary>
/// Lưới ưu đãi và bìa sự kiện. Bìa dọc ghép giá lên góc dưới, thẻ ngang dành hàng riêng.
/// </summary>
public sealed class DealsGridControl : Control
{
    private readonly bool _posters;
    internal bool ShowTitles;
    private int TitleHeight => ShowTitles ? FrostyTheme.StorePixels(28, DeviceDpi) : 0;
    internal Rectangle ImageBounds(Rectangle cell) => _posters ? cell :
        new(cell.X, cell.Y, cell.Width, cell.Height - PriceHeight(DeviceDpi) - TitleHeight);
    private int _columns = 4;
    private int MaxRows => _posters ? 1 : 4;
    private int Gap => FrostyTheme.StorePixels(_posters ? 16 : 12, DeviceDpi);
    // Các file library_600x900.jpg hiện có thực tế chỉ rộng 300 px.
    internal int PosterRowWidth(int width) => Math.Min(width, 3 * 360 + 2 * Gap);
    internal static int PriceHeight(int dpi) => FrostyTheme.StorePixels(28, dpi);

    private List<GameDto> _games = new();

    /// <summary>Số game đang hiển thị.</summary>
    public int GameCount => _games.Count;
    private readonly List<Image?> _images = new();
    private ImageCache? _cache;
    private int _hoverIndex = -1;

    /// <summary>Người dùng bấm vào một ô game.</summary>
    public event Action<GameDto>? GameClicked;

    /// <summary>Đang rê trên ô game (kèm hình chữ nhật màn hình của ô) hoặc rời khỏi mọi ô (game = null).</summary>
    public event Action<GameDto?, Rectangle>? CellHovered;

    public DealsGridControl() : this(false) { }

    internal DealsGridControl(bool posters)
    {
        _posters = posters;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        TabStop = false;
        BackColor = posters ? FrostyTheme.CampaignBase : FrostyTheme.Panel;
    }

    /// <summary>Gán danh sách game và tải ảnh bìa cho các ô sẽ hiện.</summary>
    public void Bind(IReadOnlyList<GameDto> games, ImageCache cache) => Bind(games, cache, false);

    internal void Bind(IReadOnlyList<GameDto> games, ImageCache cache, bool threeColumns)
    {
        _columns = _posters || threeColumns ? 3 : 4;
        _cache = cache;
        _games = games.Take(_columns * MaxRows).ToList();
        foreach (var img in _images) img?.Dispose();
        _images.Clear();
        for (var i = 0; i < _games.Count; i++) _images.Add(null);
        _hoverIndex = -1;
        for (var i = 0; i < _games.Count; i++) LoadCellImage(i, _games[i]);
        Invalidate();
    }

    private async void LoadCellImage(int index, GameDto game)
    {
        if (_cache is null) return;
        var img = await _cache.GetCopyAsync(_posters ? PosterPath(game) : CapsulePath(game.CoverImagePath));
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

    internal static string? PosterPath(GameDto game)
    {
        var folder = Path.GetDirectoryName(SteamGameCard.ResolveImagePath(game.CoverImagePath));
        if (string.IsNullOrEmpty(folder)) return null;
        var path = Path.Combine(folder, "library_600x900.jpg");
        return File.Exists(path) ? path : null;
    }

    internal static string? CapsulePath(string? cover)
    {
        var path = SteamGameCard.ResolveImagePath(cover);
        if (path is not null && Path.GetFileName(path).Equals("cover.jpg", StringComparison.OrdinalIgnoreCase))
        {
            var capsule = Path.Combine(Path.GetDirectoryName(path) ?? "", "capsule_616x353.jpg");
            if (File.Exists(capsule)) path = capsule;
        }
        return path;
    }

    private int CellWidthFor(int width) => Math.Max(80, (width - (_columns - 1) * Gap) / _columns);
    private int CellHeightFor(int cellW) => _posters ? cellW * 6 / 5 :
        Math.Max(40, (cellW * 9 + 8) / 16) + PriceHeight(DeviceDpi) + TitleHeight;

    private int Rows => Math.Max(1, (int)Math.Ceiling(_games.Count / (double)_columns));

    /// <summary>Chiều cao cần thiết cho một chiều rộng cho trước (form cha dùng để đặt chiều cao vùng ưu đãi).</summary>
    public int PreferredHeightForWidth(int width)
    {
        if (_games.Count == 0) return 0;
        var cellH = CellHeightFor(CellWidthFor(width));
        var rows = Math.Min(Rows, MaxRows);
        return rows * cellH + (rows - 1) * Gap;
    }

    private Rectangle CellRect(int index)
    {
        var cellW = CellWidthFor(ClientSize.Width);
        var cellH = CellHeightFor(cellW);
        var col = index % _columns;
        var row = index / _columns;
        // Phân đều các pixel lẻ để cạnh phải trùng với đường kẻ ở tiêu đề.
        int usable = ClientSize.Width - (_columns - 1) * Gap;
        int left = col * usable / _columns;
        int right = (col + 1) * usable / _columns;
        return new Rectangle(left + col * Gap, row * (cellH + Gap), right - left, cellH);
    }

    private int IndexAt(Point p)
    {
        for (var i = 0; i < _games.Count; i++)
            if (CellRect(i).Contains(p)) return i;
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var idx = IndexAt(e.Location);
        Cursor = idx >= 0 ? Cursors.Hand : Cursors.Default;
        if (idx < 0 && _hoverIndex < 0) return;
        _hoverIndex = idx;
        CellHovered?.Invoke(
            idx >= 0 ? _games[idx] : null,
            idx >= 0 ? RectangleToScreen(CellRect(idx)) : Rectangle.Empty);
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
        var idx = IndexAt(e.Location);
        if (idx >= 0) GameClicked?.Invoke(_games[idx]);
    }

    internal static int DiscountPercent(GameDto g) =>
        g.Price > 0 && g.SalePrice.HasValue && g.SalePrice.Value < g.Price
            ? (int)Math.Round((1 - (double)g.SalePrice.Value / (double)g.Price) * 100)
            : 0;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        for (var i = 0; i < _games.Count; i++)
        {
            var rect = CellRect(i);
            if (!rect.IntersectsWith(e.ClipRectangle) || rect.Width <= 0) continue;
            var game = _games[i];
            var art = ImageBounds(rect);
            if (_images[i] is { } img) FrostyTheme.DrawStoreImage(g, img, art, alignTop: _posters);
            else if (art.Width > 0) GeneratedCover.Draw(g, art, game.Title);
            if (ShowTitles)
            {
                TextRenderer.DrawText(g, game.Title, FrostyTheme.StoreText(DeviceDpi).Nav,
                    new Rectangle(rect.Left, art.Bottom, rect.Width, TitleHeight), FrostyTheme.StoreWhite,
                    TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.EndEllipsis);
            }
            DrawPrice(g, rect, game, DiscountPercent(game), DeviceDpi);
        }
    }

    internal static void DrawPrice(Graphics g, Rectangle rect, GameDto game, int pct, int dpi)
    {
        int Px(int value) => FrostyTheme.StorePixels(value, dpi);
        var fonts = FrostyTheme.StoreText(dpi);
        const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine |
            TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.PreserveGraphicsClipping;
        int Measure(string value, Font font) => TextRenderer.MeasureText(g, value, font, Size.Empty, flags).Width;
        using var overlay = new SolidBrush(FrostyTheme.StorePrice);
        using var chip = new SolidBrush(FrostyTheme.DiscountBright);
        var final = FrostyTheme.FormatPrice(pct > 0 ? game.SalePrice!.Value : game.Price);
        var old = FrostyTheme.FormatPrice(game.Price);
        var discount = $"-{pct}%";
        var font = fonts.Nav;
        var oldFont = fonts.OldPrice;
        int pad = Px(5);
        int finalW = Measure(final, font);
        int oldW = pct > 0 ? Measure(old, oldFont) + pad : 0;
        int chipW = pct > 0 ? Measure(discount, font) + 2 * pad : 0;
        int total = finalW + oldW + chipW + 2 * pad;
        if (total > rect.Width)
        {
            font = fonts.SmallBold;
            pad = Px(2);
            finalW = Measure(final, font);
            oldW = pct > 0 ? Measure(old, oldFont) + pad : 0;
            chipW = pct > 0 ? Measure(discount, font) + 2 * pad : 0;
            total = finalW + oldW + chipW + 2 * pad;
        }
        // Ở cửa sổ rất hẹp, ưu tiên giá bán và % giảm, không vẽ lấn sang ô bên trái.
        bool showOld = total <= rect.Width && pct > 0;
        if (!showOld) total -= oldW;
        total = Math.Min(total, rect.Width);
        int height = PriceHeight(dpi);
        var price = new Rectangle(rect.Right - total, rect.Bottom - height, total, height);
        g.FillRectangle(overlay, price);
        if (pct > 0)
        {
            var badge = new Rectangle(price.X, price.Y, chipW, height);
            g.FillRectangle(chip, badge);
            TextRenderer.DrawText(g, discount, font, badge, FrostyTheme.StorePrice, flags);
            if (showOld)
            {
                var original = new Rectangle(badge.Right + pad, price.Y, oldW - pad, height);
                TextRenderer.DrawText(g, old, oldFont, original, FrostyTheme.TextMuted, flags);
            }
        }
        int amountW = Math.Max(1, Math.Min(finalW, total - chipW - pad));
        var amount = new Rectangle(rect.Right - pad - amountW, price.Y, amountW, height);
        TextRenderer.DrawText(g, final, font, amount, FrostyTheme.StoreWhite, flags);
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
