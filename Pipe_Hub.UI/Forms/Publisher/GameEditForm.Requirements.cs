using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Publisher;

public partial class GameEditForm
{
    private Control BuildSystemRequirementsSection()
    {
        var section = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            BackColor = FrostyTheme.Page,
            Margin = new Padding(0)
        };
        section.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        var headerRow = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            BackColor = FrostyTheme.Page,
            Margin = new Padding(0, 0, 0, 8)
        };
        headerRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        headerRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        headerRow.Controls.Add(new Label
        {
            Text = "SYSTEM REQUIREMENTS (CẤU HÌNH)",
            AutoSize = true,
            Tag = "section-header",
            Margin = new Padding(0, 4, 0, 0)
        }, 0, 0);

        var toggles = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            BackColor = FrostyTheme.Page
        };
        toggles.Controls.Add(new Label
        {
            Text = "Hiển thị:",
            AutoSize = true,
            Tag = "muted-label",
            Margin = new Padding(0, 4, 6, 0)
        });

        var defs = new (string Key, string MinDefault, string RecDefault, bool Checked)[]
        {
            ("OS", "Windows 10 64-bit", "Windows 11 64-bit", true),
            ("Processor", "Intel Core i5 / AMD Ryzen 3", "Intel Core i7 / AMD Ryzen 5", true),
            ("Memory", "8 GB RAM", "16 GB RAM", true),
            ("Graphics", "GTX 1060 / RX 580", "RTX 2060 / RX 6600", true),
            ("DirectX", "Version 11", "Version 12", true),
            ("Storage", "20 GB available space", "20 GB available space", true),
            ("Additional Notes", "Ghi chú thêm (nếu có)...", "Ghi chú thêm (nếu có)...", false)
        };

        var columns = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            BackColor = FrostyTheme.Page
        };
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));

        var minCard = CreateRequirementCard("MINIMUM", out var minStack);
        minCard.Margin = new Padding(0, 0, 10, 0);
        var recCard = CreateRequirementCard("RECOMMENDED", out var recStack);
        recCard.Margin = new Padding(10, 0, 0, 0);

        foreach (var (key, minDefault, recDefault, isChecked) in defs)
        {
            var chk = new CheckBox
            {
                Text = key,
                AutoSize = true,
                Checked = isChecked,
                Margin = new Padding(0, 2, 10, 0)
            };
            toggles.Controls.Add(chk);

            var (minRow, minBox) = CreateRequirementRow(key, minDefault, isChecked);
            var (recRow, recBox) = CreateRequirementRow(key, recDefault, isChecked);
            minStack.Controls.Add(minRow);
            recStack.Controls.Add(recRow);

            chk.CheckedChanged += (_, _) =>
            {
                minRow.Visible = chk.Checked;
                recRow.Visible = chk.Checked;
            };

            _reqFields[key] = (chk, minRow, minBox, recRow, recBox);
        }

        headerRow.Controls.Add(toggles, 1, 0);
        section.Controls.Add(headerRow);

        columns.Controls.Add(minCard, 0, 0);
        columns.Controls.Add(recCard, 1, 0);
        section.Controls.Add(columns);
        return section;
    }

    private static Panel CreateRequirementCard(string title, out TableLayoutPanel stack)
    {
        var card = new Panel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = FrostyTheme.PanelSoft,
            Padding = new Padding(14)
        };
        card.Paint += (_, e) => PaintSolidBorder(e.Graphics, card.ClientRectangle, FrostyTheme.Border);

        stack = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            BackColor = FrostyTheme.PanelSoft
        };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        stack.Controls.Add(new Label
        {
            Text = title,
            AutoSize = true,
            Tag = "accent-label",
            Margin = new Padding(0, 0, 0, 8)
        });

        card.Controls.Add(stack);
        return card;
    }

    private static (Panel Row, TextBox Box) CreateRequirementRow(string label, string placeholder, bool visible)
    {
        var row = new Panel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = FrostyTheme.PanelSoft,
            Visible = visible,
            Margin = new Padding(0, 0, 0, 8)
        };

        var stack = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            BackColor = FrostyTheme.PanelSoft
        };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        stack.Controls.Add(new Label
        {
            Text = label,
            AutoSize = true,
            Tag = "muted-label",
            Margin = new Padding(0, 0, 0, 3)
        });

        var box = new TextBox
        {
            Dock = DockStyle.Top,
            PlaceholderText = placeholder,
            Margin = new Padding(0)
        };
        stack.Controls.Add(box);
        row.Controls.Add(stack);
        return (row, box);
    }
}
