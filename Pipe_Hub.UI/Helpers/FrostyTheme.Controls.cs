using Pipe_Hub.UI.Controls;

namespace Pipe_Hub.UI.Helpers;

public static partial class FrostyTheme
{
    public static void ApplyMenuStrip(MenuStrip strip)
    {
        strip.Renderer = new FrostyRenderer();
        // T13 mục 1: MenuStrip chìm vào thanh tiêu đề tối (#171a21 = Page), chữ ≈12px
        // không đậm màu #8f98a0 (hover trắng xử lý trong FrostyRenderer), cao tối đa ~24px.
        strip.BackColor = Page;
        strip.ForeColor = TextMuted;
        strip.Font = MenuFont;
        strip.Padding = new Padding(4, 0, 0, 0);
        foreach (ToolStripItem item in strip.Items) ApplyItem(item);
    }

    public static void ApplyToolStrip(ToolStrip strip)
    {
        strip.Renderer = new FrostyRenderer();
        strip.BackColor = PanelSoft;
        strip.ForeColor = Text;
        foreach (ToolStripItem item in strip.Items) ApplyItem(item);
    }

    public static void ApplyStatusStrip(StatusStrip strip)
    {
        strip.Renderer = new FrostyRenderer();
        strip.BackColor = Panel;
        strip.ForeColor = TextMuted;
        foreach (ToolStripItem item in strip.Items) ApplyItem(item);
    }

    public static void ApplyGrid(DataGridView grid)
    {
        grid.BackgroundColor = PanelSoft;
        grid.GridColor = Border;
        grid.BorderStyle = BorderStyle.None;
        grid.EnableHeadersVisualStyles = false;

        grid.DefaultCellStyle.BackColor = Panel;
        grid.DefaultCellStyle.ForeColor = Text;
        grid.DefaultCellStyle.SelectionBackColor = AccentDark;
        grid.DefaultCellStyle.SelectionForeColor = Color.White;

        grid.AlternatingRowsDefaultCellStyle.BackColor = PanelSoft;
        grid.AlternatingRowsDefaultCellStyle.ForeColor = Text;

        grid.ColumnHeadersDefaultCellStyle.BackColor = PanelSoft;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Accent;
        grid.ColumnHeadersDefaultCellStyle.Font = HeaderFont;
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = PanelSoft;
        grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = Accent;

        grid.RowHeadersDefaultCellStyle.BackColor = PanelSoft;
        grid.RowHeadersDefaultCellStyle.ForeColor = TextMuted;

        // Tô màu chữ trạng thái (Approved xanh lá, Pending vàng, Rejected/Failed đỏ...)
        // để người dùng quét mắt nhanh như bảng Steamworks. Chỉ gắn handler một lần mỗi lưới.
        if (grid.Tag as string != "frosty-grid")
        {
            grid.Tag = "frosty-grid";
            grid.CellFormatting += (s, e) =>
            {
                if (e.Value is not string status) return;
                Color? color = status switch
                {
                    "Approved" or "Completed" or "Hoạt động" or "Active" => Lime,
                    "Pending" or "Open" or "Mới tiếp nhận" or "Đang xử lý" => Color.FromArgb(255, 193, 7),
                    "Rejected" or "Failed" or "Refunded" or "Khoá" or "Khóa" => Color.FromArgb(239, 83, 80),
                    "Resolved" => Accent,
                    _ => null
                };
                if (color is not null) e.CellStyle.ForeColor = color.Value;
            };
        }
    }

