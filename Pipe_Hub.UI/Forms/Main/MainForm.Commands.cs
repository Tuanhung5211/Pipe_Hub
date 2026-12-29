using Pipe_Hub.UI.Forms.Admin;
using Pipe_Hub.UI.Forms.Player;
using Pipe_Hub.UI.Forms.Publisher;
using Pipe_Hub.UI.Forms.Shared;

namespace Pipe_Hub.UI.Forms.Main;

public partial class MainForm
{
    // Thêm trang vào đúng nhóm bên dưới. AddPage tạo mục menu, AddTab tạo nút trên thanh ngang.
    // Cả hai dùng chung OpenMdiChild<TForm>. Trang cần tham số dùng AddCommand.
    private void BuildCommands()
    {
        var system = AddMenu("Hệ thống");
        AddCommand(system, "Đổi mật khẩu", ChangePassword, Keys.Control | Keys.P);
        system.DropDownItems.Add(new ToolStripSeparator());
        AddCommand(system, "Đăng xuất", Logout, Keys.Control | Keys.Q);
        system.DropDownItems.Add(new ToolStripSeparator());
        AddCommand(system, "Thoát", Close, Keys.Alt | Keys.F4);

        if (_currentUser.IsAdmin)
        {
            BuildAdminCommands();
        }
        else
        {
            BuildPlayerCommands();
            if (_currentUser.HasPublisherAccess) BuildPublisherCommands();
        }

        if (_currentUser.IsAdmin || _currentUser.HasPublisherAccess)
            AddPage<ReportForm>(AddMenu("Báo cáo"), "Tổng quan và doanh thu");

        // Chỉ gắn sau khi đã dựng xong tất cả nhóm, kể cả Quản trị và Nhà phát hành.
        SuppressMenuDropdownsWhenCapturing(_menuStrip.Items);
        UpdateNavActive();
    }

    private void BuildPlayerCommands()
    {
        var player = AddMenu("Người chơi");
        AddPage<StorefrontForm>(player, "Trang chủ cửa hàng", Keys.Control | Keys.Shift | Keys.H);
        AddPage<StoreForm>(player, "Cửa hàng game", Keys.Control | Keys.S);
        AddCommand(player, "Tìm kiếm game", () => OpenSearchPage(string.Empty), Keys.Control | Keys.Shift | Keys.F);
        AddPage<CartForm>(player, "Giỏ hàng", Keys.Control | Keys.Shift | Keys.C);
        AddPage<MyNotificationsForm>(player, "Thông báo của tôi");
        AddPage<WishlistForm>(player, "Wishlist của tôi");
        AddPage<LibraryForm>(player, "Thư viện game", Keys.Control | Keys.L);
        AddPage<MarketForm>(player, "Chợ vật phẩm", Keys.Control | Keys.M);
        AddPage<DownloadsForm>(player, "Tải xuống", Keys.Control | Keys.J);
        AddPage<WalletForm>(player, "Ví của tôi", Keys.Control | Keys.W);
        AddPage<OrderHistoryForm>(player, "Lịch sử đơn hàng");
        AddPage<ProfileForm>(player, "Hồ sơ cá nhân");
        AddPage<PlayerAchievementForm>(player, "Thành tích của tôi");

        var help = AddMenu("Trợ giúp");
        AddPage<SupportForm>(help, "Trung tâm hỗ trợ");
        AddPage<ChatForm>(help, "Trợ lý ảo");
        AddPage<AiSpecsForm>(help, "AI Check cấu hình PC");

        AddTab<StorefrontForm>("CỬA HÀNG");
        AddTab<LibraryForm>("THƯ VIỆN");
        AddTab<MarketForm>("CHỢ");
        AddTab<ProfileForm>("HỒ SƠ");
        AddTab<SupportForm>("HỖ TRỢ");
        AddTab<InfoForm>("THÔNG TIN");
    }

    private void BuildPublisherCommands()
    {
        var publisher = AddMenu("Nhà phát hành");
        AddPage<GameManagementForm>(publisher, "Quản lý game");
        AddPage<BuildForm>(publisher, "Bản phát hành (Build)");
        AddPage<PricingForm>(publisher, "Cấu hình giá");
        AddPage<KeyGeneratorForm>(publisher, "Sinh key");
        AddPage<StorePageForm>(publisher, "Trang game");
        AddPage<AchievementForm>(publisher, "Thành tích");
        AddPage<MarketingPaymentForm>(publisher, "Thanh toán Marketing");

        AddTabSeparator();
        AddTab<GameManagementForm>("GAME CỦA TÔI");
    }

    private void BuildAdminCommands()
    {
        var admin = AddMenu("Quản trị");
        AddPage<UserManagementForm>(admin, "Quản lý người dùng");
        AddPage<CategoryForm>(admin, "Quản lý thể loại");
        AddPage<ApprovalForm>(admin, "Duyệt game");
        AddPage<GameManagementForm>(admin, "Quản lý game");
        AddPage<PackageApprovalForm>(admin, "Duyệt bộ cài");
        AddPage<OrderHistoryForm>(admin, "Quản lý đơn hàng");
        AddPage<TopUpApprovalForm>(admin, "Duyệt nạp tiền");
        AddPage<LogViewerForm>(admin, "Xem log hệ thống");
        AddPage<SupportForm>(admin, "Hỗ trợ người dùng");
        AddPage<NotificationForm>(admin, "Lịch sử Email");
        AddPage<SystemConfigForm>(admin, "Cấu hình hệ thống");

        AddTab<ReportForm>("TỔNG QUAN");
        AddTab<GameManagementForm>("QUẢN LÝ GAME");
        AddTab<ApprovalForm>("DUYỆT GAME");
        AddTab<UserManagementForm>("NGƯỜI DÙNG");
        AddTab<OrderHistoryForm>("ĐƠN HÀNG");
        AddTab<SupportForm>("HỖ TRỢ");
    }

    private ToolStripMenuItem AddMenu(string text)
    {
        var menu = new ToolStripMenuItem(text);
        _menuStrip.Items.Add(menu);
        return menu;
    }

    private void AddPage<TForm>(ToolStripMenuItem menu, string text, Keys shortcut = Keys.None) where TForm : Form =>
        AddCommand(menu, text, OpenMdiChild<TForm>, shortcut);

    private static void AddCommand(ToolStripMenuItem menu, string text, Action action, Keys shortcut = Keys.None)
    {
        var item = new ToolStripMenuItem(text) { ShortcutKeys = shortcut };
        item.Click += (_, _) => action();
        menu.DropDownItems.Add(item);
    }

    /// <summary>
    /// Khi chụp ngầm (PIPEHUB_OFFSCREEN/PIPEHUB_CAPTURE=1) hủy mọi sự kiện Opening của
    /// dropdown MenuStrip ở mọi cấp — menu không bao giờ hiện lên màn hình thật của người dùng,
    /// kể cả khi bị mở bằng UIA/ALT/phím tắt. Ngoài chế độ chụp thì không làm gì.
    /// </summary>
    private static void SuppressMenuDropdownsWhenCapturing(ToolStripItemCollection items)
    {
        if (Environment.GetEnvironmentVariable("PIPEHUB_OFFSCREEN") != "1"
            && Environment.GetEnvironmentVariable("PIPEHUB_CAPTURE") != "1")
            return;

        foreach (var obj in items)
        {
            if (obj is ToolStripMenuItem menuItem)
            {
                menuItem.DropDown.Opening += (s, e) => e.Cancel = true;
                SuppressMenuDropdownsWhenCapturing(menuItem.DropDownItems);
            }
        }
    }
}
