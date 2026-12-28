using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.UI.Helpers;
using static Pipe_Hub.UI.Helpers.StoreCharts;

namespace Pipe_Hub.UI.Controls;

/// <summary>
/// Bảng game trang chủ. Hàng sáng và khung bên phải luôn cùng trỏ đến một game.
/// </summary>
public sealed class GamesTabControl : Control
{
    private int Px(int value) => FrostyTheme.StorePixels(value, DeviceDpi);
    private FrostyTheme.StoreFonts Fonts => FrostyTheme.StoreText(DeviceDpi);
    private int TabsH => Px(42);
    private int BodyTop => TabsH + Px(36);
    private int RowH => Math.Max(Px(87), Fonts.Section.Height + 2 * Fonts.Caption.Height + Px(18));
    private int RowGap => Px(10);
    public event Action? GroupChanged;
    internal event Action<GameDto?, Rectangle>? RowHovered;
    private Rectangle _firstPreviewImage;

    private const int MaxRows = 10;
    private const string DefaultTab = "hot";

    private readonly CheckBox _includeFree = new()
    {
        Text = "Gồm sản phẩm chơi miễn phí", Checked = true, AutoSize = true,
        FlatStyle = FlatStyle.Flat, ForeColor = FrostyTheme.Text, BackColor = FrostyTheme.ChartBackdrop,
        Cursor = Cursors.Hand
    };
    internal bool IncludeFree => _includeFree.Checked;
    internal string ActiveGroup => _activeTab;
    internal void RestoreGroup(string key, bool includeFree)
    {
        _activeTab = key;
        _includeFree.Checked = includeFree;
    }
    private IReadOnlyDictionary<string, IReadOnlyList<GameDto>> _groups = new Dictionary<string, IReadOnlyList<GameDto>>();
    private List<GameDto> CurrentRows = [];
    private readonly Dictionary<int, string[]> _tags = new();
    private int _bindVersion;
    private readonly Dictionary<int, Image?> _rowImages = new();
    private ImageCache? _cache;
    private string _activeTab = DefaultTab;
    private int _hoverRow = -1;
    private GameDto? _previewGame;
    private string _previewSummary = "";
    private string _previewReviews = "";
    private readonly List<Image> _previewImages = new();
    private int _previewVersion;
    private Rectangle _seeMoreTabRect = Rectangle.Empty;
    private Rectangle _seeMoreAllRect = Rectangle.Empty;

    /// <summary>Người dùng bấm vào một hàng game.</summary>
    public event Action<GameDto>? GameClicked;

    /// <summary>Mở trang Khám phá đúng nhóm đang chọn hoặc tất cả game.</summary>
    public event Action<string>? SeeMoreClicked;

