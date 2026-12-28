using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Pipe_Hub.UI.Controls;

namespace Pipe_Hub.UI.Helpers;

/// <summary>
/// Dark "Steam/Frosty" visual language implemented with native WinForms controls only.
/// Layout stays desktop-standard (MenuStrip/ToolStrip + MDI child + StatusStrip);
/// only palette/typography are borrowed from Pipe_Web. No behaviour is changed.
/// </summary>
public static class FrostyTheme
{
    public static readonly Color Page = Color.FromArgb(23, 26, 33);        // #171a21
    public static readonly Color Panel = Color.FromArgb(27, 40, 56);       // #1b2838
    public static readonly Color PanelSoft = Color.FromArgb(22, 32, 45);   // #16202d
    public static readonly Color Border = Color.FromArgb(42, 71, 94);      // #2a475e
    public static readonly Color Accent = Color.FromArgb(102, 192, 244);   // #66c0f4
    public static readonly Color AccentDark = Color.FromArgb(42, 74, 102); // #2a4a66
    public static readonly Color Lime = Color.FromArgb(190, 238, 17);      // #beee11
    public static readonly Color Text = Color.FromArgb(199, 213, 224);    // #c7d5e0 (Steam body text)
    public static readonly Color TextMuted = Color.FromArgb(143, 152, 160); // #8f98a0 (Steam secondary text)
    internal static readonly Color InputError = Color.FromArgb(255, 159, 146);

