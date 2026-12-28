using Pipe_Hub.UI.Forms.Main;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Controls;

/// <summary>Nhóm liên kết cuối nội dung cửa hàng, cuộn cùng trang.</summary>
internal sealed class StoreLinks : BufferedPanel
{
    internal StoreLinks(Action top, Action genres)
    {
        Tag = FrostyTheme.StoreStyled;
        BackColor = FrostyTheme.StorePrice;
        TableLayoutPanel Row(int columns) => new()
        {
            ColumnCount = columns, RowCount = 1, Dock = DockStyle.Fill, Margin = Padding.Empty
        };
        var layout = Row(5);
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));
        var brand = new BufferedPanel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        var mark = new Panel { Size = new Size(36, 36) };
        mark.Paint += MainForm.DrawPipeLogo;
        var logo = new Label { Text = "P I P E   H U B", AutoSize = true, ForeColor = FrostyTheme.Text };
        var caption = new Label
        {
            Text = "Nền tảng phát hành và quản lý trò chơi trên Windows.",
            ForeColor = FrostyTheme.TextMuted, AutoSize = false
        };
        brand.Controls.AddRange([mark, logo, caption]);
        brand.Resize += (_, _) =>
        {
            var fonts = FrostyTheme.StoreText(DeviceDpi);
            int side = Px(33);
            mark.SetBounds(0, 0, side, side);
            logo.Font = fonts.Logo;
            logo.Location = new Point(side + Px(8), Math.Max(0, (side - logo.PreferredHeight) / 2));
            caption.Font = fonts.Body;
            caption.SetBounds(0, mark.Bottom + Px(12), Math.Max(1, brand.Width - Px(26)), Px(94));
        };
        layout.Controls.Add(brand, 0, 0);
        int col = 1;
        void Group(string name, params (string Text, Action<MainForm> Open)[] items)
        {
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 17.5f));
            var list = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = items.Length + 1,
                Margin = Padding.Empty };
            var fonts = FrostyTheme.StoreText(DeviceDpi);
            list.Controls.Add(new Label { Text = name, Font = fonts.Nav, Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft, ForeColor = FrostyTheme.Text }, 0, 0);
            for (int i = 0; i <= items.Length; i++)
                list.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / (items.Length + 1)));
            int row = 1;
            foreach (var item in items)
            {
                var link = new Button
                {
                    Text = item.Text, FlatStyle = FlatStyle.Flat, TextAlign = ContentAlignment.MiddleLeft,
                    ForeColor = FrostyTheme.TextMuted, Cursor = Cursors.Hand, Margin = Padding.Empty,
                    Dock = DockStyle.Fill, Font = fonts.Body, UseMnemonic = false
                };
                link.FlatAppearance.BorderSize = 0;
                link.FlatAppearance.MouseOverBackColor = FrostyTheme.StorePanelEnd;
                link.MouseEnter += (_, _) => link.ForeColor = FrostyTheme.StoreWhite;
                link.MouseLeave += (_, _) => link.ForeColor = FrostyTheme.TextMuted;
                link.Click += (_, _) => { if (TopLevelControl is MainForm main) item.Open(main); };
                list.Controls.Add(link, 0, row++);
            }
            layout.Controls.Add(list, col++, 0);
        }
        Group("CỬA HÀNG", ("Đầu trang", _ => top()), ("Danh mục", _ => genres()),
            ("Ưu đãi", m => m.OpenExplorePage(null, null, "sale")), ("Bán chạy", m => m.OpenExplorePage(null, null, "bestselling")));
        Group("TRÒ CHƠI", ("Thư viện", m => m.OpenLibraryPage(0)), ("Yêu thích", m => m.OpenWishlistPage()),
            ("Thành tựu", m => m.OpenAchievementsPage()), ("Tìm game", m => m.OpenSearchPage("")));
        Group("TÀI KHOẢN", ("Hồ sơ", m => m.OpenProfilePage()), ("Ví của tôi", m => m.OpenWalletPage()),
            ("Giỏ hàng", m => m.OpenCartPage()), ("Đơn hàng", m => m.OpenOrderHistoryPage()));
        Group("TRỢ GIÚP", ("Hỗ trợ", m => m.OpenSupportPage()), ("Tin nhắn", m => m.OpenChatPage()),
            ("Cấu hình máy", m => m.OpenSpecsPage()), ("Về Pipe Hub", m => m.OpenInfoPage()));
        Controls.Add(layout);
    }

    private int Px(int n) => FrostyTheme.StorePixels(n, DeviceDpi);

    internal int Fit(int left, int width)
    {
        Padding = new Padding(left, Px(26), left, Px(30));
        return Height = Px(width < Px(850) ? 286 : 226);
    }
}
