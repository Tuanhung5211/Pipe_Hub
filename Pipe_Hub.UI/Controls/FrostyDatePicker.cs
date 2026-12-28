using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Controls;

// Giữ lịch và khả năng nhập từng phần ngày bằng bàn phím của DateTimePicker.
internal sealed class FrostyDatePicker : DateTimePicker
{
    public FrostyDatePicker()
    {
        Format = DateTimePickerFormat.Short;
        ValueChanged += (_, _) => Invalidate();
        LostFocus += (_, _) => Invalidate();
        GotFocus += (_, _) => Invalidate();
    }

    protected override void WndProc(ref Message message)
    {
        base.WndProc(ref message);
        const int PaintWindow = 0x000F, PrintClient = 0x0318;
        if (message.Msg is not (PaintWindow or PrintClient) || !IsHandleCreated || Focused || Width < 30) return;
        using var graphics = message.Msg == PrintClient && message.WParam != IntPtr.Zero
            ? Graphics.FromHdc(message.WParam) : CreateGraphics();
        using var background = new SolidBrush(FrostyTheme.StoreSearch);
        graphics.FillRectangle(background, ClientRectangle);
        ControlPaint.DrawBorder(graphics, ClientRectangle, FrostyTheme.Border, ButtonBorderStyle.Solid);
        int arrow = SystemInformation.VerticalScrollBarWidth + 4;
        const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
        TextRenderer.DrawText(graphics, Text, FrostyTheme.StoreText(DeviceDpi).Body,
            new Rectangle(5, 0, Width - arrow - 5, Height), Enabled ? FrostyTheme.StoreWhite : FrostyTheme.TextMuted, flags);
        if (!Enabled) return;
        TextRenderer.DrawText(graphics, "▾", Font, new Rectangle(Width - arrow, 0, arrow, Height),
            FrostyTheme.Accent, flags | TextFormatFlags.HorizontalCenter);
    }
}
