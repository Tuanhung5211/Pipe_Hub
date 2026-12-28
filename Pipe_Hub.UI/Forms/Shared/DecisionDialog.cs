using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Shared;

internal static class DecisionDialog
{
    internal static string? Rejection(Form owner, string title, string subject, string recipient)
    {
        using var input = new TextBox { Multiline = true, MaxLength = 300, AccessibleName = "Lý do từ chối",
            ScrollBars = ScrollBars.Vertical };
        return Show(owner, title, subject, $"Lý do gửi cho {recipient} (tối đa 300 ký tự)", input, "Từ chối")
            ? input.Text.Trim() : null;
    }

    internal static int KeyCount(Form owner, string game)
    {
        using var count = new NumericUpDown { Minimum = 1, Maximum = 1000, Value = 10, AccessibleName = "Số mã" };
        return Show(owner, "Tạo mã kích hoạt", game, "Số mã cần tạo (1 – 1.000)", count, "Tạo mã")
            ? (int)count.Value : 0;
    }

    internal static bool Show(Form owner, string title, string subject, string prompt, Control input, string action)
    {
        int Px(int n) => FrostyTheme.StorePixels(n, owner.DeviceDpi);
        using var dialog = new Form
        {
            Text = title, StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false,
            ClientSize = new Size(Px(500), Px(input is TextBox ? 270 : 192)), Padding = new Padding(Px(16)),
            MinimizeBox = false, MaximizeBox = false, FormBorderStyle = FormBorderStyle.FixedDialog
        };
        var heading = new Label { Text = subject, Dock = DockStyle.Top, Height = Px(42), UseMnemonic = false, AutoEllipsis = true };
        var label = new Label { Text = prompt, Height = Px(30), Dock = DockStyle.Top };
        var submit = new FrostyButton { Text = action, Dock = DockStyle.Right, Width = Px(142), DialogResult = DialogResult.OK };
        var cancel = new FrostyButton { Text = "Quay lại", Dock = DockStyle.Left, Width = Px(116), DialogResult = DialogResult.Cancel };
        var actions = new Panel { Height = Px(52), Dock = DockStyle.Bottom, Padding = new Padding(0, Px(10), 0, 0) };
        actions.Controls.AddRange([submit, cancel]);
        input.Dock = DockStyle.Fill;
        dialog.Controls.AddRange([input, label, heading, actions]);
        dialog.CancelButton = cancel;
        if (input is TextBox)
        {
            submit.Enabled = false;
            input.TextChanged += (_, _) => submit.Enabled = !string.IsNullOrWhiteSpace(input.Text);
        }
        else dialog.AcceptButton = submit;
        FrostyTheme.ApplyAll(dialog);
        DarkScrollPanel.ApplyDarkScrollTheme(input);
        bool accepted = dialog.ShowDialog(owner) == DialogResult.OK;
        dialog.Controls.Remove(input);
        return accepted;
    }
}
