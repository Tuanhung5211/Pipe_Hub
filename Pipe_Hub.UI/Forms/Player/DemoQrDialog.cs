using System.Drawing.Drawing2D;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

internal sealed class DemoQrDialog : Form
{
    private readonly Bitmap _code;

    internal DemoQrDialog(int dpi)
    {
        int Px(int n) => FrostyTheme.StorePixels(n, dpi);
        Text = "VietQR · Demo – Không chuyển tiền thật";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = ShowInTaskbar = false;
        BackColor = FrostyTheme.Page;
        AutoScaleMode = AutoScaleMode.None;
        Padding = new Padding(Px(16));
        using var input = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "Demo", "qr.png"));
        using var original = new Bitmap(input);
        _code = new Bitmap(original);
        int scale = Math.Max(1, Px(360) / _code.Width);
        int side = scale * _code.Width;
        int gap = Px(12), height = Px(44);
        ClientSize = new Size(side + Padding.Horizontal, side + height + gap + Padding.Vertical);
        var codePanel = new BufferedPanel { Dock = DockStyle.Fill, BackColor = FrostyTheme.StoreWhite, AccessibleName = "Mã VietQR" };
        codePanel.Paint += (_, e) =>
        {
            e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
            int unit = Math.Max(1, Math.Min(codePanel.Width, codePanel.Height) / _code.Width);
            int edge = unit * _code.Width;
            e.Graphics.DrawImage(_code, new Rectangle((codePanel.Width - edge) / 2,
                (codePanel.Height - edge) / 2, edge, edge), 0, 0, _code.Width, _code.Height, GraphicsUnit.Pixel);
        };
        var pay = new FrostyButton(primary: true, buy: true)
        {
            Text = "Giả lập thanh toán", Dock = DockStyle.Bottom, Height = height,
            Font = FrostyTheme.StoreText(dpi).Section, DialogResult = DialogResult.OK
        };
        Controls.Add(codePanel);
        Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = gap });
        Controls.Add(pay);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData != Keys.Escape) return base.ProcessCmdKey(ref msg, keyData);
        DialogResult = DialogResult.Cancel;
        Close();
        return true;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _code?.Dispose();
        base.Dispose(disposing);
    }
}