    // Thanh điều hướng người chơi và phần đầu trang Cửa hàng.
    internal static readonly Color[] CategoryTints =
    [
        Color.FromArgb(142, 31, 36), Color.FromArgb(151, 90, 17), Color.FromArgb(114, 137, 29),
        Color.FromArgb(18, 126, 139), Color.FromArgb(72, 34, 134)
    ];
    public static readonly Color CampaignBase = Color.FromArgb(14, 33, 54);
    public static readonly Color Twilight = Color.FromArgb(41, 65, 122);
    public static readonly Color SkyGlow = Color.FromArgb(70, 169, 186);
    public static readonly Color DistantPines = Color.FromArgb(27, 69, 104);
    public static readonly Color Ice = Color.FromArgb(186, 239, 250);
    internal static readonly Color CampaignSnow = Color.FromArgb(237, 251, 255);
    internal static readonly Color CampaignHorizon = Color.FromArgb(201, 225, 245);
    internal static readonly Color CampaignInk = Color.FromArgb(75, 36, 94);
    internal static readonly Color CampaignBerry = Color.FromArgb(147, 54, 116);
    internal static readonly Color CampaignShelf = Color.FromArgb(37, 56, 89);
    public static readonly Color DetailShade = Color.FromArgb(182, Panel);
    public static readonly Color DetailBackdrop = Color.FromArgb(15, 26, 37);
    internal static readonly Color DetailToolbar = Color.FromArgb(25, 38, 54);
    internal static readonly Color DetailAction = Color.FromArgb(26, 159, 255);
    internal static readonly Color DetailInput = Color.FromArgb(52, 64, 78);
    internal static readonly Color DetailSide = Color.FromArgb(20, 30, 42);
    internal static readonly Color DetailRail = Color.FromArgb(48, 63, 79);
    internal static readonly Color DetailCard = Color.FromArgb(39, 48, 57);
    internal static readonly Color DetailHint = Color.FromArgb(194, 194, 194);
    internal static readonly Color DetailHintText = Color.FromArgb(61, 61, 63);
    public static readonly Color DetailBuyLeft = Color.FromArgb(42, 59, 74);
    public static readonly Color DetailBuyRight = Color.FromArgb(83, 99, 115);
    public static readonly Color ChartRow = Color.FromArgb(38, 56, 88);
    public static readonly Color ChartActive = Color.FromArgb(62, 88, 136);
    internal static readonly Color ChartPanel = Color.FromArgb(20, 53, 82);
    internal static readonly Color ChartBackdrop = Color.FromArgb(16, 37, 61);
    internal static readonly Color ChartTag = Color.FromArgb(64, 91, 136);
    internal static readonly Color HoverPanel = Color.FromArgb(52, 70, 84);
    internal static readonly Color HoverReview = Color.FromArgb(31, 43, 54);
    internal static readonly Color HoverChip = Color.FromArgb(70, 88, 106);
    internal static readonly Color SearchResult = Color.FromArgb(22, 32, 45);
    internal static readonly Color SearchToolbar = Color.FromArgb(16, 24, 34);
    internal static readonly Color SearchFilterHeader = Color.FromArgb(50, 62, 76);
    internal static readonly Color SearchGlow = Color.FromArgb(34, 64, 91);
    public static readonly Color ReviewCard = Color.FromArgb(18, 31, 44);
    public static readonly Color ReviewSelected = Color.FromArgb(33, 57, 78);
    public static readonly Color StoreNav = Color.FromArgb(23, 29, 37);
    public static readonly Color StoreNavText = Color.FromArgb(220, 222, 225);
    public static readonly Color StoreBar = Color.FromArgb(26, 39, 55);
    public static readonly Color StoreBarEnd = Color.FromArgb(24, 36, 51);
    public static readonly Color StoreTab = Color.FromArgb(27, 68, 103);
    public static readonly Color StoreSearch = Color.FromArgb(40, 55, 69);
    public static readonly Color StoreAction = Color.FromArgb(103, 193, 245);
    public static readonly Color StoreWishlist = Color.FromArgb(40, 66, 88);
    public static readonly Color StoreCart = Color.FromArgb(86, 117, 19);
    public static readonly Color StoreEdge = Color.FromArgb(34, 56, 77);
    public static readonly Color StoreDivider = Color.FromArgb(47, 61, 75);
    public static readonly Color StorePanelEnd = Color.FromArgb(23, 33, 45);
    public static readonly Color StorePrice = Color.FromArgb(10, 15, 21);
    public static readonly Color StoreDot = Color.FromArgb(89, 97, 106);
    public static readonly Color StoreDotSelected = Color.FromArgb(210, 211, 212);
    public static readonly Color StoreWhite = Color.FromArgb(255, 255, 255);
    public static readonly Color StoreOverlay = Color.FromArgb(205, StorePrice);
    public static readonly Color StoreShadow = Color.FromArgb(55, Color.Black);
    public static readonly Font StoreLogoFont = new("Segoe UI", 11F, FontStyle.Bold);
    // Cùng một cột 1200px trên màn rộng. Giữ mật độ chữ gần mẫu ở 125%,
    // tiếp tục tăng cỡ hiển thị khi người dùng chọn DPI cao hơn.
    internal sealed class StoreFonts(float scale)
    {
        public readonly Font Campaign = new("Segoe UI Black", 34F * scale);
        public readonly Font Logo = new("Segoe UI", 11F * scale, FontStyle.Bold);
        public readonly Font Nav = new("Segoe UI", 9.5F * scale, FontStyle.Bold);
        public readonly Font SmallBold = new("Segoe UI", 8.5F * scale, FontStyle.Bold);
        public readonly Font Body = new("Segoe UI", 10F * scale);
        public readonly Font Section = new("Segoe UI", 11F * scale, FontStyle.Bold);
        public readonly Font Link = new("Segoe UI", 10F * scale, FontStyle.Underline);
        public readonly Font DetailTitle = new("Segoe UI Semibold", 19F * scale);
        public readonly Font ProductTitle = new("Segoe UI Semibold", 23F * scale);
        public readonly Font ProductBody = new("Segoe UI", 12.5F * scale);
        public readonly Font ProductCaption = new("Segoe UI", 10F * scale);
        public readonly Font ProductMenu = new("Segoe UI Semibold", 11.5F * scale);
        public readonly Font ChartTitle = new("Segoe UI", 26F * scale, FontStyle.Bold);
        public readonly Font ChartGame = new("Segoe UI", 12F * scale);
        public readonly Font Caption = new("Segoe UI", 8.5F * scale);
        public readonly Font OldPrice = new("Segoe UI", 8.5F * scale, FontStyle.Strikeout);
        public readonly Font Price = new("Segoe UI", 13F * scale, FontStyle.Bold);
        public readonly Font Title = new("Segoe UI", 18F * scale, FontStyle.Bold);
        public readonly Font LongTitle = new("Segoe UI", 15F * scale, FontStyle.Bold);
        public readonly Font Glyph = new("Segoe MDL2 Assets", 10F * scale);
    }

    private static readonly StoreFonts NormalStoreFonts = new(1F);
    private static readonly StoreFonts CompactStoreFonts = new(0.84F);
    internal static StoreFonts StoreText(int dpi) => dpi >= 120 ? CompactStoreFonts : NormalStoreFonts;
    internal static int StorePixels(int value, int dpi) =>
        (int)Math.Round(value * Math.Max(1d, dpi / 120d), MidpointRounding.AwayFromZero);

