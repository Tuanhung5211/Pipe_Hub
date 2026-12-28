using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Admin;

internal static class AdminEditor
{
    internal static void Build(Form dialog, string title, IEnumerable<(string Caption, Control Field)> fields,
        Button save, Button cancel)
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 0, Padding = new Padding(24, 8, 28, 12),
            BackColor = FrostyTheme.PanelSoft, Tag = FrostyTheme.StoreStyled
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 144));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var heading = new Label { Dock = DockStyle.Top, Text = title, Height = 66, Padding = new Padding(22, 0, 0, 0),
            Font = FrostyTheme.PageTitleFont, ForeColor = FrostyTheme.StoreWhite, Tag = FrostyTheme.StoreStyled,
            BackColor = FrostyTheme.Panel, TextAlign = ContentAlignment.MiddleLeft };
        int height = panel.Padding.Vertical;
        foreach (var (caption, field) in fields)
        {
            int row = panel.RowCount++;
            bool longText = field is TextBox { Multiline: true };
            int rowHeight = longText ? 90 : 44;
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, rowHeight));
            height += rowHeight;
            var label = new Label { Dock = DockStyle.Fill, Text = caption, Font = FrostyTheme.BodyFont,
                ForeColor = FrostyTheme.Text, TextAlign = longText ? ContentAlignment.TopLeft : ContentAlignment.MiddleLeft,
                Padding = new Padding(0, longText ? 5 : 0, 0, 0) };
            field.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            field.Margin = new Padding(4, 6, 4, 6);
            if (longText) field.Dock = DockStyle.Fill;
            field.Font = FrostyTheme.BodyFont;
            field.BackColor = field is TextBox { ReadOnly: true } ? FrostyTheme.Panel : FrostyTheme.StoreSearch;
            field.ForeColor = FrostyTheme.StoreWhite;
            if (field is TextBox box) box.BorderStyle = BorderStyle.FixedSingle;
            if (field is ComboBox combo) combo.FlatStyle = FlatStyle.Flat;
            if (field is CheckBox) field.BackColor = panel.BackColor;
            if (longText || field is ComboBox) DarkScrollPanel.ApplyDarkScrollTheme(field);
            panel.Controls.Add(label, 0, row);
            panel.Controls.Add(field, 1, row);
        }
        var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 68, FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(0, 10, 24, 10), Tag = FrostyTheme.StoreStyled, BackColor = FrostyTheme.Panel };
        save.Text = "Lưu";
        cancel.Text = "Hủy";
        save.Size = cancel.Size = new Size(124, 38);
        cancel.CausesValidation = false;
        cancel.Click += (_, _) => dialog.Close();
        footer.Controls.AddRange([save, cancel]);
        dialog.AcceptButton = save;
        dialog.CancelButton = cancel;
        dialog.ClientSize = new Size(548, height + heading.Height + footer.Height);
        dialog.Controls.AddRange([panel, footer, heading]);
    }
}