    public GamesTabControl()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        TabStop = false;
        BackColor = FrostyTheme.ChartBackdrop;
        Tag = FrostyTheme.StoreStyled;
        _includeFree.CheckedChanged += (_, _) => SelectTab(_activeTab);
        Controls.Add(_includeFree);
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        if (_includeFree is null) return;
        _includeFree.Font = Fonts.Caption;
        _includeFree.Location = new Point(InnerRect().Right - _includeFree.PreferredSize.Width, TabsH + Px(4));
    }

    public void Bind(IReadOnlyDictionary<string, IReadOnlyList<GameDto>> groups, ImageCache cache)
    {
        _cache = cache;
        _groups = groups;
        ++_bindVersion;
        _tags.Clear();
        foreach (var img in _rowImages.Values) img?.Dispose();
        _rowImages.Clear();
        SelectTab(_activeTab);
    }

    private void SelectTab(string key)
    {
        _activeTab = key;
        bool filterable = key is "hot" or "new";
        _includeFree.Visible = filterable;
        var now = DateTime.UtcNow;
        // Lọc trước khi lấy 10 hàng, để game trả phí phía dưới có thể lấp chỗ trống.
        CurrentRows = _groups.TryGetValue(key, out var group)
            ? group.Where(g => !filterable || IncludeFree || !IsFree(g, now)).Take(MaxRows).ToList()
            : [];
        foreach (var game in CurrentRows)
        {
            if (!_tags.ContainsKey(game.Id))
                _tags[game.Id] = ParseStringArray(game.CapsuleTagsJson).Concat(game.TagNames).Concat(game.GenreNames)
                    .Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => DisplayTag(t.Trim().TrimStart('#')))
                    .Distinct(StringComparer.OrdinalIgnoreCase).Take(8).ToArray();
            if (_rowImages.TryAdd(game.Id, null)) LoadRowImage(game);
        }
        _hoverRow = -1;
        _seeMoreTabRect = _seeMoreAllRect = Rectangle.Empty;
        SetPreview(CurrentRows.FirstOrDefault());
        GroupChanged?.Invoke();
        Invalidate();
    }

    private async void LoadRowImage(GameDto game)
    {
        if (_cache is null) return;
        var version = _bindVersion;
        var img = await _cache.GetCopyAsync(SteamGameCard.ResolveImagePath(game.CoverImagePath));
        if (img is null) return;
        if (IsDisposed || version != _bindVersion || !_rowImages.ContainsKey(game.Id))
        {
            img.Dispose();
            return;
        }
        _rowImages[game.Id]?.Dispose();
        _rowImages[game.Id] = img;
        var idx = CurrentRows.FindIndex(g => g.Id == game.Id);
        if (idx >= 0) Invalidate(RowRect(idx));
    }

    private Rectangle InnerRect() => FrostyTheme.StoreSectionBounds(this, ClientSize.Width);

    private Rectangle ListRect()
    {
        var inner = InnerRect();
        var listW = Math.Max(200, inner.Width * 830 / 1200);
        return new Rectangle(inner.X, BodyTop, listW, ClientSize.Height - BodyTop);
    }

    private Rectangle PreviewRect()
    {
        var inner = InnerRect();
        var list = ListRect();
        return new Rectangle(list.Right + Px(10), BodyTop, Math.Max(120, inner.Right - list.Right - Px(10)), list.Height);
    }

    private int RowsHeight(int count) =>
        count <= 0 ? RowH : count * RowH + (count - 1) * RowGap;

    /// <summary>Chiều cao cần thiết: hàng tab + danh sách (tối đa 10 hàng của tab đang chọn) + dòng Xem thêm.</summary>
    public int ContentHeight => BodyTop + RowsHeight(CurrentRows.Count) + Px(40);

    private Rectangle RowRect(int index)
    {
        var list = ListRect();
        return new Rectangle(list.X, BodyTop + index * (RowH + RowGap), list.Width, RowH);
    }

    private Font TabFont => InnerRect().Width >= Px(890) ? Fonts.Price : Fonts.Nav;

    private readonly Rectangle[] _tabBounds = new Rectangle[Tabs.Length];
    private Rectangle _tabColumn;
    private int _tabDpi;

    private Rectangle TabRect(int index)
    {
        var inner = InnerRect();
        if (_tabColumn == inner && _tabDpi == DeviceDpi) return _tabBounds[index];
        _tabColumn = inner;
        _tabDpi = DeviceDpi;
        var font = TabFont;
        int gap = Px(24);
        var widths = Tabs.Select(t => Measure(t.Label, font)).ToArray();
        bool compact = widths.Sum() + gap * (Tabs.Length - 1) > inner.Width;
        if (compact) gap = Px(5);
        int x = inner.X;
        for (int i = 0; i < widths.Length; ++i)
        {
            int width = compact ? Math.Max(1, inner.Width / Tabs.Length - gap) : widths[i];
            _tabBounds[i] = new Rectangle(x, Px(4), width, TabsH - Px(4));
            x += width + gap;
        }
        return _tabBounds[index];
    }

    private int TabIndexAt(Point p)
    {
        for (var i = 0; i < Tabs.Length; i++)
            if (TabRect(i).Contains(p)) return i;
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
        _firstPreviewImage = Rectangle.Empty;
        _previewSummary = StripHtml(game?.Description);
        _previewReviews = game is null ? "" : ReviewLine(game);
        LoadPreviewImages(game);
    }

    private async void LoadPreviewImages(GameDto? game)
    {
        foreach (var img in _previewImages) img.Dispose();
        _previewImages.Clear();
        var version = ++_previewVersion;
        if (game is null || _cache is null) return;

        var paths = ParseStringArray(game.ScreenshotsJson);
        if (!string.IsNullOrWhiteSpace(game.CoverImagePath)) paths.Add(game.CoverImagePath);
        foreach (var path in paths.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (_previewImages.Count >= 4 || version != _previewVersion || IsDisposed) return;
            var img = await _cache.GetCopyAsync(SteamGameCard.ResolveImagePath(path));
            if (img is null) continue;
            if (IsDisposed || version != _previewVersion || !ReferenceEquals(_previewGame, game))
            {
                img.Dispose();
                return;
            }
            _previewImages.Add(img);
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

        if (rowIdx >= 0)
            RowHovered?.Invoke(CurrentRows[rowIdx], RectangleToScreen(RowRect(rowIdx)));
        else if (_hoverRow >= 0) RowHovered?.Invoke(null, Rectangle.Empty);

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
            RowHovered?.Invoke(null, Rectangle.Empty);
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
            SelectTab(Tabs[tabIdx].Key);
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
        StorePromotion.IsSaleActive(g, DateTime.UtcNow)
            ? (int)Math.Round((1 - (double)g.SalePrice!.Value / (double)g.Price) * 100)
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
        if (game.SteamReviewCount <= 0) return string.Empty;
        if (game.SteamReviewCount < 10 || !SteamMeta.TryGetPositiveRatio(game.FrostyKey, out var ratio))
            return $"{game.SteamReviewCount:N0} đánh giá";
        return $"{ReviewBadge.GetLevelLabelFromPct(ratio * 100)} ({game.SteamReviewCount:N0})";
    }

    private const TextFormatFlags Line = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix |
        TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis |
        TextFormatFlags.PreserveGraphicsClipping;

    private static int Measure(string text, Font font) =>
        TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;

    private int DrawTags(Graphics g, GameDto game, Rectangle area)
    {
        int x = area.Left, y = area.Top;
        int height = Fonts.Caption.Height + Px(6), gap = Px(5);
        using var brush = new SolidBrush(FrostyTheme.ChartTag);
        foreach (var tag in _tags[game.Id])
        {
            int width = Math.Min(area.Width, Measure(tag, Fonts.Caption) + Px(12));
            if (x + width > area.Right)
            {
                if (y != area.Top) break;
                x = area.Left;
                y += height + gap;
            }
            if (y + height > area.Bottom) return y;
            var bounds = new Rectangle(x, y, width, height);
            g.FillRectangle(brush, bounds);
            TextRenderer.DrawText(g, tag, Fonts.Caption, bounds, FrostyTheme.StoreWhite, Line | TextFormatFlags.HorizontalCenter);
            x += width + gap;
        }
        return x == area.Left ? y : y + height;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        var fonts = Fonts;
        for (var i = 0; i < Tabs.Length; i++)
        {
            var rect = TabRect(i);
            var active = Tabs[i].Key == _activeTab;
            TextRenderer.DrawText(g, Tabs[i].Label, TabFont, rect,
                active ? FrostyTheme.StoreWhite : FrostyTheme.Text, Line | TextFormatFlags.HorizontalCenter);
            if (active)
            {
                using var brush = new SolidBrush(FrostyTheme.StoreAction);
                g.FillRectangle(brush, rect.X, rect.Bottom - Px(3), rect.Width, Px(3));
            }
        }

        var rows = CurrentRows;
        var list = ListRect();
        var rowsH = RowsHeight(rows.Count);
        if (rows.Count == 0)
            TextRenderer.DrawText(g, "Chưa có game trong mục này.", fonts.Body, RowRect(0), FrostyTheme.TextMuted, Line);
        for (int i = 0; i < rows.Count; i++)
        {
            var row = RowRect(i);
            if (!e.ClipRectangle.IntersectsWith(row)) continue;
            DrawRow(g, rows[i], row, rows[i].Id == _previewGame?.Id);
        }

        int x = list.Right, y = BodyTop + rowsH + Px(6);
        Rectangle MoreButton(string text)
        {
            int width = Math.Min(list.Width * 2 / 5, Measure(text, fonts.SmallBold) + Px(24));
            var rect = new Rectangle(x - width, y, width, Px(24));
            using var fill = new SolidBrush(FrostyTheme.StoreNavText);
            g.FillRectangle(fill, rect);
            TextRenderer.DrawText(g, text, fonts.SmallBold, rect, FrostyTheme.StorePrice, Line | TextFormatFlags.HorizontalCenter);
            x = rect.Left - Px(8);
            return rect;
        }
        _seeMoreAllRect = MoreButton("Tất cả game");
        _seeMoreTabRect = MoreButton(Tabs.First(t => t.Key == _activeTab).Label);
        TextRenderer.DrawText(g, "Xem thêm", fonts.Body, new Rectangle(list.Left, y, Math.Max(1, x - list.Left), Px(24)),
            FrostyTheme.Text, Line | TextFormatFlags.Right);

        var preview = PreviewRect();
        preview.Height = rowsH;
        if (_previewGame is not null && e.ClipRectangle.IntersectsWith(preview))
            DrawPreview(g, preview, _previewGame);
    }

    private Rectangle Thumbnail(Rectangle row) =>
        new(row.X, row.Y, Math.Min(row.Height * 460 / 215, row.Width * 28 / 100), row.Height);

    internal Rectangle TrailerBounds(Rectangle row, Rectangle viewport)
    {
        // Khi ảnh đầu tiên đã cuộn khỏi màn hình, phát ngay trong ảnh nhỏ của hàng.
        if (!_firstPreviewImage.IsEmpty && viewport.Contains(RectangleToScreen(_firstPreviewImage)))
            return _firstPreviewImage;
        return Thumbnail(row);
    }

    private void DrawRow(Graphics g, GameDto game, Rectangle rect, bool active)
    {
        var fonts = Fonts;
        using var bg = new SolidBrush(active ? FrostyTheme.ChartActive : FrostyTheme.ChartRow);
        g.FillRectangle(bg, rect);
        var thumb = Thumbnail(rect);
        if (_rowImages.TryGetValue(game.Id, out var img) && img is not null)
            FrostyTheme.DrawStoreImage(g, img, thumb);
        else GeneratedCover.Draw(g, thumb, game.Title);

        int pct = DiscountPercent(game);
        int textX = thumb.Right + Px(12);
        int textW = Math.Max(1, rect.Right - textX - Px(12));
        int y = rect.Y + Px(7);
        TextRenderer.DrawText(g, game.Title, fonts.Section, new Rectangle(textX, y, textW, fonts.Section.Height),
            FrostyTheme.StoreWhite, Line);
        y += fonts.Section.Height + Px(4);
        TextRenderer.DrawText(g, string.Join(", ", _tags[game.Id].Take(5)), fonts.Body,
            new Rectangle(textX, y, textW, fonts.Body.Height), FrostyTheme.Text, Line);
        var release = ReleaseDate(game) is { } date ? date.ToString("dd/MM/yyyy") : game.ReleaseDate;
        var meta = string.Join(" · ", new[] {
            string.IsNullOrWhiteSpace(release) ? null : $"Phát hành: {release}", game.Platform}
            .Where(part => !string.IsNullOrWhiteSpace(part)));
        int priceW = Math.Min(Px(208), textW);
        int bottom = rect.Bottom - Px(7);
        TextRenderer.DrawText(g, meta, fonts.Caption, new Rectangle(textX, bottom - fonts.Caption.Height,
            Math.Max(1, textW - priceW), fonts.Caption.Height), FrostyTheme.BuyBoxText, Line);
        DealsGridControl.DrawPrice(g, new Rectangle(rect.Right - priceW - Px(7), y, priceW, bottom - y), game, pct, DeviceDpi);
    }

    private void DrawPreview(Graphics g, Rectangle area, GameDto game)
    {
        using var border = new SolidBrush(FrostyTheme.ChartActive);
        g.FillRectangle(border, area);
        area.Inflate(-Px(10), -Px(10));
        using var bg = new SolidBrush(FrostyTheme.ChartPanel);
        g.FillRectangle(bg, area);
        var media = area;
        area.Inflate(-Px(8), -Px(8));
        int y = area.Top;
        var fonts = Fonts;
        void AddLine(string text, Font font, Color color, int lines = 1)
        {
            if (text.Length == 0 || y + font.Height > area.Bottom) return;
            int h = Math.Min(lines * font.Height, area.Bottom - y);
            var flags = lines == 1 ? Line : TextFormatFlags.WordBreak | TextFormatFlags.NoPadding |
                TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.PreserveGraphicsClipping;
            TextRenderer.DrawText(g, text, font, new Rectangle(area.X, y, area.Width, h), color, flags);
            y += h + Px(6);
        }
        bool longTitle = Measure(game.Title, fonts.Price) > area.Width;
        AddLine(game.Title, fonts.Price, FrostyTheme.StoreWhite, longTitle ? 2 : 1);
        AddLine(_previewSummary, fonts.Body, FrostyTheme.Text, longTitle ? 1 : 2);
        AddLine(_previewReviews, fonts.Body, FrostyTheme.Accent);
        y = DrawTags(g, game, Rectangle.FromLTRB(area.Left, y, area.Right, area.Bottom)) + Px(10);
        _firstPreviewImage = Rectangle.Empty;
        int gap = Px(7);
        int available = media.Bottom - y;
        // Ít hàng hoặc ít ảnh thì chỉ dùng số ảnh đủ chỗ, không ép thành các dải mỏng.
        int count = Math.Min(_previewImages.Count, (available + gap) / (media.Width * 2 / 5 + gap));
        if (count <= 0) return;
        int height = Math.Min((available - (count - 1) * gap) / count, media.Width * 10 / 16);
        for (int i = 0; i < count; i++)
        {
            var bounds = new Rectangle(media.X, y, media.Width, height);
            if (i == 0) _firstPreviewImage = bounds;
            if (g.IsVisible(bounds)) FrostyTheme.DrawStoreImage(g, _previewImages[i], bounds);
            y = bounds.Bottom + gap;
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
