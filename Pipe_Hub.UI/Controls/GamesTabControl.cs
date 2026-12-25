using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Controls;

/// <summary>
/// Cụm 3 tab kiểu PipeWeb (Đợt B): danh sách 65% + ô xem trước 35% — tab Mới phát hành phổ biến /
/// Bán chạy nhất / Ưu đãi Giáng sinh theo ListGroup (new/hot/sale). Rê chuột lên hàng đổi nội dung
/// xem trước (mô tả, đánh giá thật từ steam-meta, thể loại, ảnh chụp); bấm hàng mở chi tiết.
/// Tự vẽ một control duy nhất như DealsGridControl để cuộn ổn định.
/// </summary>
public sealed class GamesTabControl : Control
{
    private const int TabsH = 34;
    private const int BodyTop = 44;
    private const int RowH = 72;
    private const int RowGap = 4;
    private const int MaxRows = 10;
    private const string DefaultTab = "hot";

    private static readonly (string Key, string Label)[] Tabs =
    {
        ("new", "Game mới phát hành phổ biến"),
        ("hot", "Bán chạy nhất"),
        ("sale", "Ưu đãi Giáng sinh")
    };

    private Dictionary<string, List<GameDto>> _groups = new();
    private readonly Dictionary<int, Image?> _rowImages = new();
    private ImageCache? _cache;
    private string _activeTab = DefaultTab;
    private int _hoverRow = -1;
    private GameDto? _previewGame;
    private readonly List<Image> _previewImages = new();
    private int _previewImagesForId = -1;
    private Rectangle _seeMoreTabRect = Rectangle.Empty;
    private Rectangle _seeMoreAllRect = Rectangle.Empty;

    /// <summary>Người dùng bấm vào một hàng game.</summary>
    public event Action<GameDto>? GameClicked;

    /// <summary>Bấm "Xem thêm ..." — form cha mở trang Khám phá với chế độ tương ứng (hot/sale/new hoặc "all").</summary>
    public event Action<string>? SeeMoreClicked;

