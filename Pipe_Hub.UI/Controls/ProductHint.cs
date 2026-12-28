using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Controls;

// Nằm trong vùng hiển thị của trang, không tạo cửa sổ nổi trên ứng dụng khác.
internal sealed class ProductHint : Control
{
    private readonly System.Windows.Forms.Timer _delay = new() { Interval = 350 };
    private Control? _target, _anchor;
    private Func<string>? _message;
    private const TextFormatFlags Flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPadding |
        TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl | TextFormatFlags.EndEllipsis;
    private int Px(int value) => FrostyTheme.StorePixels(value, DeviceDpi);

    internal ProductHint()
    {
        Visible = TabStop = false;
        Tag = FrostyTheme.StoreStyled;
        AccessibleRole = AccessibleRole.ToolTip;
        BackColor = FrostyTheme.DetailHint;
        ForeColor = FrostyTheme.DetailHintText;
        DoubleBuffered = true;
        _delay.Tick += (_, _) => ShowPending();
    }

    internal void Bind(Control target, Func<string> message, Control? anchor = null)
    {
        target.MouseEnter += (_, _) =>
        {
            Dismiss();
            _target = target;
            _anchor = anchor;
            _message = message;
            _delay.Start();
        };
        void Cancel(object? sender, EventArgs e)
        {
            if (target == _target) Dismiss();
        }
        target.MouseDown += Cancel;
        target.MouseLeave += Cancel;
        target.VisibleChanged += Cancel;
        target.Disposed += Cancel;
    }

    internal void Dismiss()
    {
        if (IsDisposed) return;
        _delay.Stop();
        if (_host != null) _host.Deactivate -= HostDeactivated;
        _host = null;
        _target = _anchor = null;
        _message = null;
        Visible = false;
    }

    private Form? _host;
    private void HostDeactivated(object? sender, EventArgs e) => Dismiss();

    private void ShowPending()
    {
        _delay.Stop();
        if (Parent == null || _target is not { Visible: true, IsDisposed: false } target ||
            !target.ClientRectangle.Contains(target.PointToClient(MousePosition))) { Dismiss(); return; }
        if (TopLevelControl is not Form host || host != Form.ActiveForm) { Dismiss(); return; }
        _host = host;
        _host.Deactivate += HostDeactivated;
        Present(_anchor ?? target, _message?.Invoke() ?? "", Parent.PointToClient(MousePosition));
    }

    private void Present(Control target, string message, Point point)
    {
        if (Parent == null) return;
        Text = message;
        if (string.IsNullOrWhiteSpace(Text)) { Dismiss(); return; }
        Font = FrostyTheme.StoreText(DeviceDpi).Caption;
        int pad = Px(7);
        var view = Rectangle.Inflate(Parent.ClientRectangle, -pad, -pad);
        if (view.Width < Px(100) || view.Height < Px(60)) { Dismiss(); return; }
        var textSize = TextRenderer.MeasureText(Text, Font, new Size(Math.Min(view.Width - 2 * pad, Px(340)), int.MaxValue), Flags);
        var size = new Size(Math.Min(view.Width, textSize.Width + 2 * pad + 2),
            Math.Min(textSize.Height, Font.Height * 8) + 2 * pad);
        var anchor = Parent.RectangleToClient(target.RectangleToScreen(target.ClientRectangle));
        if (!view.Contains(point)) { Dismiss(); return; }
        int x = Math.Clamp(anchor.Left, view.Left, view.Right - size.Width);
        int y = anchor.Top - size.Height - pad;
        if (y < view.Top) y = anchor.Bottom + pad;
        if (y + size.Height > view.Bottom || y < view.Top) { Dismiss(); return; }
        Bounds = new Rectangle(new Point(x, y), size);
        BringToFront();
        Visible = true;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        int pad = Px(7);
        TextRenderer.DrawText(e.Graphics, Text, Font, Rectangle.Inflate(ClientRectangle, -pad, -pad), ForeColor, Flags);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (_host != null) _host.Deactivate -= HostDeactivated;
            _delay.Dispose();
        }
        base.Dispose(disposing);
    }
}
