using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Controls;

// Giữ khả năng chọn bằng bàn phím của ComboBox, tô lại nút mở danh sách do Windows vẽ.
internal sealed class DarkChoiceBox : ComboBox
{
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal bool DarkFrame { get; init; }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        const int WmPaint = 0x000F, WmPrintClient = 0x0318;
        if (m.Msg is not (WmPaint or WmPrintClient) || !IsHandleCreated || Width < 30 || Height < 4) return;
        using var g = m.Msg == WmPrintClient && m.WParam != IntPtr.Zero ? Graphics.FromHdc(m.WParam) : CreateGraphics();
        int w = SystemInformation.VerticalScrollBarWidth + 2;
        var area = new Rectangle(Width - w, 0, w, Height);
        using var brush = new SolidBrush(FrostyTheme.StoreWishlist);
        g.FillRectangle(brush, area);
        if (DarkFrame)
        {
            using var frame = new Pen(Focused ? FrostyTheme.Accent : FrostyTheme.StoreDivider);
            g.DrawRectangle(frame, 0, 0, Width - 1, Height - 1);
        }
        TextRenderer.DrawText(g, "▾", Font, area, FrostyTheme.Accent,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }
}
