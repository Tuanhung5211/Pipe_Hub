using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Forms.Main;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

public class InfoForm : Form
{
    public InfoForm()
    {
        Text = "Thông tin Pipe Hub";
        ClientSize = new Size(1100, 640);
        MinimumSize = new Size(760, 480);
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.None;
        var content = new DarkScrollPanel
        {
            Dock = DockStyle.Fill, Tag = FrostyTheme.StoreStyled, BackColor = FrostyTheme.Panel
        };
        Controls.Add(content);
        Load += (_, _) =>
        {
            WorkspaceStyle.Heading(this, Text, 1080);
            int Px(int n) => FrostyTheme.StorePixels(n, DeviceDpi);
            var fonts = FrostyTheme.StoreText(DeviceDpi);
            var links = new TableLayoutPanel { ColumnCount = 2, RowCount = 2, Height = Px(176), Dock = DockStyle.Top };
            for (int i = 0; i < 2; i++)
            {
                links.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
                links.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            }
            void Link(string title, string hint, Action<MainForm> open)
            {
                var button = new Button
                {
                    Text = title + "    ›\r\n" + hint, Dock = DockStyle.Fill, UseMnemonic = false,
                    Font = fonts.Nav, BackColor = FrostyTheme.DetailRail, ForeColor = FrostyTheme.StoreWhite,
                    TextAlign = ContentAlignment.MiddleLeft, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
                    Padding = new Padding(Px(14), 0, Px(12), 0), Enabled = TopLevelControl is MainForm
                };
                button.FlatAppearance.BorderSize = 0;
                button.FlatAppearance.MouseOverBackColor = FrostyTheme.AccentDark;
                button.Click += (_, _) => { if (TopLevelControl is MainForm shell) open(shell); };
                links.Controls.Add(button);
            }
            Link("Thư viện", "Mở trò chơi, xem giờ chơi và thành tựu.", shell => shell.OpenLibraryPage(0));
            Link("Lịch sử đơn hàng", "Tra cứu giao dịch và mã kích hoạt.", shell => shell.OpenOrderHistoryPage());
            Link("Kiểm tra cấu hình", "So sánh cấu hình máy với yêu cầu của game.", shell => shell.OpenSpecsPage());
            Link("Trung tâm hỗ trợ", "Gửi yêu cầu và theo dõi phản hồi.", shell => shell.OpenSupportPage());
            Label Block(string text, Font font, Color color, int height) => new()
            {
                Text = text, UseMnemonic = false, Dock = DockStyle.Top, Font = font,
                ForeColor = color, Height = Px(height), TextAlign = ContentAlignment.MiddleLeft
            };
            var intro = new BufferedPanel { Dock = DockStyle.Top, Height = Px(126),
                Padding = new Padding(Px(22), Px(10), Px(20), Px(10)), BackColor = FrostyTheme.SearchGlow };
            intro.Controls.AddRange([
                Block("Khám phá trò chơi và ưu đãi, lưu danh sách yêu thích, thanh toán bằng ví hoặc VietQR. Trò chơi đã mua có trong Thư viện để bạn chơi và viết đánh giá.", fonts.Body, FrostyTheme.Text, 60),
                Block("Pipe Hub cho Windows", fonts.Price, FrostyTheme.StoreWhite, 40)
            ]);
            var tech = Block("Ứng dụng dùng WinForms .NET 10 với MenuStrip, ToolStrip và TabControl. Giao diện, nghiệp vụ và dữ liệu được tách thành ba lớp.\r\n" +
                "Dữ liệu dùng SQL Server, Entity Framework Core và ADO.NET. LiveCharts2 hiển thị biểu đồ, ClosedXML và QuestPDF xuất báo cáo. WebView2 phát trailer, HttpClient kết nối trợ lý AI.",
                fonts.Body, FrostyTheme.TextMuted, 112);
            var roles = Block("Nhà phát hành quản lý trò chơi, bản phát hành, giá và mã kích hoạt. Quản trị viên theo dõi doanh thu, duyệt nội dung, xử lý yêu cầu nạp tiền và hỗ trợ người dùng.",
                fonts.Body, FrostyTheme.Text, 65);
            void Fit()
            {
                foreach (var label in new[] { tech, roles })
                    label.Height = label.GetPreferredSize(new Size(Math.Max(180, content.ClientSize.Width - Px(18)), 0)).Height + Px(14);
            }
            content.Controls.AddRange([tech, Block("Công nghệ", fonts.Section, FrostyTheme.StoreWhite, 40), roles,
                Block("Quản lý phát hành", fonts.Section, FrostyTheme.StoreWhite, 46), links,
                Block("Truy cập nhanh", fonts.Section, FrostyTheme.StoreWhite, 50), intro]);
            content.ClientSizeChanged += (_, _) => Fit();
            Fit();
        };
    }
}
