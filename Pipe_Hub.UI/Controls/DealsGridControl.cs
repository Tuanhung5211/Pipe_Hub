using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Controls;

/// <summary>
/// Lưới "Ưu đãi đặc biệt" kiểu PipeWeb: tối đa 8 capsule (4x2) tự vẽ trong một control duy nhất.
/// Ảnh chỉ tải cho các ô hiển thị qua ImageCache dùng chung; nhãn góc trên-trái theo mức giảm,
/// khối giá đè góc dưới-phải. Hover/bấm qua hit-test ô.
/// </summary>
public sealed class DealsGridControl : Control
{
    private const int Cols = 4;
    private const int MaxRows = 2;
    private const int Gap = 8;

    private List<GameDto> _games = new();

    /// <summary>Số game đang hiển thị (tối đa 8) — dùng cho log bố cục.</summary>
    public int GameCount => _games.Count;
    private readonly List<Image?> _images = new();
    private ImageCache? _cache;
    private int _hoverIndex = -1;

    /// <summary>Người dùng bấm vào một ô game.</summary>
    public event Action<GameDto>? GameClicked;

    /// <summary>Đang rê trên ô game (kèm hình chữ nhật màn hình của ô) hoặc rời khỏi mọi ô (game = null).</summary>
    public event Action<GameDto?, Rectangle>? CellHovered;

    public DealsGridControl()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        TabStop = false;
        BackColor = FrostyTheme.Page;
    }

    /// <summary>Gán danh sách game (tối đa 8 ô) và tải ảnh bìa cho các ô sẽ hiện.</summary>
    public void Bind(IReadOnlyList<GameDto> games, ImageCache cache)
    {
        _cache = cache;
        _games = games.Take(Cols * MaxRows).ToList();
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

    private int CellWidthFor(int width) => Math.Max(80, (width - (Cols - 1) * Gap) / Cols);
    private static int CellHeightFor(int cellW) => Math.Max(40, cellW * 353 / 616);

    private int Rows => Math.Max(1, (int)Math.Ceiling(_games.Count / (double)Cols));

    /// <summary>Chiều cao cần thiết cho một chiều rộng cho trước (form cha dùng để đặt chiều cao vùng ưu đãi).</summary>
    public int PreferredHeightForWidth(int width)
    {
        var cellH = CellHeightFor(CellWidthFor(width));
        var rows = Math.Min(Rows, MaxRows);
        return rows * cellH + (rows - 1) * Gap;
    }

    private Rectangle CellRect(int index)
    {
        var cellW = CellWidthFor(ClientSize.Width);
        var cellH = CellHeightFor(cellW);
        var col = index % Cols;
        var row = index / Cols;
        return new Rectangle(col * (cellW + Gap), row * (cellH + Gap), cellW, cellH);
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
        if (idx == _hoverIndex) return;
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

    private static int DiscountPercent(GameDto g) =>
        g.Price > 0 && g.SalePrice.HasValue && g.SalePrice.Value < g.Price
            ? (int)Math.Round((1 - (double)g.SalePrice.Value / (double)g.Price) * 100)
            : 0;

    // Nhãn theo mức giảm như bản web (DealLabel): ≥75% giảm sâu, ≥60% ưu đãi hôm nay, còn lại ưu đãi cuối tuần.
    private static string DealLabel(int pct) =>
        pct >= 75 ? "GIẢM SÂU" : pct >= 60 ? "ƯU ĐÃI HÔM NAY" : "ƯU ĐÃI CUỐI TUẦN";

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(FrostyTheme.Page);

        using var labelFont = new Font("Segoe UI", 8F, FontStyle.Bold);
        using var badgeFont = new Font("Segoe UI", 9F, FontStyle.Bold);
        using var oldFont = new Font("Segoe UI", 9F, FontStyle.Strikeout);
        using var newFont = new Font("Segoe UI", 10F, FontStyle.Bold);

        for (var i = 0; i < _games.Count; i++)
        {
            var game = _games[i];
            var rect = CellRect(i);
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

            // Nhãn mức ưu đãi ở góc trên-trái.
            var pct = DiscountPercent(game);
            var label = DealLabel(pct);
            var labelSize = TextRenderer.MeasureText(label, labelFont, new Size(int.MaxValue, 0), TextFormatFlags.NoPadding);
            var labelRect = new Rectangle(rect.X + 6, rect.Y + 6, labelSize.Width + 10, labelSize.Height + 5);
            using (var brush = new SolidBrush(Color.FromArgb(215, 13, 18, 24)))
                g.FillRectangle(brush, labelRect);
            TextRenderer.DrawText(g, label, labelFont,
                new Rectangle(labelRect.X + 5, labelRect.Y + 2, labelSize.Width, labelSize.Height),
                Color.White, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);

            // Khối giá đè góc dưới-phải: chip % (nếu giảm) + giá gốc gạch + giá cuối.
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
