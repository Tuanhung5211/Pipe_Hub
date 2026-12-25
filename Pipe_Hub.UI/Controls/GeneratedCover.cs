using System.Drawing.Drawing2D;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Controls;

/// <summary>
/// Ảnh bìa/banner sinh tự động (T9 Bước 7) cho game thiếu ảnh thật: gradient theo
/// hash của tên game + ký tự đầu lớn. Tên game chỉ in trên bìa dọc/thẻ (banner giả
/// ở Thư viện không in tên — T9c Bước 3). Dùng làm nền trong OnPaint khi PictureBox
/// chưa có Image — mọi kích thước (thẻ, bìa dọc, banner, icon) đều vẽ được.
/// </summary>
public static class GeneratedCover
{
    /// <summary>Vẽ bìa sinh: gradient + chữ đầu lớn; <paramref name="showTitle"/> quyết định có in tên game hay không.</summary>
    public static void Draw(Graphics g, Rectangle bounds, string? title, bool showTitle = true)
    {
        var name = string.IsNullOrWhiteSpace(title) ? "Pipe Hub" : title.Trim();
        var hue = (Math.Abs(StringComparer.OrdinalIgnoreCase.GetHashCode(name)) % 360);
        var top = HsvToColor(hue, 0.45, 0.32);
        var bottom = HsvToColor((hue + 40) % 360, 0.55, 0.16);

        using (var brush = new LinearGradientBrush(bounds, bottom, top, LinearGradientMode.Vertical))
        {
            g.FillRectangle(brush, bounds);
        }

        var letter = name[..1].ToUpperInvariant();
        using (var letterFont = new Font("Segoe UI", Math.Max(20F, bounds.Height / 4F), FontStyle.Bold))
        using (var letterBrush = new SolidBrush(Color.FromArgb(60, 255, 255, 255)))
        {
            g.DrawString(letter, letterFont, letterBrush, new PointF(bounds.X + 10, bounds.Y + 6));
        }

        if (!showTitle) return;

        // T9c Bước 2: tên xuống dòng theo từng từ, giảm cỡ chữ khi vẫn tràn chiều cao — không cắt giữa chữ, không gạch lạ.
        var rect = new Rectangle(bounds.X + 10, bounds.Bottom - (int)(bounds.Height * 0.34), Math.Max(20, bounds.Width - 20), (int)(bounds.Height * 0.30));
        var fontSize = Math.Max(9F, bounds.Height / 10F);
        while (fontSize > 9F)
        {
            using var tryFont = new Font("Segoe UI", fontSize, FontStyle.Bold);
            var needed = TextRenderer.MeasureText(name, tryFont, new Size(rect.Width, int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            if (needed.Height <= rect.Height) break;
            fontSize -= 1F;
        }
        using var titleFont = new Font("Segoe UI", fontSize, FontStyle.Bold);
        TextRenderer.DrawText(g, name, titleFont, rect, Color.FromArgb(230, 240, 248),
            TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
    }

    private static Color HsvToColor(int hue, double saturation, double value)
    {
        var c = value * saturation;
        var x = c * (1 - Math.Abs((hue / 60.0) % 2 - 1));
        var m = value - c;
        double r, g, b;
        if (hue < 60) { r = c; g = x; b = 0; }
        else if (hue < 120) { r = x; g = c; b = 0; }
        else if (hue < 180) { r = 0; g = c; b = x; }
        else if (hue < 240) { r = 0; g = x; b = c; }
        else if (hue < 300) { r = x; g = 0; b = c; }
        else { r = c; g = 0; b = x; }
        return Color.FromArgb(
            (int)((r + m) * 255),
            (int)((g + m) * 255),
            (int)((b + m) * 255));
    }
}
