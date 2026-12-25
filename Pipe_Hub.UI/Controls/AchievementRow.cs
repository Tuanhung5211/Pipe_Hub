using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Controls;

/// <summary>
/// Hàng thành tựu ở Thư viện tự vẽ (T8f): tên + mô tả ở trái, thanh tiến độ cố định
/// rộng 160px ở phải, nhãn % bên phải thanh. Mọi chữ/thanh vẽ bằng TextRenderer/Graphics
/// trong OnPaint của chính hàng — không bị thanh nào đè lên chữ.
/// </summary>
public sealed class AchievementRow : Control
{
    private string _name = string.Empty;
    private string _subText = string.Empty;
    private int _percent;
    private bool _unlocked;

    public AchievementRow(string name, string? subText, bool unlocked)
    {
        _name = name;
        _subText = subText ?? string.Empty;
        _unlocked = unlocked;
        _percent = unlocked ? 100 : 0;

        Dock = DockStyle.Top;
        Height = 52;
        Margin = new Padding(0, 0, 0, 4);
        BackColor = FrostyTheme.Panel;
        Font = FrostyTheme.UiFont;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
        var nameColor = _unlocked ? FrostyTheme.Text : FrostyTheme.TextMuted;
        var subColor = FrostyTheme.TextMuted;

        // T9 Bước 7: thanh tiến độ đặt sát chữ (bắt đầu ngay sau vùng chữ 360px), không dạt tận mép phải.
        var pctText = $"{_percent}%";
        var pctFont = FrostyTheme.HeaderFont;
        var pctW = TextRenderer.MeasureText(pctText, pctFont, new Size(int.MaxValue, 0), TextFormatFlags.NoPadding).Width;
        var barW = 160;
        var barX = Math.Min(360, Math.Max(8, ClientSize.Width - 10 - pctW - 8 - barW));
        var barY = (ClientSize.Height - 8) / 2;
        var textW = Math.Max(40, barX - 12 - 10);

        using var nameFont = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        using var subFont = new Font("Segoe UI", 8.5F);

        var nameRect = new Rectangle(10, 6, textW, 18);
        TextRenderer.DrawText(e.Graphics, _name, nameFont, nameRect, nameColor, flags);
        var subRect = new Rectangle(10, 26, textW, 16);
        TextRenderer.DrawText(e.Graphics, _subText, subFont, subRect, subColor, flags);

        // Thanh tiến độ: nền xám, phần đạt màu lime (100%) / accent (0% thì trống).
        e.Graphics.FillRectangle(new SolidBrush(FrostyTheme.PanelSoft), barX, barY, barW, 8);
        if (_percent > 0)
        {
            using var fill = new SolidBrush(_percent >= 100 ? FrostyTheme.Lime : FrostyTheme.Accent);
            e.Graphics.FillRectangle(fill, barX, barY, (int)(barW * _percent / 100.0), 8);
        }

        var pctRect = new Rectangle(barX + barW + 8, (ClientSize.Height - 18) / 2, pctW, 18);
        TextRenderer.DrawText(e.Graphics, pctText, pctFont, pctRect, _unlocked ? FrostyTheme.Lime : FrostyTheme.TextMuted,
            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // OnPaint tự Clear(BackColor) — tránh nền mặc định vẽ đè.
    }
}
