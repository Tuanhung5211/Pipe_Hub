using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Controls;

/// <summary>
/// Nhãn mức đánh giá kiểu Steam (T3c/T8): tính tỉ lệ đề xuất từ mẫu review trong DB,
/// hiển thị dạng "Rất tích cực (N)" với màu chữ theo mức. Số đếm hiển thị mặc định là
/// tổng mẫu; truyền displayTotal để hiện tổng Steam (SteamReviewCount) như STEAM_REF mô tả.
/// Đo và vẽ chữ bằng cùng TextRenderer/NoPadding (T4b-1) để bề rộng đo được khớp bề rộng vẽ thật.
/// </summary>
public sealed class ReviewBadge : Label
{
    public ReviewBadge()
    {
        AutoSize = true;
        Font = FrostyTheme.HeaderFont;
        Text = "Chưa đủ đánh giá";
        // T9 Bước 6: chưa có số liệu thì ẩn hẳn badge — tránh hình chữ nhật nền tối
        // thừa ở cuối dòng đánh giá của thẻ (Gợi ý không truyền service, Ưu đãi đang tải).
        Visible = false;
    }

    /// <summary>Mức đánh giá theo tỉ lệ đề xuất (ngưỡng theo STEAM_REF/T8).</summary>
    public static string GetLevelLabel(int recommended, int total)
    {
        if (total < 10) return "Chưa đủ đánh giá";
        var pct = total == 0 ? 0 : 100.0 * recommended / total;
        return GetLevelLabelFromPct(pct);
    }

    public static string GetLevelLabelFromPct(double pct) => pct switch
    {
        >= 95 => "Cực kỳ tích cực",
        >= 80 => "Rất tích cực",
        >= 70 => "Phần lớn tích cực",
        >= 40 => "Hỗn hợp",
        >= 20 => "Phần lớn tiêu cực",
        _ => "Cực kỳ tiêu cực",
    };

    public static Color GetLevelColor(int recommended, int total)
    {
        if (total < 10) return FrostyTheme.ReviewMuted;
        var pct = total == 0 ? 0 : 100.0 * recommended / total;
        return GetLevelColorFromPct(pct);
    }

    public static Color GetLevelColorFromPct(double pct) => pct switch
    {
        >= 70 => FrostyTheme.Accent,          // #66c0f4 — khớp màu link đánh giá Steam (đo DOM)
        >= 40 => FrostyTheme.ReviewMuted,     // Hỗn hợp: giữ màu xám xanh đo được
        _ => FrostyTheme.ReviewNegative,      // Tiêu cực: ước lượng từ ảnh mẫu
    };

    /// <summary>
    /// Đặt mức đánh giá từ mẫu review; displayTotal (nếu có) là tổng SteamReviewCount để hiển thị số đếm.
    /// ratioOverride (tỉ lệ tích cực toàn thời gian từ steam-meta.json) khi có sẽ quyết định mức,
    /// tránh lệch nhãn do mẫu tối đa 20 review/game (T8b).
    /// </summary>
    public void SetReviews(int recommended, int total, int? displayTotal = null, double? ratioOverride = null)
    {
        Visible = true;
        var shown = displayTotal ?? total;
        if (ratioOverride is { } ratio)
        {
            var label = GetLevelLabelFromPct(ratio * 100);
            Text = $"{label} ({shown:N0})";
            ForeColor = GetLevelColorFromPct(ratio * 100);
            return;
        }
        var sampleLabel = GetLevelLabel(recommended, total);
        Text = total < 10 ? sampleLabel : $"{sampleLabel} ({shown:N0})";
        ForeColor = GetLevelColor(recommended, total);
    }

    /// <summary>Bề rộng chữ đúng bằng bề rộng sẽ vẽ (cùng API + flags với OnPaint bên dưới).</summary>
    public int MeasureWidth() =>
        TextRenderer.MeasureText(Text, Font, new Size(int.MaxValue, 0), TextFormatFlags.NoPadding).Width;

    protected override void OnPaint(PaintEventArgs e)
    {
        if (BackColor != Color.Transparent)
            e.Graphics.Clear(BackColor);
        // Tôn trọng Padding của Label để chữ thụt đúng như các label thường (vd thẻ game thụt 8px).
        var rect = new Rectangle(
            ClientRectangle.X + Padding.Left,
            ClientRectangle.Y + Padding.Top,
            Math.Max(0, ClientRectangle.Width - Padding.Horizontal),
            Math.Max(0, ClientRectangle.Height - Padding.Vertical));
        TextRenderer.DrawText(e.Graphics, Text, Font, rect, ForeColor,
            TextFormatFlags.NoPadding | TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }
}