    public const string StoreStyled = "store-styled";

    // Căn theo tâm cửa sổ, chừa cả hai lề đủ chỗ cho thanh cuộn dọc.
    public static int StoreInset(int width, int dpi) =>
        Math.Max(24 * dpi / 96, (width - 1200) / 2);

    internal static Rectangle StoreSectionBounds(Control section, int width)
    {
        int viewport = section.FindForm()?.ClientSize.Width ?? width;
        int inset = StoreInset(viewport, section.DeviceDpi);
        int available = Math.Min(viewport - 2 * inset, width - inset);
        return new Rectangle(inset, 0, Math.Max(1, available), section.Height);
    }

    public static void DrawStoreImage(Graphics graphics, Image image, Rectangle bounds, bool alignTop = false)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0) return;
        var scale = Math.Min(1.2, Math.Max((double)bounds.Width / image.Width, (double)bounds.Height / image.Height));
        int w = (int)Math.Round(image.Width * scale), h = (int)Math.Round(image.Height * scale);
        var state = graphics.Save();
        try
        {
            graphics.SetClip(bounds, CombineMode.Intersect);
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.DrawImage(image, bounds.X + (bounds.Width - w) / 2, bounds.Y + (alignTop ? 0 : (bounds.Height - h) / 2), w, h);
        }
        finally { graphics.Restore(state); }
    }

    // Số đo từ Steam thật (docs/STEAM_REF.md, ref/measurements.json) — đợt 2 T3b/T3c:
    public static readonly Color DiscountBg = Color.FromArgb(76, 107, 34);       // chip khung mua Steam #4c6b22 (đo DOM)
    public static readonly Color DiscountBright = Color.FromArgb(161, 205, 68);  // chip thẻ trang chủ Steam #a1cd44 (đo DOM)
    public static readonly Color BuyBoxText = Color.FromArgb(172, 178, 184);     // chữ trong khung mua #acb2b8 (đo DOM)
    public static readonly Color ReviewMuted = Color.FromArgb(121, 138, 149);    // nhãn đánh giá #798a95 (đo DOM)
    public static readonly Color ReviewNegative = Color.FromArgb(217, 95, 75);   // mức tiêu cực — ước lượng từ ảnh mẫu Steam
    public static readonly Color SearchRowBg = Color.FromArgb(51, 0, 0, 0);      // hàng tìm kiếm Steam rgba(0,0,0,0.2) (đo DOM)
    public static readonly Color SearchRowBgSolid = Color.FromArgb(18, 21, 26);  // SearchRowBg pha trên Page #171a21 (dạng đặc để vẽ được)

    // Palette đợt T13 (bảng màu yêu cầu): nút mua/chơi, nút phụ, badge giảm giá, ô tìm, khung mua chi tiết.
    public static readonly Color GradientBuyTop = Color.FromArgb(117, 176, 34);      // #75b022
    public static readonly Color GradientBuyBottom = Color.FromArgb(88, 138, 27);    // #588a1b
    public static readonly Color GradientSecondaryTop = Color.FromArgb(65, 122, 155); // #417a9b
    public static readonly Color DiscountText = Color.FromArgb(164, 208, 7);          // #a4d007 chữ chip giảm giá
    public static readonly Color SearchBoxBg = Color.FromArgb(39, 72, 97);            // #316282 ở độ mờ ~55% trên nền tối
    public static readonly Color NavUnderline = Color.FromArgb(26, 159, 255);         // #1a9fff gạch chân nav đang chọn (PipeWeb)

    /// <summary>Chiều rộng cột nội dung dùng chung: ~940px như trang chủ Steam, tối đa 1200px ở màn rộng (STEAM_REF).</summary>
    public static int ContentColumnWidth(int availableWidth)
    {
        if (availableWidth >= 1500) return ContentMaxWidth;
        return Math.Min(ContentHomeWidth, Math.Max(280, availableWidth));
    }
    public const int ContentHomeWidth = 940;   // cột nội dung trang chủ Steam (STEAM_REF)
    public const int ContentMaxWidth = 1200;   // cột trang chi tiết/tìm kiếm Steam (đo DOM)
    public const int SearchRowHeight = 72;     // hàng tìm kiếm Steam (đo DOM) — dùng cho GameRowControl (T4)

    /// <summary>
    /// Tên nhà phát hành hiển thị cho người dùng: tên seed chung chung ("Nhà phát hành Alpha/Beta")
    /// không được in ra — thay bằng fallback (thể loại) hoặc để trống (T8-2).
    /// </summary>
    public static string DisplayPublisher(string? publisherName, string? fallbackText)
    {
        var name = publisherName?.Trim() ?? string.Empty;
        if (name is "Nhà phát hành Alpha" or "Nhà phát hành Beta")
            return fallbackText?.Trim() ?? string.Empty;
        return name;
    }

    public static readonly Font UiFont = new("Segoe UI", 9F);
    public static readonly Font HeaderFont = new("Segoe UI", 10F, FontStyle.Bold);

    // Hệ cỡ chữ thống nhất (T13 mục 6) — mọi form dùng các hằng này thay cho new Font lẻ tẻ.
    public static readonly Font PageTitleFont = new("Segoe UI", 18F, FontStyle.Bold);
    public static readonly Font SectionTitleFont = new("Segoe UI", 11F, FontStyle.Bold);
    public static readonly Font BodyFont = new("Segoe UI", 9.5F);
    public static readonly Font CaptionFont = new("Segoe UI", 8.5F);
    public static readonly Font MenuFont = new("Segoe UI", 9F); // ≈12px ở 96dpi, không đậm

    /// <summary>Tô gradient dọc — tạo chiều sâu nền kiểu Steam store/library.</summary>
    public static void DrawVerticalGradient(Graphics graphics, Rectangle bounds, Color top, Color bottom)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0) return;
        using var brush = new LinearGradientBrush(bounds, top, bottom, LinearGradientMode.Vertical);
        graphics.FillRectangle(brush, bounds);
    }

    /// <summary>
    /// Nền trang toàn cục (T13 mục 5): gradient dọc #1b2838 → #171a21 trải hết bề ngang —
    /// gắn vào Paint của Form để hai bên cột nội dung không còn mảng đen trơn (BackColor Page đặc).
    /// </summary>
    public static void PaintPageGradient(Control control, PaintEventArgs e) =>
        DrawVerticalGradient(e.Graphics, control.ClientRectangle, Panel, Page);

    /// <summary>Đường bo góc dùng cho nút/card tự vẽ (GDI+).</summary>
    public static GraphicsPath RoundedRect(Rectangle bounds, int radius)
    {
        var path = new GraphicsPath();
        var d = Math.Max(1, radius * 2);
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void Apply(Form form)
    {
        form.BackColor = Page;
        form.ForeColor = Text;
        form.Font = UiFont;

        if (form.IsHandleCreated)
        {
            SetDarkTitleBar(form);
        }
        else
        {
            form.HandleCreated += (_, _) => SetDarkTitleBar(form);
        }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    /// <summary>Bật thanh tiêu đề tối của Windows (bỏ thanh trắng mặc định).</summary>
    public static void SetDarkTitleBar(Form form)
    {
        if (form.IsDisposed || !form.IsHandleCreated) return;
        try
        {
            var value = 1;
            // 20 = DWMWA_USE_IMMERSIVE_DARK_MODE (Win11), 19 cho các bản cũ hơn.
            if (DwmSetWindowAttribute(form.Handle, 20, ref value, sizeof(int)) != 0)
            {
                DwmSetWindowAttribute(form.Handle, 19, ref value, sizeof(int));
            }
        }
        catch
        {
            // Máy không hỗ trợ DWM dark mode thì giữ nguyên thanh tiêu đề mặc định.
        }
    }

    /// <summary>Định dạng giá dùng chung: 0đ hiển thị "Miễn phí", còn lại kèm dấu chấm nghìn kiểu Việt Nam.</summary>
    public static string FormatPrice(decimal value) =>
        value <= 0 ? "Miễn phí" : value.ToString("N0", CultureInfo.GetCultureInfo("vi-VN")) + "đ";

    /// <summary>Định dạng thời gian chơi: dưới 1 giờ hiện số phút, từ 1 giờ hiện số giờ (VD "14 giờ", "1,5 giờ").</summary>
    public static string FormatPlaytime(int totalMinutes)
    {
        if (totalMinutes < 60) return $"{totalMinutes} phút";
        var hours = totalMinutes / 60m;
        return hours % 1 == 0
            ? $"{(int)hours} giờ"
            : $"{hours.ToString("0.0", CultureInfo.GetCultureInfo("vi-VN"))} giờ";
    }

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
