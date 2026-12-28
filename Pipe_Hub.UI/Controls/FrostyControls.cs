using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Controls;

/// <summary>
/// Nút dùng chung tự vẽ bằng GDI+: gradient dọc + bo góc + viền accent khi hover/di chuột.
/// Hành vi Click giữ nguyên như Button thường.
/// </summary>
public class FrostyButton : Button
{
    public bool Primary { get; }

    /// <summary>True với nút Mua/Chơi: dùng gradient xanh lá của Steam thay cho xanh dương.</summary>
    public bool Buy { get; }

    /// <summary>True với nút phụ (Xem chi tiết/Wishlist/AI Check/Trailer): gradient #417a9b → #2a475e (T13).</summary>
    public bool Secondary { get; }

    private bool _hovered;
    private bool _pressed;

    public FrostyButton(bool primary = false, bool buy = false, bool secondary = false)
    {
        Primary = primary;
        Buy = buy;
        Secondary = secondary;
        FrostyTheme.ApplyButton(this, primary);
        Padding = new Padding(8, 4, 8, 4);
        Cursor = Cursors.Hand;
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _hovered = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hovered = false;
        _pressed = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs mevent)
    {
        _pressed = true;
        Invalidate();
        base.OnMouseDown(mevent);
    }

    protected override void OnMouseUp(MouseEventArgs mevent)
    {
        _pressed = false;
        Invalidate();
        base.OnMouseUp(mevent);
    }

    protected override void OnPaint(PaintEventArgs pevent)
    {
        var graphics = pevent.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        if (rect.Width <= 0 || rect.Height <= 0) return;

        Color top;
        Color bottom;
        Color border;

        if (!Enabled)
        {
            top = FrostyTheme.PanelSoft;
            bottom = FrostyTheme.Panel;
            border = FrostyTheme.Border;
        }
        else if (_pressed)
        {
            top = FrostyTheme.Panel;
            bottom = FrostyTheme.AccentDark;
            border = FrostyTheme.Accent;
        }
        else if (Primary && Buy)
        {
            // Gradient xanh lá của Steam cho nút Mua/Chơi (#75b022 → #588a1b).
            top = _hovered ? Color.FromArgb(139, 195, 74) : FrostyTheme.GradientBuyTop;
            bottom = _hovered ? FrostyTheme.GradientBuyTop : FrostyTheme.GradientBuyBottom;
            border = _hovered ? FrostyTheme.Lime : FrostyTheme.DiscountBg;
        }
        else if (Secondary)
        {
            // Nút phụ Steam #417a9b → #2a475e (T13 mục 2/3) — hover sáng hơn một nhịp.
            top = _hovered ? Color.FromArgb(85, 150, 190) : FrostyTheme.GradientSecondaryTop;
            bottom = _hovered ? FrostyTheme.GradientSecondaryTop : FrostyTheme.Border;
            border = _hovered ? FrostyTheme.Accent : FrostyTheme.Border;
        }
        else if (Primary)
        {
            top = _hovered ? Color.FromArgb(94, 143, 201) : FrostyTheme.AccentDark;
            bottom = _hovered ? FrostyTheme.AccentDark : Color.FromArgb(28, 58, 86);
            border = _hovered ? FrostyTheme.Accent : FrostyTheme.Border;
        }
        else
        {
            top = _hovered ? FrostyTheme.AccentDark : FrostyTheme.Panel;
            bottom = FrostyTheme.PanelSoft;
            border = _hovered ? FrostyTheme.Accent : FrostyTheme.Border;
        }

        using var path = FrostyTheme.RoundedRect(rect, 6);
        using (var brush = new LinearGradientBrush(rect, top, bottom, LinearGradientMode.Vertical))
        {
            graphics.FillPath(brush, path);
        }
        using (var pen = new Pen(border))
        {
            graphics.DrawPath(pen, path);
        }

        TextRenderer.DrawText(
            graphics,
            Text,
            Font,
            rect,
            Enabled ? ForeColor : FrostyTheme.TextMuted,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
                | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
    }
}

/// <summary>Panel nền dùng chung: gradient dọc tạo chiều sâu kiểu Steam store.</summary>
public class FrostyPanel : Panel
{
    public FrostyPanel()
    {
        BackColor = FrostyTheme.Panel;
        ForeColor = FrostyTheme.Text;
        Font = FrostyTheme.UiFont;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        FrostyTheme.DrawVerticalGradient(e.Graphics, ClientRectangle, FrostyTheme.PanelSoft, FrostyTheme.Panel);
        base.OnPaint(e);
    }
}

/// <summary>
/// Panel gradient dọc vẽ trong OnPaintBackground (T13 mục 3) để control con trong suốt
/// (BackColor Transparent) vẫn lấy đúng nền gradient khi erase — dùng cho khung mua chi tiết.
/// CornerRadius &gt; 0 thì cắt bo góc bằng Region.
/// </summary>
public class GradientPanel : Panel
{
    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color TopColor { get; set; } = FrostyTheme.Panel;

    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color BottomColor { get; set; } = FrostyTheme.Page;

    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int CornerRadius { get; set; }

