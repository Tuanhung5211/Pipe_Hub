using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Admin;

public partial class CategoryForm
{
    private static DataGridView CreateGrid()
    {
        return new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            RowHeadersVisible = false,
            BackgroundColor = FrostyTheme.PanelSoft,
            BorderStyle = BorderStyle.None
        };
    }

    private sealed class CategoryTabs : TabControl
    {
        internal CategoryTabs()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SizeMode = TabSizeMode.Fixed;
            ItemSize = new Size(148, 40);
            SelectedIndexChanged += (_, _) => Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(FrostyTheme.Panel);
            using var active = new SolidBrush(FrostyTheme.StoreTab);
            using var line = new SolidBrush(FrostyTheme.Accent);
            for (int i = 0; i < TabCount; i++)
            {
                var rect = GetTabRect(i);
                if (SelectedIndex == i)
                {
                    e.Graphics.FillRectangle(active, rect);
                    e.Graphics.FillRectangle(line, rect.Left, rect.Bottom - 2, rect.Width, 2);
                }
                TextRenderer.DrawText(e.Graphics, TabPages[i].Text, FrostyTheme.StoreText(DeviceDpi).Nav, rect,
                    SelectedIndex == i ? FrostyTheme.StoreWhite : FrostyTheme.Text,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            }
        }
    }

    private static Control BuildEditor((string Label, TextBox Field)[] fields,
        EventHandler add, EventHandler edit, EventHandler remove)
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Bottom, ColumnCount = fields.Length + 3, RowCount = 2,
            Height = 94, BackColor = FrostyTheme.PanelSoft, Padding = new Padding(12, 8, 12, 12), Tag = FrostyTheme.StoreStyled };
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 40));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 60));
        var errors = new ErrorProvider { BlinkStyle = ErrorBlinkStyle.NeverBlink };
        panel.Disposed += (_, _) => errors.Dispose();
        bool Check(int index)
        {
            var (label, box) = fields[index];
            int limit = index == 0 ? 100 : box.MaxLength;
            string error = index == 0 && string.IsNullOrWhiteSpace(box.Text) ? $"Vui lòng nhập {label.ToLower()}."
                : box.Text.Trim().Length > limit ? $"{label} tối đa {limit} ký tự." : "";
            errors.SetError(box, error);
            return error.Length == 0;
        }
        for (int i = 0; i < fields.Length; i++)
        {
            var (label, box) = fields[i];
            int index = i;
            box.Validating += (_, _) => Check(index);
            box.TextChanged += (_, _) => errors.SetError(box, "");
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / fields.Length));
            panel.Controls.Add(new Label { Text = label, Dock = DockStyle.Fill, ForeColor = FrostyTheme.Text,
                TextAlign = ContentAlignment.MiddleLeft, Font = FrostyTheme.HeaderFont }, i, 0);
            box.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            box.Margin = new Padding(4, 0, 16, 0);
            FrostyTheme.ApplyTextBox(box);
            panel.Controls.Add(box, i, 1);
        }
        void ActionButton(string caption, EventHandler click, bool primary)
        {
            var button = new FrostyButton(primary: primary) { Text = caption, Dock = DockStyle.Fill };
            button.Click += (sender, e) =>
            {
                if (click != remove)
                {
                    bool valid = true;
                    for (int i = 0; i < fields.Length; i++) valid &= Check(i);
                    if (!valid) return;
                }
                click(sender, e);
            };
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 108));
            panel.Controls.Add(button, panel.ColumnStyles.Count - 1, 1);
        }
        ActionButton("Thêm", add, true);
        ActionButton("Sửa", edit, false);
        ActionButton("Xóa", remove, false);
        return panel;
    }
}
