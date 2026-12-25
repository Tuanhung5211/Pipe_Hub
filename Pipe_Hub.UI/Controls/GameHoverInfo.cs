using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Controls;

/// <summary>
/// Hộp thông tin game khi rê chuột lên thẻ ở Trang chủ (kiểu popup Steam) — tự vẽ hoàn toàn
/// trong OnPaint (không dùng control con). Dữ liệu lấy từ GameDto đã tải sẵn cho thẻ,
/// không truy vấn DB khi rê chuột. Không hiện ngày phát hành/bạn bè (không có dữ liệu thật).
/// </summary>
public sealed class GameHoverInfo : Control
{
    private const int ContentWidth = 320;
    private const int ArrowWidth = 10;
    private const int Pad = 12;
    private const int MaxDescLines = 6;
    private static readonly Color Bg = Color.FromArgb(52, 70, 84);        // #344654
    private static readonly Color ReviewBg = Color.FromArgb(31, 43, 54);  // tối hơn nền hộp
    private static readonly Color ChipBg = Color.FromArgb(70, 88, 106);

    private readonly Font _nameFont = new("Segoe UI", 14F, FontStyle.Bold);
    private readonly Font _descFont = new("Segoe UI", 9.5F);
    private readonly Font _reviewFont = new("Segoe UI", 9F, FontStyle.Bold);
    private readonly Font _chipFont = new("Segoe UI", 8.5F, FontStyle.Bold);

    private string _title = string.Empty;
    private List<string> _descLines = new();
    private string _reviewText = "Chưa có đánh giá";
    private Color _reviewColor = FrostyTheme.TextMuted;
    private List<string> _tags = new();

    /// <summary>True khi hộp nằm bên trái thẻ (mũi tên ở mép phải chỉ về thẻ).</summary>
    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool ArrowOnRight { get; set; }

    /// <summary>Độ lệch dọc (từ mép trên hộp) của điểm giữa mũi tên — form cha căn theo tâm thẻ.</summary>
    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int ArrowOffsetY { get; set; } = 40;

