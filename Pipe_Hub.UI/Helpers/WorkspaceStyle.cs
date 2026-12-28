using Pipe_Hub.UI.Controls;

namespace Pipe_Hub.UI.Helpers;

/// <summary>Tiêu đề, khoảng cách và lưới cho các trang nghiệp vụ WinForms.</summary>
internal static class WorkspaceStyle
{
    internal const int AdminWidth = 1480;

    internal static Label Heading(Form form, string title, int maxWidth = 1200)
    {
        int Px(int value) => FrostyTheme.StorePixels(value, form.DeviceDpi);
        var fonts = FrostyTheme.StoreText(form.DeviceDpi);
        var bar = new BufferedPanel { Dock = DockStyle.Top, Height = Px(70), BackColor = FrostyTheme.Panel };
        var heading = new Label
        {
            Dock = DockStyle.Fill, Text = title, AutoEllipsis = true, UseMnemonic = false,
            Font = fonts.DetailTitle, ForeColor = FrostyTheme.StoreWhite, TextAlign = ContentAlignment.MiddleLeft
        };
        var status = new Label
        {
            Dock = DockStyle.Right, Width = Px(184), AutoEllipsis = true, UseMnemonic = false,
            Font = fonts.Body, ForeColor = FrostyTheme.Accent, TextAlign = ContentAlignment.MiddleRight
        };
        bar.Controls.AddRange([heading, status]);
        form.Controls.Add(bar);
        void Fit()
        {
            var side = Math.Max(Px(22), (form.ClientSize.Width - maxWidth) / 2);
            form.Padding = new Padding(side, 0, side, Px(20));
            bar.Height = Math.Max(heading.Font.Height + Px(14), Px(form.ClientSize.Height < Px(650) ? 52 : 72));
        }
        form.ClientSizeChanged += (_, _) => Fit();
        form.DpiChangedAfterParent += (_, _) => Fit();
        Fit();
        return status;
    }

    internal static void Table(Form form, string title, ToolStrip strip, DataGridView grid,
        string unit, string search, string empty, int maxWidth = 1200)
    {
        form.SuspendLayout();
        try
        {
            var count = Heading(form, title, maxWidth);
            Toolbar(strip, search);
            Grid(grid, empty);
            void Count() => count.Text = $"{grid.RowCount:N0} {unit}";
            grid.DataBindingComplete += (_, _) => Count();
            grid.RowsAdded += (_, _) => Count();
            grid.RowsRemoved += (_, _) => Count();
            Count();
        }
        finally { form.ResumeLayout(true); }
    }

    internal static string StatusText(string? status) => status switch
    {
        "Approved" => "Đã duyệt", "Completed" => "Hoàn tất", "Pending" => "Đang chờ",
        "Rejected" => "Từ chối", "Failed" => "Thất bại", "Refunded" => "Đã hoàn tiền",
        "Cancelled" or "Canceled" => "Đã hủy", _ => status ?? ""
    };

    internal static void PlayerHistory(DataGridView grid)
    {
        int pad = FrostyTheme.StorePixels(10, grid.DeviceDpi);
        grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        grid.DefaultCellStyle.Padding = new Padding(pad);
        grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.DisplayedCellsExceptHeaders;
        grid.CellFormatting += (_, e) =>
        {
            if (e.ColumnIndex < 0) return;
            var field = grid.Columns[e.ColumnIndex].DataPropertyName;
            if (field == "Status" && e.Value is string status) e.Value = StatusText(status);
            if (field is "Amount" or "TotalAmount" && e.Value is decimal price)
            {
                e.Value = $"{price:N0}đ";
                e.FormattingApplied = true;
            }
            if (e.Value is DateTime date && grid.DataSource != null) e.Value = date.ToLocalTime();
        };
    }

