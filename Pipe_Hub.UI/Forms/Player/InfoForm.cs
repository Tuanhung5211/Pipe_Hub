using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

/// <summary>
/// Trang Thông tin (Đợt A theo PipeWeb): giới thiệu ngắn về Pipe Hub bằng WinForms —
/// nội dung tĩnh, không dữ liệu bịa; nút mở Trung tâm Hỗ trợ chạy thật qua MainForm.
/// </summary>
public class InfoForm : Form
{
    private Panel _colPanel = null!;

    public InfoForm()
    {
        InitializeComponents();
        CenterColumn();
        Resize += (_, _) => CenterColumn();
    }

    private void InitializeComponents()
    {
        Text = "Pipe Hub — Thông tin";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(1100, 640);
        MinimumSize = new Size(760, 480);
        Font = FrostyTheme.UiFont;
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = FrostyTheme.Page;
        Paint += (s, e) => FrostyTheme.PaintPageGradient(this, e);

        _colPanel = new Panel
        {
            Location = new Point(0, 0),
            Size = new Size(760, ClientSize.Height),
            BackColor = Color.Transparent,
            Tag = "frosty-transparent",
            Padding = new Padding(16, 20, 16, 16)
        };

        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = false,
            BackColor = Color.Transparent,
            Tag = "frosty-transparent"
        };

        Label Heading(string text) => new()
        {
            Text = text,
            AutoSize = true,
            Margin = new Padding(0, 14, 0, 4),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 13F, FontStyle.Bold),
            BackColor = Color.Transparent,
            Tag = "frosty-transparent",
            UseMnemonic = false
        };

        Label Body(string text) => new()
        {
            Text = text,
            AutoSize = true,
            MaximumSize = new Size(728, 0),
            Margin = new Padding(0, 0, 0, 2),
            ForeColor = FrostyTheme.Text,
            BackColor = Color.Transparent,
            Tag = "frosty-transparent",
            UseMnemonic = false
        };

        var lblTitle = new Label
        {
            Text = "THÔNG TIN",
            AutoSize = true,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 18F, FontStyle.Bold),
            BackColor = Color.Transparent,
            Tag = "frosty-transparent",
            UseMnemonic = false
        };
        flow.Controls.Add(lblTitle);

        flow.Controls.Add(Heading("Pipe Hub là gì?"));
        flow.Controls.Add(Body("Pipe Hub là cửa hàng bán game trên nền tảng Windows (WinForms .NET 10 + SQL Server), mô phỏng trải nghiệm của Steam và bản Pipe_Web: người chơi khám phá Cửa hàng, thêm game vào giỏ, thanh toán bằng ví Frosty hoặc quét VietQR, game được thêm trực tiếp vào Thư viện, nạp tiền vào ví, lưu game yêu thích và gửi đánh giá."));
        flow.Controls.Add(Body("Khu vực quản trị gồm Dashboard doanh thu, quản lý game/đơn hàng/thể loại, duyệt yêu cầu nạp tiền và hỗ trợ khách hàng; nhà phát hành quản lý game, bản phát hành, giá và sinh key tại gian hàng của mình."));

        flow.Controls.Add(Heading("Chức năng chính"));
        flow.Controls.Add(Body("• Cửa hàng với hero nổi bật, ưu đãi đặc biệt, gợi ý dựa trên game đã chơi và hàng thể loại.\n• Thư viện với giờ chơi và thành tích thật từ các phiên chơi.\n• Giỏ hàng, thanh toán ví/VietQR, nạp tiền vào ví.\n• Đánh giá Tích cực/Không tích cực (chỉ khi đã sở hữu game) và trợ lý AI Frosty trả lời tiếng Việt."));

        flow.Controls.Add(Heading("Công nghệ chính"));
        flow.Controls.Add(Body("• WinForms .NET 10, kiến trúc phân tầng UI/BLL/DAL; điều hướng bằng MenuStrip/ToolStrip/TabControl.\n• Entity Framework Core Code First + SQL Server; minh họa ADO.NET thuần đối chiếu ở module doanh thu.\n• LiveCharts2 cho biểu đồ Dashboard; ClosedXML/QuestPDF xuất báo cáo Excel/PDF; WebView2 phát trailer; HttpClient gọi dịch vụ AI bên ngoài."));

        flow.Controls.Add(Heading("Cần hỗ trợ?"));
        flow.Controls.Add(Body("Nếu bạn gặp vấn đề về thanh toán, tài khoản hoặc quyền sở hữu game, vui lòng mở Trung tâm Hỗ trợ để gửi yêu cầu kèm hình ảnh đính kèm."));

        var btnSupport = new FrostyButton(secondary: true)
        {
            Text = "Mở Trung tâm Hỗ trợ",
            Size = new Size(200, 34),
            Margin = new Padding(0, 8, 0, 0)
        };
        btnSupport.Click += (s, e) =>
        {
            for (Control? c = this; c is not null; c = c.Parent)
            {
                if (c is Pipe_Hub.UI.Forms.Main.MainForm main)
                {
                    main.OpenSupportPage();
                    break;
                }
            }
        };
        flow.Controls.Add(btnSupport);

        _colPanel.Controls.Add(flow);
        Controls.Add(_colPanel);

        FrostyTheme.ApplyAll(this);
        _colPanel.BackColor = Color.Transparent;
        flow.BackColor = Color.Transparent;
    }

    private void CenterColumn()
    {
        if (_colPanel is null) return;
        var w = FrostyTheme.ContentColumnWidth(Math.Max(280, ClientSize.Width));
        _colPanel.Width = w;
        _colPanel.Left = Math.Max(0, (ClientSize.Width - w) / 2);
        _colPanel.Height = ClientSize.Height;
    }
}
