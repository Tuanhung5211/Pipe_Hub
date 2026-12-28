using System.Text.Json;
using System.Text.RegularExpressions;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Controls;

/// <summary>Đo và vẽ bằng cùng phông, cùng DPI và cùng hình chữ nhật.</summary>
public sealed class GameHoverInfo : Control
{
    private const TextFormatFlags TextFlags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix |
        TextFormatFlags.PreserveGraphicsClipping | TextFormatFlags.EndEllipsis;
    private const TextFormatFlags Paragraph = TextFlags | TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl;
    private const TextFormatFlags Single = TextFlags | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
    // VerticalCenter chỉ dùng để vẽ. Nếu đo trên Size.Empty, GDI trả về nửa chiều cao.
    private const TextFormatFlags MeasureSingle = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
    private int Px(int value) => FrostyTheme.StorePixels(value, DeviceDpi);
    private FrostyTheme.StoreFonts Fonts => FrostyTheme.StoreText(DeviceDpi);
    private string _title = "", _description = "", _review = "";
    private Color _reviewColor;
    private string _details = "";
    private Rectangle _detailsRect;
    private PictureBox? _picture;
    private Rectangle _titleRect, _descriptionRect, _reviewRect;
    private readonly List<(string Text, Rectangle Bounds)> _chips = [];

