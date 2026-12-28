namespace Pipe_Hub.UI.Controls;

/// <summary>
/// Nhãn tên game ở hero tự vẽ trên một dòng, tên dài dùng cỡ nhỏ hơn,
/// vẫn tràn bề rộng thì cắt bằng dấu … theo phép đo TextRenderer — không phụ thuộc cơ chế
/// vẽ cắt dòng của Label thường. (Phương án 2 dòng WordBreak|EndEllipsis đã thử ở vòng 1:
/// EndEllipsis không hiện dấu … khi tên chỉ cần đúng 2 dòng trong khổ 80px.)
/// </summary>
public sealed class HeroTitleLabel : Control
{
    public HeroTitleLabel()
    {
        Font = Helpers.FrostyTheme.StoreText(DeviceDpi).Title;
        ForeColor = Helpers.FrostyTheme.StoreWhite;
        BackColor = Helpers.FrostyTheme.Panel;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
        if (string.IsNullOrEmpty(Text) || ClientSize.Width <= 0 || ClientSize.Height <= 0) return;
        var fonts = Helpers.FrostyTheme.StoreText(DeviceDpi);
        var font = TextRenderer.MeasureText(e.Graphics, Text, fonts.Title, Size.Empty,
            TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding).Width > Width ? fonts.LongTitle : fonts.Title;
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
        TextRenderer.DrawText(e.Graphics, FitSingleLine(Text, font), font,
            ClientRectangle, ForeColor, flags | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }

    private string FitSingleLine(string text, Font font)
    {
        var width = Math.Max(40, ClientSize.Width);
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        var measured = TextRenderer.MeasureText(text, font, new Size(int.MaxValue, 0), flags);
        if (measured.Width <= width) return text;

        var lo = 0;
        var hi = text.Length;
        var best = "…";
        while (lo <= hi)
        {
            var mid = (lo + hi) / 2;
            var candidate = text[..mid].TrimEnd() + "…";
            var w = TextRenderer.MeasureText(candidate, font, new Size(int.MaxValue, 0), flags).Width;
            if (w <= width)
            {
                best = candidate;
                lo = mid + 1;
            }
            else
            {
                hi = mid - 1;
            }
        }
        return best;
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // OnPaint tự Clear(BackColor) — tránh nền mặc định vẽ đè.
    }
}