    public GamesTabControl()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        TabStop = false;
        BackColor = FrostyTheme.Page;
    }

    /// <summary>Gán 3 nhóm game (new/hot/sale, tối đa 10 mỗi nhóm) và tải ảnh bìa các hàng.</summary>
    public void Bind(IReadOnlyDictionary<string, IReadOnlyList<GameDto>> groups, ImageCache cache)
    {
        _cache = cache;
        _groups = groups.ToDictionary(kv => kv.Key, kv => kv.Value.Take(MaxRows).ToList());
        foreach (var img in _rowImages.Values) img?.Dispose();
        _rowImages.Clear();
        foreach (var game in _groups.Values.SelectMany(g => g))
        {
            _rowImages.TryAdd(game.Id, null);
            LoadRowImage(game);
        }
        if (!_groups.ContainsKey(_activeTab)) _activeTab = DefaultTab;
        _hoverRow = -1;
        SetPreview(CurrentRows.FirstOrDefault());
        Invalidate();
    }

    private async void LoadRowImage(GameDto game)
    {
        if (_cache is null) return;
        var img = await _cache.GetCopyAsync(SteamGameCard.ResolveImagePath(game.CoverImagePath));
        if (img is null) return;
        if (IsDisposed || !_rowImages.ContainsKey(game.Id))
        {
            img.Dispose();
            return;
        }
        _rowImages[game.Id]?.Dispose();
        _rowImages[game.Id] = img;
        var idx = CurrentRows.FindIndex(g => g.Id == game.Id);
        if (idx >= 0) Invalidate(RowRect(idx));
    }

    private List<GameDto> CurrentRows =>
        _groups.TryGetValue(_activeTab, out var rows) ? rows : new List<GameDto>();

    /// <summary>Tổng số hàng của tab đang chọn (để log bố cục).</summary>
    public int CurrentRowCount => CurrentRows.Count;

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

    private Rectangle ListRect()
    {
        var inner = InnerRect();
        var listW = Math.Max(200, (inner.Width - 16) * 65 / 100);
        return new Rectangle(inner.X, BodyTop, listW, ClientSize.Height - BodyTop);
    }

    private Rectangle PreviewRect()
    {
        var inner = InnerRect();
        var list = ListRect();
        return new Rectangle(list.Right + 16, BodyTop, Math.Max(120, inner.Right - list.Right - 16), ListRect().Height);
    }

    private int RowsHeight(int count) =>
        count <= 0 ? RowH : count * RowH + (count - 1) * RowGap;

    /// <summary>Chiều cao cần thiết: hàng tab + danh sách (tối đa 10 hàng của tab đang chọn) + dòng Xem thêm.</summary>
    public int PreferredHeightForWidth(int width)
    {
        var rows = Math.Max(1, Math.Min(MaxRows, CurrentRows.Count == 0
            ? (_groups.Values.MaxBy(g => g.Count)?.Count ?? 0)
            : CurrentRows.Count));
        return BodyTop + RowsHeight(rows) + 30;
    }

    private Rectangle RowRect(int index)
    {
        var list = ListRect();
        return new Rectangle(list.X, BodyTop + index * (RowH + RowGap), list.Width, RowH);
    }

    private Rectangle TabRect(int index, Font font)
    {
        var inner = InnerRect();
        var x = inner.X;
        for (var i = 0; i < index; i++)
            x += TextRenderer.MeasureText(Tabs[i].Label, font, new Size(int.MaxValue, 0), TextFormatFlags.NoPadding).Width + 28;
        var w = TextRenderer.MeasureText(Tabs[index].Label, font, new Size(int.MaxValue, 0), TextFormatFlags.NoPadding).Width;
        return new Rectangle(x, 4, w + 16, TabsH - 4);
    }

    private int TabIndexAt(Point p)
    {
        using var font = new Font("Segoe UI", 11.5F, FontStyle.Bold);
        for (var i = 0; i < Tabs.Length; i++)
            if (TabRect(i, font).Contains(p)) return i;
        return -1;
    }

    private int RowIndexAt(Point p)
    {
        var rows = CurrentRows;
        for (var i = 0; i < rows.Count; i++)
            if (RowRect(i).Contains(p)) return i;
        return -1;
    }

    private void SetPreview(GameDto? game)
    {
        if (ReferenceEquals(_previewGame, game)) return;
        _previewGame = game;
        LoadPreviewImages(game);
    }

    private async void LoadPreviewImages(GameDto? game)
    {
        foreach (var img in _previewImages) img.Dispose();
        _previewImages.Clear();
        _previewImagesForId = -1;
        if (game is null || _cache is null) return;

        var paths = ParseStringArray(game.ScreenshotsJson);
        if (!string.IsNullOrWhiteSpace(game.CoverImagePath)) paths.Add(game.CoverImagePath);
        foreach (var path in paths.Take(4))
        {
            var img = await _cache.GetCopyAsync(SteamGameCard.ResolveImagePath(path));
            if (img is null) continue;
            if (IsDisposed || !ReferenceEquals(_previewGame, game))
            {
                img.Dispose();
                return;
            }
            _previewImages.Add(img);
            _previewImagesForId = game.Id;
            Invalidate(PreviewRect());
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var tabIdx = TabIndexAt(e.Location);
        var rowIdx = tabIdx >= 0 ? -1 : RowIndexAt(e.Location);
        var onSeeMore = _seeMoreTabRect.Contains(e.Location) || _seeMoreAllRect.Contains(e.Location);
        Cursor = tabIdx >= 0 || rowIdx >= 0 || onSeeMore ? Cursors.Hand : Cursors.Default;

        if (rowIdx != _hoverRow)
        {
            _hoverRow = rowIdx;
            if (rowIdx >= 0) SetPreview(CurrentRows[rowIdx]);
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoverRow >= 0)
        {
            _hoverRow = -1;
            Invalidate();
        }
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left) return;

        var tabIdx = TabIndexAt(e.Location);
        if (tabIdx >= 0)
        {
            _activeTab = Tabs[tabIdx].Key;
            _hoverRow = -1;
            SetPreview(CurrentRows.FirstOrDefault());
            Invalidate();
            return;
        }
        if (_seeMoreTabRect.Contains(e.Location))
        {
            SeeMoreClicked?.Invoke(_activeTab);
            return;
        }
        if (_seeMoreAllRect.Contains(e.Location))
        {
            SeeMoreClicked?.Invoke("all");
            return;
        }
        var rowIdx = RowIndexAt(e.Location);
        if (rowIdx >= 0) GameClicked?.Invoke(CurrentRows[rowIdx]);
    }

    private static int DiscountPercent(GameDto g) =>
        g.Price > 0 && g.SalePrice.HasValue && g.SalePrice.Value < g.Price
            ? (int)Math.Round((1 - (double)g.SalePrice.Value / (double)g.Price) * 100)
            : 0;

    private static List<string> ParseStringArray(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new List<string>();
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return new List<string>();
            return doc.RootElement.EnumerateArray()
                .Where(x => x.ValueKind == JsonValueKind.String)
                .Select(x => x.GetString() ?? string.Empty)
                .Where(s2 => !string.IsNullOrWhiteSpace(s2))
                .ToList();
        }
        catch
        {
            return new List<string>();
        }
    }

    // Mô tả xem trước: bỏ HTML, giải mã thực thể, gộp khoảng trắng như hộp hover.
    private static string StripHtml(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        var noTags = Regex.Replace(text, "<[^>]+>", " ");
        var decoded = WebUtility.HtmlDecode(noTags);
        return Regex.Replace(decoded, "\\s+", " ").Trim();
    }

    private static string ReviewLine(GameDto game)
    {
        if (game.SteamReviewCount < 10) return string.Empty;
        if (!SteamMeta.TryGetPositiveRatio(game.FrostyKey, out var ratio)) return string.Empty;
        return $"Đánh giá chung: {ReviewBadge.GetLevelLabelFromPct(ratio * 100)} ({game.SteamReviewCount:N0})";
    }

    private static void DrawCropped(Graphics g, Image img, Rectangle bounds)
    {
        var scale = Math.Max((double)bounds.Width / img.Width, (double)bounds.Height / img.Height);
        var w = (int)(img.Width * scale);
        var h = (int)(img.Height * scale);
        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
        g.DrawImage(img, bounds.X - (w - bounds.Width) / 2, bounds.Y - (h - bounds.Height) / 2, w, h);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(FrostyTheme.Page);
        var inner = InnerRect();

        using var tabFont = new Font("Segoe UI", 11.5F, FontStyle.Bold);
        using var titleFont = new Font("Segoe UI", 14F, FontStyle.Bold);
        using var subFont = new Font("Segoe UI", 9.5F);
        using var pillFont = new Font("Segoe UI", 8.5F);
        using var chipFont = new Font("Segoe UI", 9F, FontStyle.Bold);
        using var oldFont = new Font("Segoe UI", 9F, FontStyle.Strikeout);
        using var finalFont = new Font("Segoe UI", 11F, FontStyle.Bold);
        using var linkFont = new Font("Segoe UI", 9.5F, FontStyle.Underline);

        // Hàng tab với gạch chân khi chọn.
        for (var i = 0; i < Tabs.Length; i++)
        {
            var rect = TabRect(i, tabFont);
            var active = Tabs[i].Key == _activeTab;
            TextRenderer.DrawText(g, Tabs[i].Label, tabFont,
                new Rectangle(rect.X + 8, 6, rect.Width - 16, 22),
                active ? Color.White : FrostyTheme.TextMuted,
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            if (active)
            {
                using var brush = new SolidBrush(FrostyTheme.NavUnderline);
                g.FillRectangle(brush, rect.X + 8, TabsH - 1, rect.Width - 16, 2);
            }
        }

        var rows = CurrentRows;
        var list = ListRect();
        var rowsH = RowsHeight(Math.Max(1, rows.Count));

        if (rows.Count == 0)
        {
            TextRenderer.DrawText(g, "Chưa có game trong mục này.", subFont,
                new Rectangle(list.X + 8, BodyTop + 10, list.Width - 16, 20),
                FrostyTheme.TextMuted, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        }

        for (var i = 0; i < rows.Count; i++)
        {
            var game = rows[i];
            var rect = RowRect(i);
            var bg = i == _hoverRow ? Color.FromArgb(32, 45, 57) : Color.FromArgb(22, 32, 45);
            using (var brush = new SolidBrush(bg))
                g.FillRectangle(brush, rect);

            var thumb = new Rectangle(rect.X + 6, rect.Y + 7, 138, 58);
            if (_rowImages.TryGetValue(game.Id, out var img) && img is not null)
                DrawCropped(g, img, thumb);
            else
                GeneratedCover.Draw(g, thumb, game.Title);

            var textX = thumb.Right + 10;
            var textW = rect.Right - 118 - textX;
            TextRenderer.DrawText(g, game.Title, titleFont,
                new Rectangle(textX, rect.Y + 6, Math.Max(10, textW), 20),
                Color.White, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);

            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(game.Platform)) parts.Add(game.Platform.Trim());
            if (!string.IsNullOrWhiteSpace(game.ReleaseDate)) parts.Add($"Ngày phát hành: {game.ReleaseDate.Trim()}");
            if (parts.Count > 0)
            {
                TextRenderer.DrawText(g, string.Join(" · ", parts), subFont,
                    new Rectangle(textX, rect.Y + 28, Math.Max(10, textW), 16),
                    FrostyTheme.TextMuted, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            }

            var pillX = textX;
            var pillY = rect.Y + 48;
            foreach (var genre in game.GenreNames.Take(3))
            {
                var tw = TextRenderer.MeasureText(genre, pillFont, new Size(int.MaxValue, 0), TextFormatFlags.NoPadding).Width;
                var pillW = tw + 12;
                if (pillX + pillW > rect.Right - 118) break;
                using (var brush = new SolidBrush(FrostyTheme.PanelSoft))
                    g.FillRectangle(brush, pillX, pillY, pillW, 17);
                TextRenderer.DrawText(g, genre, pillFont,
                    new Rectangle(pillX + 6, pillY + 1, tw, 15), FrostyTheme.Text,
                    TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                pillX += pillW + 4;
            }

            // Khối giá bên phải: chip % / giá gốc gạch / giá cuối.
            var pct = DiscountPercent(game);
            var effective = pct > 0 ? game.SalePrice!.Value : game.Price;
            var priceX = rect.Right - 112;
            if (pct > 0)
            {
                var chipText = $"-{pct}%";
                var chipW = TextRenderer.MeasureText(chipText, chipFont, new Size(int.MaxValue, 0), TextFormatFlags.NoPadding).Width + 10;
                using (var brush = new SolidBrush(FrostyTheme.DiscountBg))
                    g.FillRectangle(brush, rect.Right - 6 - chipW, rect.Y + 8, chipW, 18);
                TextRenderer.DrawText(g, chipText, chipFont,
                    new Rectangle(rect.Right - 6 - chipW + 5, rect.Y + 9, chipW - 10, 16),
                    FrostyTheme.Lime, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                TextRenderer.DrawText(g, FrostyTheme.FormatPrice(game.Price), oldFont,
                    new Rectangle(priceX, rect.Y + 28, 106, 15), FrostyTheme.TextMuted,
                    TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.Right);
            }
            TextRenderer.DrawText(g, effective <= 0 ? "Miễn phí" : FrostyTheme.FormatPrice(effective), finalFont,
                new Rectangle(priceX, rect.Y + (pct > 0 ? 44 : 22), 106, 18),
                effective <= 0 ? Color.White : FrostyTheme.Lime,
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.Right);
        }

        // Dòng Xem thêm dưới danh sách (cả hai đoạn đều mở trang Khám phá thật).
        var seeY = BodyTop + rowsH + 6;
        var activeLabel = Tabs.First(t => t.Key == _activeTab).Label;
        var seeX = list.X + 8;
        var prefix = "Xem thêm  ";
        TextRenderer.DrawText(g, prefix, subFont,
            new Rectangle(seeX, seeY, 70, 16), FrostyTheme.TextMuted, TextFormatFlags.NoPadding);
        seeX += 70;
        var tabLinkW = TextRenderer.MeasureText(activeLabel, linkFont, new Size(int.MaxValue, 0), TextFormatFlags.NoPadding).Width;
        _seeMoreTabRect = new Rectangle(seeX, seeY, tabLinkW, 16);
        TextRenderer.DrawText(g, activeLabel, linkFont, _seeMoreTabRect, FrostyTheme.Text, TextFormatFlags.NoPadding);
        seeX += tabLinkW + 8;
        TextRenderer.DrawText(g, "hoặc", subFont, new Rectangle(seeX, seeY, 30, 16), FrostyTheme.TextMuted, TextFormatFlags.NoPadding);
        seeX += 38;
        var allText = "Tất cả game";
        var allW = TextRenderer.MeasureText(allText, linkFont, new Size(int.MaxValue, 0), TextFormatFlags.NoPadding).Width;
        _seeMoreAllRect = new Rectangle(seeX, seeY, allW, 16);
        TextRenderer.DrawText(g, allText, linkFont, _seeMoreAllRect, FrostyTheme.Text, TextFormatFlags.NoPadding);

        // Ô xem trước 35%.
        var preview = PreviewRect();
        preview.Height = rowsH;
        using (var brush = new SolidBrush(FrostyTheme.Panel))
            g.FillRectangle(brush, preview);

        if (_previewGame is not null)
        {
            var game = _previewGame;
            var px = preview.X + 12;
            var pw = preview.Width - 24;
            var y = preview.Y + 10;

            TextRenderer.DrawText(g, game.Title, titleFont,
                new Rectangle(px, y, pw, 22), Color.White,
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            y += 26;

            var desc = StripHtml(game.Description);
            if (desc.Length > 0)
            {
                var descRect = new Rectangle(px, y, pw, 42);
                TextRenderer.DrawText(g, desc, subFont, descRect, FrostyTheme.Text,
                    TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
                y += 46;
            }

            var review = ReviewLine(game);
            if (review.Length > 0)
            {
                TextRenderer.DrawText(g, review, subFont,
                    new Rectangle(px, y, pw, 16), FrostyTheme.Lime,
                    TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                y += 20;
            }

            var pillX = px;
            var pillY = y;
            foreach (var genre in game.GenreNames.Take(6))
            {
                var tw = TextRenderer.MeasureText(genre, pillFont, new Size(int.MaxValue, 0), TextFormatFlags.NoPadding).Width;
                var pillW = tw + 12;
                if (pillX + pillW > preview.Right - 12)
                {
                    pillX = px;
                    pillY += 22;
                }
                if (pillY > preview.Bottom - 30) break;
                using (var brush = new SolidBrush(FrostyTheme.PanelSoft))
                    g.FillRectangle(brush, pillX, pillY, pillW, 17);
                TextRenderer.DrawText(g, genre, pillFont,
                    new Rectangle(pillX + 6, pillY + 1, tw, 15), FrostyTheme.Text,
                    TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                pillX += pillW + 4;
            }
            y = pillY + 26;

            var thumbsTop = Math.Max(y, preview.Y + 120);
            var thumbAreaH = preview.Bottom - 10 - thumbsTop;
            if (thumbAreaH > 40 && _previewImages.Count > 0)
            {
                var count = Math.Min(4, _previewImages.Count);
                var thumbH = Math.Min((thumbAreaH - (count - 1) * 6) / count, pw * 9 / 16);
                if (thumbH > 24)
                {
                    for (var i = 0; i < count; i++)
                    {
                        var thumbRect = new Rectangle(px, thumbsTop + i * (thumbH + 6), pw, thumbH);
                        DrawCropped(g, _previewImages[i], thumbRect);
                    }
                }
            }
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            foreach (var img in _rowImages.Values) img?.Dispose();
            _rowImages.Clear();
            foreach (var img in _previewImages) img.Dispose();
            _previewImages.Clear();
        }
        base.Dispose(disposing);
    }
}