    public static void ApplyButton(Button button, bool primary = false)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderColor = primary ? Accent : Border;
        button.BackColor = primary ? AccentDark : Panel;
        button.ForeColor = primary ? Color.White : Text;
        button.Font = HeaderFont;
        button.Cursor = Cursors.Hand;
    }

    // Giữ giới hạn, định dạng và phím tăng giảm của NumericUpDown, bỏ nút mũi tên mặc định.
    private static void ApplyNumberField(NumericUpDown field)
    {
        field.BorderStyle = BorderStyle.FixedSingle;
        field.BackColor = StoreSearch;
        field.ForeColor = StoreWhite;
        foreach (Control child in field.Controls)
        {
            if (child is TextBox edit)
            {
                edit.BorderStyle = BorderStyle.None;
                edit.BackColor = StoreSearch;
                edit.ForeColor = StoreWhite;
            }
            else
            {
                child.Visible = false;
            }
        }
        field.Paint -= PaintNumberField;
        field.Paint += PaintNumberField;
    }

    // UpDownBase vẫn dành chỗ cho hai nút dù đã ẩn. Không đổi kích thước ô con trong lúc bố trí.
    private static void PaintNumberField(object? sender, PaintEventArgs e)
    {
        if (sender is not NumericUpDown field) return;
        using var background = new SolidBrush(StoreSearch);
        e.Graphics.FillRectangle(background, field.ClientRectangle);
        ControlPaint.DrawBorder(e.Graphics, field.ClientRectangle, Border, ButtonBorderStyle.Solid);
    }

    public static void ApplyTextBox(TextBoxBase box)
    {
        // Ô tìm Trang chủ (T13 mục 1) tự giữ nền #316282 đã chỉnh ở form cha — không ghi đè về Page.
        if (box.Tag as string == "frosty-searchbox")
        {
            box.Font = UiFont;
            return;
        }
        box.BackColor = Page;
        box.ForeColor = Text;
        box.BorderStyle = BorderStyle.FixedSingle;
        box.Font = UiFont;
    }

    public static void ApplyLabel(Label label, bool accent = false, bool lime = false)
    {
        // Icon kính lúp ô tìm (T13) giữ nền #316282 liền với ô tìm bên cạnh.
        if (label.Tag as string == "frosty-searchbox-icon") return;
        // Chip giảm giá trong PriceBlock giữ nền #4c6b22/chữ #a4d007 — ApplyAll không được xóa nền.
        if (label.Tag as string == "frosty-chip") return;
        label.ForeColor = lime ? Lime : accent ? Accent : Text;
        label.BackColor = Color.Transparent;
    }

    public static void ApplyTabControl(TabControl tabs)
    {
        tabs.Appearance = TabAppearance.FlatButtons;
        tabs.DrawMode = TabDrawMode.Normal;
        tabs.BackColor = PanelSoft;
        tabs.ForeColor = Text;
        foreach (TabPage page in tabs.TabPages)
        {
            page.BackColor = Panel;
            page.ForeColor = Text;
        }
    }

    /// <summary>Áp theme cho toàn bộ cây control mà không đụng tới handler hay dữ liệu.</summary>
    public static void ApplyAll(Control root)
    {
        // Giữ kiểu riêng của các nhóm này khi MainForm nhúng trang.
        if (root.Tag is StoreStyled) return;
        // Bong bóng chat tự vẽ màu riêng theo người gửi — không ghi đè màu nền của chúng.
        if (root.GetType().Name.Contains("Bubble"))
        {
            foreach (Control child in root.Controls) ApplyAll(child);
            return;
        }

        switch (root)
        {
            case Form form:
                Apply(form);
                break;
            case MenuStrip menu:
                ApplyMenuStrip(menu);
                break;
            case StatusStrip status:
                ApplyStatusStrip(status);
                break;
            case ToolStrip strip:
                ApplyToolStrip(strip);
                break;
            case DataGridView grid:
                ApplyGrid(grid);
                break;
            case TabControl tabs:
                ApplyTabControl(tabs);
                break;
            case NumericUpDown number:
                ApplyNumberField(number);
                return;
            case TextBoxBase textBox:
                ApplyTextBox(textBox);
                break;
            case Button button:
                ApplyButton(button, button is FrostyButton { Primary: true });
                break;
            case Label label:
                ApplyLabel(label);
                break;
            case ComboBox comboBox:
                comboBox.FlatStyle = FlatStyle.Flat;
                comboBox.BackColor = Panel;
                comboBox.ForeColor = Text;
                break;
            case ListBox listBox:
                listBox.BackColor = Panel;
                listBox.ForeColor = Text;
                listBox.BorderStyle = BorderStyle.FixedSingle;
                break;
            case DateTimePicker datePicker:
                datePicker.BackColor = Panel;
                datePicker.ForeColor = Text;
                datePicker.CalendarMonthBackground = Panel;
                datePicker.CalendarTitleBackColor = PanelSoft;
                datePicker.CalendarTitleForeColor = Accent;
                datePicker.CalendarTrailingForeColor = TextMuted;
                break;
            default:
                // Opt-out theo Tag: "frosty-transparent" giữ nền trong suốt (lộ gradient của panel cha),
                // "frosty-panelsoft" giữ nền PanelSoft thay vì Panel mặc định.
                if (root.Tag as string == "frosty-transparent")
                {
                    // Giữ nguyên BackColor trong suốt của control.
                }
                else if (root.Tag as string == "frosty-panelsoft")
                {
                    root.BackColor = PanelSoft;
                }
                else
                {
                    root.BackColor = Panel;
                }
                root.ForeColor = Text;
                break;
        }

        foreach (Control child in root.Controls) ApplyAll(child);
    }

    private static void ApplyItem(ToolStripItem item)
    {
        item.ForeColor = item is ToolStripStatusLabel ? TextMuted : Text;
        if (item is ToolStripTextBox textBox)
        {
            textBox.BackColor = Page;
            textBox.ForeColor = Text;
        }
        if (item is ToolStripMenuItem menu) ApplyMenuItems(menu.DropDownItems);
    }

    private static void ApplyMenuItems(ToolStripItemCollection items)
    {
        foreach (ToolStripItem item in items) ApplyItem(item);
    }

    private sealed class FrostyColorTable : ProfessionalColorTable
    {
        public override Color MenuStripGradientBegin => Page;
        public override Color MenuStripGradientEnd => Page;
        public override Color ToolStripDropDownBackground => Panel;
        public override Color MenuItemSelectedGradientBegin => AccentDark;
        public override Color MenuItemSelectedGradientEnd => AccentDark;
        public override Color MenuItemPressedGradientBegin => AccentDark;
        public override Color MenuItemPressedGradientEnd => AccentDark;
        public override Color MenuItemBorder => Border;
        public override Color MenuBorder => Border;
        public override Color ToolStripBorder => Border;
        public override Color ToolStripContentPanelGradientBegin => Page;
        public override Color ToolStripContentPanelGradientEnd => Page;
        public override Color ToolStripPanelGradientBegin => PanelSoft;
        public override Color ToolStripPanelGradientEnd => PanelSoft;
        public override Color SeparatorDark => Border;
        public override Color SeparatorLight => Panel;
    }

    private sealed class FrostyRenderer : ToolStripProfessionalRenderer
    {
        public FrostyRenderer() : base(new FrostyColorTable())
        {
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            if (e.ToolStrip is MenuStrip && e.ToolStrip.BackColor == StoreNav) return;
            // T13 mục 5: viền trên của StatusStrip/ToolStrip mặc định vẽ trắng mảnh trong client-area
            // (đo pixel #FFFFFF ở ảnh chụp) — vẽ lại bằng màu Border của theme cho đồng nhất.
            using var pen = new Pen(Border);
            e.Graphics.DrawLine(pen, 0, e.AffectedBounds.Top, e.AffectedBounds.Right, e.AffectedBounds.Top);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            // T13 mục 1: mục menu trên thanh chính màu #8f98a0, hover/đang chọn thì trắng;
            // mục trong dropdown giữ chữ sáng cho dễ đọc.
            e.TextColor = e.Item is ToolStripStatusLabel ? TextMuted
                : e.Item.Owner is MenuStrip ? (e.Item.Selected ? Color.White : TextMuted)
                : Text;
            base.OnRenderItemText(e);
        }
    }
}