    internal static void Toolbar(ToolStrip strip, string search = "")
    {
        int Px(int n) => FrostyTheme.StorePixels(n, strip.DeviceDpi);
        FrostyTheme.ApplyToolStrip(strip);
        strip.GripStyle = ToolStripGripStyle.Hidden;
        strip.Padding = new Padding(Px(9), Px(7), Px(9), Px(7));
        strip.BackColor = FrostyTheme.SearchToolbar;
        var fonts = FrostyTheme.StoreText(strip.DeviceDpi);
        bool hasAction = false;
        foreach (ToolStripItem item in strip.Items)
        {
            if (!item.Available) continue;
            item.Font = fonts.Body;
            if (item is ToolStripButton button)
            {
                button.Font = fonts.Nav;
                button.Padding = new Padding(Px(11), Px(6), Px(11), Px(6));
                button.Margin = new Padding(0, 0, Px(5), 0);
                button.BackColor = !hasAction ? FrostyTheme.StoreTab : FrostyTheme.StoreWishlist;
                hasAction = true;
            }
            else if (item is ToolStripTextBox box)
            {
                box.AutoSize = false;
                bool localFilter = box.Name == "ActionFilter";
                box.Width = Px(localFilter ? 140 : 245);
                box.Alignment = localFilter ? ToolStripItemAlignment.Left : ToolStripItemAlignment.Right;
                box.TextBox.PlaceholderText = localFilter ? "Hành động" : search;
                box.TextBox.BorderStyle = BorderStyle.FixedSingle;
                box.BackColor = FrostyTheme.StoreSearch;
                box.ForeColor = FrostyTheme.StoreWhite;
            }
            else if (item is ToolStripControlHost host)
            {
                DarkScrollPanel.ApplyDarkScrollTheme(host.Control);
                host.Margin = new Padding(Px(4), 0, Px(10), 0);
                if (host.Control is ComboBox combo)
                {
                    combo.FlatStyle = FlatStyle.Flat;
                    combo.BackColor = FrostyTheme.StoreSearch;
                    combo.ForeColor = FrostyTheme.StoreWhite;
                }
            }
            else if (item is ToolStripLabel && item.Text == "Tìm:") item.Visible = false;
            else if (item is ToolStripSeparator) item.Visible = false;
        }
        strip.Renderer.RenderButtonBackground += (_, e) =>
        {
            using var fill = new SolidBrush(e.Item.Selected || e.Item.Pressed ? FrostyTheme.AccentDark : e.Item.BackColor);
            e.Graphics.FillRectangle(fill, new Rectangle(Point.Empty, e.Item.Size));
        };
    }

    internal static void Grid(DataGridView grid, string empty = "Chưa có dữ liệu")
    {
        FrostyTheme.ApplyGrid(grid);
        var fonts = FrostyTheme.StoreText(grid.DeviceDpi);
        int Px(int n) => FrostyTheme.StorePixels(n, grid.DeviceDpi);
        grid.Font = fonts.Body;
        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.GridColor = FrostyTheme.StoreDivider;
        grid.ColumnHeadersDefaultCellStyle.BackColor = FrostyTheme.SearchFilterHeader;
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = FrostyTheme.SearchFilterHeader;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = FrostyTheme.StoreWhite;
        grid.ColumnHeadersDefaultCellStyle.Font = fonts.Nav;
        grid.ColumnHeadersDefaultCellStyle.Padding = grid.DefaultCellStyle.Padding = new Padding(Px(8), 0, Px(8), 0);
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
        grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(Px(8), Px(9), Px(8), Px(9));
        grid.RowTemplate.Height = Math.Max(Px(40), fonts.Body.Height + Px(14));
        grid.DefaultCellStyle.SelectionBackColor = FrostyTheme.StoreTab;
        grid.AlternatingRowsDefaultCellStyle.BackColor = FrostyTheme.StorePanelEnd;
        DarkScrollPanel.ApplyDarkScrollTheme(grid);
        foreach (var bar in grid.Controls.OfType<ScrollBar>())
            DarkScrollPanel.ApplyDarkScrollTheme(bar);
        grid.Paint += (_, e) =>
        {
            if (grid.RowCount != 0 || grid.Columns.Count == 0) return;
            int y = grid.ColumnHeadersHeight + Px(28);
            TextRenderer.DrawText(e.Graphics, empty, fonts.Body, new Rectangle(0, y, grid.ClientSize.Width, Px(46)),
                FrostyTheme.TextMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        };
    }
}