    public GradientPanel()
    {
        BackColor = FrostyTheme.Page;
        ForeColor = FrostyTheme.Text;
        Font = FrostyTheme.UiFont;
        // PERF: double-buffer để cuộn vùng gradient không bị vệt lặp (xem BufferedPanel).
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        Resize += (_, _) => ApplyCornerRegion();
    }

    private void ApplyCornerRegion()
    {
        if (CornerRadius <= 0 || Width <= 0 || Height <= 0) return;
        Region?.Dispose();
        Region = new Region(FrostyTheme.RoundedRect(ClientRectangle, CornerRadius));
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        FrostyTheme.DrawVerticalGradient(e.Graphics, ClientRectangle, TopColor, BottomColor);
    }
}

/// <summary>
/// Nút tab điều hướng kiểu PipeWeb (Đợt A): chỉ vẽ chữ + gạch chân khi đang chọn,
/// nền trong suốt theo thanh nav cha — không vẽ focus rectangle và không tự fill nền.
/// Bắt buộc đặt Width tường minh + AutoSize=false (UserPaint làm hỏng phép đo AutoSize của Button).
/// </summary>
public sealed class NavButton : Button
{
    private bool _isActiveNav;
    private bool _hovered;

    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool IsActiveNav
    {
        get => _isActiveNav;
        set
        {
            if (_isActiveNav == value) return;
            _isActiveNav = value;
            Invalidate();
        }
    }

    public NavButton()
    {
        // Không dùng AllPaintingInWmPaint: giữ erase nền cha (gradient navBar) như Button trong suốt.
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        TabStop = false;
        Cursor = Cursors.Hand;
    }

    protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        // Tô kín nền của từng tab. Nút trong suốt có thể giữ lại hình tab trước khi WinForms vẽ lại.
        if (BackColor == FrostyTheme.StoreNav) e.Graphics.Clear(BackColor);
        var fg = _hovered && !_isActiveNav ? Color.White : ForeColor;
        var textRect = new Rectangle(Padding.Left, 0, Math.Max(0, Width - Padding.Horizontal), Height);
        TextRenderer.DrawText(e.Graphics, Text, Font, textRect, fg,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        if (_isActiveNav)
        {
            using var brush = new SolidBrush(FrostyTheme.NavUnderline);
            int line = ForeColor == FrostyTheme.NavUnderline ? LogicalToDeviceUnits(2) : 2;
            int y = ForeColor == FrostyTheme.NavUnderline ? (Height + Font.Height) / 2 + line : Height - 3;
            e.Graphics.FillRectangle(brush, Padding.Left, Math.Min(y, Height - line), Math.Max(0, Width - Padding.Horizontal), line);
        }
    }
}

/// <summary>
/// Panel double-buffer (PERF): các vùng cuộn dài (trang chủ) vẽ hai lớp ổn định,
/// tránh hiện tượng ghosting/vệt lặp khi cuộn do control trong suốt không xóa nền đúng.
/// </summary>
public class BufferedPanel : Panel
{
    public BufferedPanel()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
    }
}

/// <summary>FlowLayoutPanel double-buffer dùng cho lưới thẻ/cột lọc (PERF, xem BufferedPanel).</summary>
public class BufferedFlowLayoutPanel : FlowLayoutPanel
{
    public BufferedFlowLayoutPanel()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
    }
}

