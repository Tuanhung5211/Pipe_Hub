namespace Pipe_Hub.UI.Controls;

/// <summary>
/// Nhãn tên game ở hero tự vẽ (T8f): một dòng, tên dài hơn 24 ký tự dùng 16pt (ngắn hơn 20pt),
/// vẫn tràn bề rộng thì cắt bằng dấu … theo phép đo TextRenderer — không phụ thuộc cơ chế
/// vẽ cắt dòng của Label thường. (Phương án 2 dòng WordBreak|EndEllipsis đã thử ở vòng 1:
/// EndEllipsis không hiện dấu … khi tên chỉ cần đúng 2 dòng trong khổ 80px.)
/// </summary>
public sealed class HeroTitleLabel : Control
{
    private readonly Font _fontLarge = new("Segoe UI", 20F, FontStyle.Bold);
    private readonly Font _fontSmall = new("Segoe UI", 16F, FontStyle.Bold);

    public HeroTitleLabel()
    {
        Dock = DockStyle.Top;
        // FINAL: 48px (trước đây 80px) — chữ một dòng chỉ cao ~32px, phần thừa nhường cho lưới thumbnail khỏi bị dẹt.
        Height = 48;
        Font = _fontLarge;
        ForeColor = Color.White;
        BackColor = Helpers.FrostyTheme.PanelSoft;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
        if (string.IsNullOrEmpty(Text) || ClientSize.Width <= 0 || ClientSize.Height <= 0) return;
        var font = Text.Length > 24 ? _fontSmall : _fontLarge;
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
        TextRenderer.DrawText(e.Graphics, FitSingleLine(Text, font), font,
            new Rectangle(0, 2, ClientSize.Width, font.Height + 4), ForeColor, flags);
    }

    private string FitSingleLine(string text, Font font)
    {
        var width = Math.Max(40, ClientSize.Width);
        var flags = TextFormatFlags.NoPadding;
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

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _fontLarge?.Dispose();
            _fontSmall?.Dispose();
        }
        base.Dispose(disposing);
    }
}