    public GameHoverInfo()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        TabStop = false;
        Tag = FrostyTheme.StoreStyled;
        BackColor = FrostyTheme.HoverPanel;
    }

    internal void ShowBeside(GameDto game, Rectangle screenRect, Rectangle? visibleArea = null, bool hasPicture = false)
    {
        if (Parent is null || Parent.IsDisposed) return;
        var card = Parent.RectangleToClient(screenRect);
        var viewport = visibleArea is { } area
            ? Rectangle.Intersect(Parent.ClientRectangle, Parent.RectangleToClient(area))
            : Parent.ClientRectangle;
        int margin = Px(8), arrow = Px(10), pad = Px(14);
        viewport.Inflate(-margin, -margin);
        bool onLeft = viewport.Right - card.Right < Px(350) && card.Left > viewport.Width / 2;
        int available = onLeft ? card.Left - viewport.Left : viewport.Right - card.Right;
        int width = Math.Min(Px(350), available);
        if (width < Px(192) || viewport.Height < Px(120)) { Visible = false; return; }

        int bodyX = onLeft ? 0 : arrow;
        int x = bodyX + pad, inner = width - arrow - 2 * pad;
        _title = game.Title;
        _description = StripHtml(game.Description);
        _details = "";
        _detailsRect = Rectangle.Empty;
        if (_picture != null) _picture.Visible = false;
        if (visibleArea != null)
        {
            var now = DateTime.UtcNow;
            decimal price = StorePromotion.IsSaleActive(game, now) ? game.SalePrice!.Value : game.Price;
            string? date = StoreCharts.ReleaseDate(game)?.ToString("dd/MM/yyyy") ?? game.ReleaseDate;
            string cost = price == 0 ? "Miễn phí" : FrostyTheme.FormatPrice(price);
            _details = string.IsNullOrWhiteSpace(date) ? cost : $"{cost}   ·   Phát hành {date}";
        }
        _review = game.SteamReviewCount > 0 ? $"{game.SteamReviewCount:N0} đánh giá" : "Chưa có đánh giá";
        _reviewColor = game.SteamReviewCount > 0 ? FrostyTheme.Text : FrostyTheme.TextMuted;
        if (game.SteamReviewCount > 0 && SteamMeta.TryGetPositiveRatio(game.FrostyKey, out double ratio))
        {
            _review = $"{ReviewBadge.GetLevelLabelFromPct(ratio * 100)} ({game.SteamReviewCount:N0})";
            _reviewColor = ReviewBadge.GetLevelColorFromPct(ratio * 100);
        }

        using var g = CreateGraphics();
        var fonts = Fonts;
        int LineHeight(Font font) => TextRenderer.MeasureText(g, "Ấỵ", font, Size.Empty, MeasureSingle).Height;
        int TextHeight(string text, Font font, int lines)
        {
            int line = LineHeight(font);
            var size = TextRenderer.MeasureText(g, text, font, new Size(inner, int.MaxValue), Paragraph);
            return Math.Min(size.Height, lines * line) + Px(2);
        }

        int titleH = TextHeight(_title, fonts.LongTitle, 2);
        int reviewH = LineHeight(fonts.Nav) + Px(12);
        int chipH = LineHeight(fonts.SmallBold) + Px(6), gap = Px(6);
        int cx = 0, cy = 0;
        _chips.Clear();
        foreach (var tag in GetTags(game).Select(StoreCharts.DisplayTag).Distinct(StringComparer.OrdinalIgnoreCase).Take(4))
        {
            int w = Math.Min(inner, TextRenderer.MeasureText(g, tag, fonts.SmallBold, Size.Empty, MeasureSingle).Width + Px(16));
            if (cx > 0 && cx + w > inner) { cx = 0; cy += chipH + gap; }
            if (cy + chipH + 2 * pad + titleH + reviewH + 2 * Px(10) > viewport.Height) break;
            _chips.Add((tag, new Rectangle(x + cx, cy, w, chipH)));
            cx += w + gap;
        }

        int chipsH = _chips.Count == 0 ? 0 : _chips[^1].Bounds.Bottom + Px(10);
        int spare = viewport.Height - 2 * pad - titleH - reviewH - chipsH - Px(20);
        _titleRect = new Rectangle(x, pad, inner, titleH);
        _descriptionRect = Rectangle.Empty;
        int y = _titleRect.Bottom + Px(8);
        int detailH = LineHeight(fonts.Caption) + Px(6);
        if (_details.Length > 0 && spare >= detailH)
        {
            _detailsRect = new Rectangle(x, y, inner, detailH);
            y += detailH;
            spare -= detailH;
        }
        int imageH = inner * 9 / 16;
        if (hasPicture && spare >= imageH + Px(10))
        {
            if (_picture == null)
            {
                _picture = new PictureBox { BackColor = FrostyTheme.HoverReview };
                _picture.Paint += (_, e) =>
                {
                    e.Graphics.Clear(_picture.BackColor);
                    if (_picture.Image is { } image)
                        FrostyTheme.DrawStoreImage(e.Graphics, image, _picture.ClientRectangle);
                };
                Controls.Add(_picture);
            }
            _picture.SetBounds(x, y, inner, imageH);
            _picture.Visible = true;
            y += imageH + Px(10);
            spare -= imageH + Px(10);
        }
        int lines = Math.Min(hasPicture ? 3 : 6, Math.Max(0, spare - 2) / Math.Max(1, LineHeight(fonts.Body)));
        if (lines > 0 && _description.Length > 0)
        {
            _descriptionRect = new Rectangle(x, y, inner, TextHeight(_description, fonts.Body, lines));
            y = _descriptionRect.Bottom + Px(10);
        }
        _reviewRect = new Rectangle(x, y, inner, reviewH);
        int height = _reviewRect.Bottom + chipsH + pad;
        if (height > viewport.Height) { Visible = false; return; }
        int top = Math.Clamp(card.Top, viewport.Top, viewport.Bottom - height);
        int tip = Math.Clamp(card.Top + card.Height / 2 - top, Px(16), height - Px(16));
        var body = new Rectangle(bodyX, 0, width - arrow, height);
        using var outline = FrostyTheme.RoundedRect(body, Px(7));
        int edge = onLeft ? body.Right : body.Left;
        outline.AddPolygon(new Point[] { new(edge, tip - Px(8)), new(onLeft ? width : 0, tip), new(edge, tip + Px(8)) });
        Bounds = new Rectangle(onLeft ? card.Left - width : card.Right, top, width, height);
        Region = new Region(outline);
        BringToFront();
        Visible = true;
        Invalidate();
    }

    private int _pictureVersion;
    internal async Task ShowPictureAsync(ImageCache cache, string path)
    {
        if (_picture is not { Visible: true } pic) return;
        int version = ++_pictureVersion;
        var image = await cache.GetCopyAsync(path);
        if (image == null) return;
        if (version != _pictureVersion || pic.IsDisposed || !pic.Visible)
        {
            image.Dispose();
            return;
        }
        var old = pic.Image;
        pic.Image = image;
        old?.Dispose();
    }

    internal void ClearPicture()
    {
        ++_pictureVersion;
        if (_picture is not { IsDisposed: false } pic) return;
        var image = pic.Image;
        pic.Image = null;
        image?.Dispose();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) ClearPicture();
        base.Dispose(disposing);
    }

    internal static IEnumerable<string> GetTags(GameDto game)
    {
        string[]? tags = null;
        if (!string.IsNullOrWhiteSpace(game.CapsuleTagsJson))
        {
            try { tags = JsonSerializer.Deserialize<string[]>(game.CapsuleTagsJson); }
            catch (JsonException) { }
        }
        return (tags ?? []).Concat(game.TagNames).Concat(game.GenreNames)
            .Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim().TrimStart('#')).Where(t => t.Length > 0);
    }

    private static string StripHtml(string? html)
    {
        if (string.IsNullOrWhiteSpace(html)) return "";
        var decoded = System.Net.WebUtility.HtmlDecode(Regex.Replace(html, "<[^>]*>", " "));
        return Regex.Replace(decoded, @"\s+", " ").Trim();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var fonts = Fonts;
        g.Clear(BackColor);
        TextRenderer.DrawText(g, _title, fonts.LongTitle, _titleRect, FrostyTheme.StoreWhite, Paragraph);
        if (!_detailsRect.IsEmpty)
            TextRenderer.DrawText(g, _details, fonts.Caption, _detailsRect, FrostyTheme.Text, Single);
        if (!_descriptionRect.IsEmpty)
            TextRenderer.DrawText(g, _description, fonts.Body, _descriptionRect, FrostyTheme.Text, Paragraph);

        using var reviewBg = new SolidBrush(FrostyTheme.HoverReview);
        using var reviewPath = FrostyTheme.RoundedRect(_reviewRect, Px(5));
        g.FillPath(reviewBg, reviewPath);
        var reviewText = Rectangle.Inflate(_reviewRect, -Px(10), 0);
        TextRenderer.DrawText(g, _review, fonts.Nav, reviewText, _reviewColor, Single);
        using var chipBg = new SolidBrush(FrostyTheme.HoverChip);
        foreach (var (text, bounds) in _chips)
        {
            var rect = bounds;
            rect.Offset(0, _reviewRect.Bottom + Px(10));
            using var path = FrostyTheme.RoundedRect(rect, Px(4));
            g.FillPath(chipBg, path);
            TextRenderer.DrawText(g, text, fonts.SmallBold, Rectangle.Inflate(rect, -Px(5), 0),
                FrostyTheme.Text, Single | TextFormatFlags.HorizontalCenter);
        }
    }
}