/// <summary>Nhãn tiêu đề dạng card (dùng cho tên game, tên section).</summary>
public class FrostyTitleLabel : Label
{
    public FrostyTitleLabel()
    {
        Font = new Font("Segoe UI", 16F, FontStyle.Bold);
        ForeColor = FrostyTheme.Accent;
        AutoSize = true;
    }
}

/// <summary>Nút phẳng có biểu tượng và số đếm tách riêng cho thanh phụ.</summary>
internal sealed class StoreCountButton : Button
{
    private readonly string _glyph;
    private int _count;

    public StoreCountButton(string label, string glyph, Color color)
    {
        Text = label;
        _glyph = glyph;
        BackColor = color;
        ForeColor = FrostyTheme.StoreWhite;
        Font = FrostyTheme.StoreText(DeviceDpi).SmallBold;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        SetCount(0);
    }

    public void SetCount(int value)
    {
        _count = value;
        AccessibleName = $"{Text} ({value})";
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(ClientRectangle.Contains(PointToClient(MousePosition)) ? ControlPaint.Light(BackColor, .12f) : BackColor);
        int pad = FrostyTheme.StorePixels(5, DeviceDpi);
        int icon = FrostyTheme.StorePixels(18, DeviceDpi);
        var count = _count.ToString();
        const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter |
            TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine;
        var badgeWidth = Math.Max(icon, TextRenderer.MeasureText(g, count, Font, Size.Empty, flags).Width + pad);
        var badge = new Rectangle(Width - pad - badgeWidth, (Height - icon) / 2, badgeWidth, icon);
        using var bg = new SolidBrush(FrostyTheme.StoreShadow);
        g.FillRectangle(bg, badge);
        TextRenderer.DrawText(g, count, Font, badge, ForeColor, flags);
        TextRenderer.DrawText(g, _glyph, FrostyTheme.StoreText(DeviceDpi).Glyph, new Rectangle(pad, 0, icon, Height),
            BackColor == FrostyTheme.StoreCart || BackColor == FrostyTheme.DetailAction ? FrostyTheme.StoreWhite : FrostyTheme.StoreAction, flags);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(pad + icon, 0, badge.X - pad - icon, Height),
            ForeColor, flags | TextFormatFlags.EndEllipsis);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, ClientRectangle);
    }
}

/// <summary>Mũi tên vẽ trên ảnh và panel thông tin, vẫn là Button để hỗ trợ bàn phím.</summary>
internal sealed class StoreArrowButton : Button
{
    private readonly bool _next;

    private readonly bool _large;
    public StoreArrowButton(bool next, bool large = false)
    {
        _next = next;
        _large = large;
        AccessibleName = next ? "Trò chơi tiếp theo" : "Trò chơi trước";
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        BackColor = FrostyTheme.StorePanelEnd;
        Cursor = Cursors.Hand;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        // Vẽ đúng phần nền bên dưới chevron thay vì sao chép buffer của nút trước.
        g.Clear(FrostyTheme.StorePanelEnd);
        if (Parent is PictureBox { Image: { } image } art)
            FrostyTheme.DrawStoreImage(g, image, new Rectangle(-Left, -Top, art.Width, art.Height));
        else if (Parent is Panel info)
            FrostyTheme.DrawVerticalGradient(g, new Rectangle(-Left, -Top, info.Width, info.Height),
                FrostyTheme.Panel, FrostyTheme.StorePanelEnd);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        bool detail = _large;
        int x = Width / 2, y = Height / 2, d = FrostyTheme.StorePixels(detail ? 10 : 5, DeviceDpi) * (_next ? 1 : -1);
        using var pen = new Pen(FrostyTheme.StoreNavText, FrostyTheme.StorePixels(detail ? 6 : 2, DeviceDpi));
        using var shadow = new Pen(FrostyTheme.StoreShadow, FrostyTheme.StorePixels(detail ? 9 : 5, DeviceDpi));
        Point[] points = [new(x - d, y - 2 * d), new(x + d, y), new(x - d, y + 2 * d)];
        g.DrawLines(shadow, points);
        g.DrawLines(pen, points);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, ClientRectangle);
    }
}
