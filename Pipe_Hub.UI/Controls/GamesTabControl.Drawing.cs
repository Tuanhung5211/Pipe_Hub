using System.Net;
using System.Text.RegularExpressions;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.UI.Helpers;
using static Pipe_Hub.UI.Helpers.StoreCharts;

namespace Pipe_Hub.UI.Controls;

public sealed partial class GamesTabControl
{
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
}
