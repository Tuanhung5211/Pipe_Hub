namespace Pipe_Hub.UI.Controls;

/// <summary>
/// TextBox vẽ chữ gợi ý bằng OnPaint khi Text rỗng và chưa focus (T9c Bước 5):
/// PlaceholderText của TextBox không tự hiện trên mọi phiên bản Windows nên vẽ tay
/// bằng TextRenderer cùng Font/ForeColor của control.
/// </summary>
public sealed class PlaceholderTextBox : TextBox
{
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string Placeholder { get; set; } = string.Empty;

    public PlaceholderTextBox()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint, true);
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        Invalidate();
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (!string.IsNullOrEmpty(Text) || string.IsNullOrEmpty(Placeholder) || ReadOnly) return;
        // T13 mục 1: hiện placeholder cả khi đang focus (ô tìm Trang chủ tự focus khi mở trang);
        // đang focus thì thụt thêm để không đè lên dấu nháy caret ở đầu ô.
        var rect = new Rectangle(Focused ? 12 : 6, 2, Math.Max(10, ClientSize.Width - 18), ClientSize.Height - 4);
        // T13 mục 1: placeholder dùng màu chữ phụ của theme thay vì GrayText mặc định của hệ thống.
        TextRenderer.DrawText(e.Graphics, Placeholder, Font, rect, Helpers.FrostyTheme.TextMuted,
            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
    }
}