    public GameHoverInfo()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        TabStop = false;
        Size = new Size(ContentWidth + ArrowWidth, 160);
    }

    /// <summary>Gán dữ liệu game và tự đo chiều cao theo nội dung.</summary>
    public void Bind(GameDto game)
    {
        _title = game.Title ?? string.Empty;
        _descLines = WrapLines(StripHtml(game.Description), _descFont, ContentWidth - Pad * 2, MaxDescLines, ellipsis: true);

        // Ô đánh giá: dùng cùng cách tính mức với ReviewBadge trên thẻ (SteamMeta ratio + số lượng Steam).
        if (game.SteamReviewCount > 0 && SteamMeta.TryGetPositiveRatio(game.FrostyKey, out var ratio))
        {
            var pct = ratio * 100;
            _reviewText = $"{ReviewBadge.GetLevelLabelFromPct(pct)} ({game.SteamReviewCount:N0})";
            _reviewColor = ReviewBadge.GetLevelColorFromPct(pct);
        }
        else if (game.SteamReviewCount > 0)
        {
            _reviewText = $"{game.SteamReviewCount:N0} đánh giá";
            _reviewColor = FrostyTheme.Text;
        }
        else
        {
            _reviewText = "Chưa có đánh giá";
            _reviewColor = FrostyTheme.TextMuted;
        }

        _tags = GetTags(game).Take(4).ToList();
        Size = new Size(ContentWidth + ArrowWidth, MeasureHeight());
        Invalidate();
    }

    private int MeasureHeight()
    {
        var innerW = ContentWidth - Pad * 2;
        var nameH = WrapLines(_title, _nameFont, innerW, int.MaxValue).Count * 20;
        var descH = _descLines.Count * 16;
        var tagsH = _tags.Count == 0 ? 0 : MeasureChipRowsHeight(innerW);
        var h = Pad + nameH + 8;
        if (descH > 0) h += descH + 10;
        h += 30; // ô đánh giá
        if (tagsH > 0) h += 10 + tagsH;
        return h + Pad;
    }

    private int MeasureChipRowsHeight(int innerW)
    {
        var rows = 1;
        var x = 0;
        foreach (var tag in _tags)
        {
            var w = ChipWidth(tag);
            if (x > 0 && x + w > innerW) { rows++; x = 0; }
            x += w + 6;
        }
        return rows * 22 + (rows - 1) * 6;
    }

    private int ChipWidth(string tag) =>
        TextRenderer.MeasureText(tag, _chipFont, new Size(int.MaxValue, 0), TextFormatFlags.NoPadding).Width + 16;

    private static List<string> GetTags(GameDto game)
    {
        var fromJson = ParseStringArray(game.CapsuleTagsJson);
        if (fromJson.Count > 0) return fromJson;
        if (game.TagNames is { Count: > 0 }) return game.TagNames.Where(t => !string.IsNullOrWhiteSpace(t)).ToList();
        return game.GenreNames?.Where(t => !string.IsNullOrWhiteSpace(t)).ToList() ?? new List<string>();
    }

    private static List<string> ParseStringArray(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new List<string>();
        try
        {
            var parsed = JsonSerializer.Deserialize<List<string>>(json);
            return parsed?.Where(t => !string.IsNullOrWhiteSpace(t) && !t.Trim().StartsWith("#"))
                          .Select(t => t.Trim()).ToList() ?? new List<string>();
        }
        catch
        {
            return new List<string>();
        }
    }

    private static string StripHtml(string? html)
    {
        if (string.IsNullOrWhiteSpace(html)) return string.Empty;
        var noTags = Regex.Replace(html, "<[^>]*>", " ");
        var decoded = System.Net.WebUtility.HtmlDecode(noTags);
        return Regex.Replace(decoded, @"\s+", " ").Trim();
    }

    /// <summary>Chia văn bản thành các dòng vừa bề rộng; quá maxLines thì cắt và thêm … ở dòng cuối.</summary>
    private static List<string> WrapLines(string text, Font font, int maxWidth, int maxLines, bool ellipsis = false)
    {
        var lines = new List<string>();
        if (string.IsNullOrWhiteSpace(text)) return lines;

        var current = new StringBuilder();
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = current.Length == 0 ? word : current + " " + word;
            if (TextRenderer.MeasureText(candidate, font, new Size(int.MaxValue, 0), TextFormatFlags.NoPadding).Width <= maxWidth)
            {
                current.Append(current.Length == 0 ? word : " " + word);
                continue;
            }

            if (current.Length > 0)
            {
                lines.Add(current.ToString());
                current.Clear();
                if (lines.Count >= maxLines) break;
            }

            // Từ đơn dài hơn bề rộng: cắt theo ký tự vừa chỗ.
            var w = word;
            while (w.Length > 0 && TextRenderer.MeasureText(w, font, new Size(int.MaxValue, 0), TextFormatFlags.NoPadding).Width > maxWidth)
            {
                var cut = w.Length - 1;
                while (cut > 1 && TextRenderer.MeasureText(w[..cut], font, new Size(int.MaxValue, 0), TextFormatFlags.NoPadding).Width > maxWidth) cut--;
                lines.Add(w[..cut]);
                if (lines.Count >= maxLines) { w = string.Empty; break; }
                w = w[cut..];
            }
            current.Append(w);
        }
        if (current.Length > 0 && lines.Count < maxLines) lines.Add(current.ToString());

        if (ellipsis && lines.Count >= maxLines && maxLines > 0)
        {
            // Còn chữ chưa hiện (vòng lặp đã dừng giữa chừng) → dòng cuối thêm … và cắt vừa bề rộng.
            var last = lines[^1];
            while (last.Length > 1 && TextRenderer.MeasureText(last + "…", font, new Size(int.MaxValue, 0), TextFormatFlags.NoPadding).Width > maxWidth)
                last = last[..^1].TrimEnd();
            lines[^1] = last + "…";
        }
        return lines;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(FrostyTheme.Page);

        var contentX = ArrowOnRight ? 0 : ArrowWidth;
        var contentRect = new Rectangle(contentX, 0, ContentWidth, Height);
        using (var path = FrostyTheme.RoundedRect(contentRect, 8))
        using (var brush = new SolidBrush(Bg))
        {
            g.FillPath(brush, path);
        }

        // Mũi tên chỉ về phía thẻ.
        var arrowY = Math.Clamp(ArrowOffsetY, 16, Math.Max(16, Height - 16));
        using (var brush = new SolidBrush(Bg))
        {
            if (ArrowOnRight)
            {
                g.FillPolygon(brush, new[]
                {
                    new Point(ContentWidth, arrowY - 7), new Point(ContentWidth, arrowY + 7), new Point(ContentWidth + ArrowWidth, arrowY)
                });
            }
            else
            {
                g.FillPolygon(brush, new[]
                {
                    new Point(contentX + ArrowWidth, arrowY - 7), new Point(contentX + ArrowWidth, arrowY + 7), new Point(contentX, arrowY)
                });
            }
        }

        var innerW = ContentWidth - Pad * 2;
        var y = Pad;

        // Tên game (đậm, trắng, xuống dòng).
        foreach (var line in WrapLines(_title, _nameFont, innerW, int.MaxValue))
        {
            TextRenderer.DrawText(g, line, _nameFont, new Rectangle(contentX + Pad, y, innerW, 20),
                Color.White, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            y += 20;
        }
        y += 8;

        // Mô tả tối đa 6 dòng.
        if (_descLines.Count > 0)
        {
            foreach (var line in _descLines)
            {
                TextRenderer.DrawText(g, line, _descFont, new Rectangle(contentX + Pad, y, innerW, 16),
                    FrostyTheme.Text, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                y += 16;
            }
            y += 10;
        }

        // Ô đánh giá nền tối hơn.
        var reviewRect = new Rectangle(contentX + Pad, y, innerW, 30);
        using (var path = FrostyTheme.RoundedRect(reviewRect, 6))
        using (var brush = new SolidBrush(ReviewBg))
        {
            g.FillPath(brush, path);
        }
        TextRenderer.DrawText(g, _reviewText, _reviewFont,
            new Rectangle(reviewRect.X + 10, reviewRect.Y, reviewRect.Width - 20, reviewRect.Height),
            _reviewColor, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        y += 30;

        // Tag chip (tối đa 4).
        if (_tags.Count > 0)
        {
            y += 10;
            var x = contentX + Pad;
            var rowRight = contentX + Pad + innerW;
            foreach (var tag in _tags)
            {
                var w = ChipWidth(tag);
                if (x > contentX + Pad && x + w > rowRight) { x = contentX + Pad; y += 28; }
                var chipRect = new Rectangle(x, y, w, 22);
                using (var path = FrostyTheme.RoundedRect(chipRect, 6))
                using (var brush = new SolidBrush(ChipBg))
                {
                    g.FillPath(brush, path);
                }
                TextRenderer.DrawText(g, tag, _chipFont, chipRect, FrostyTheme.Text,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                x += w + 6;
            }
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _nameFont.Dispose();
            _descFont.Dispose();
            _reviewFont.Dispose();
            _chipFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
