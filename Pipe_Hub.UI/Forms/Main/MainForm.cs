using Microsoft.Extensions.DependencyInjection;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.BLL.Security;
using Pipe_Hub.UI.Forms.Admin;
using Pipe_Hub.UI.Forms.Auth;
using Pipe_Hub.UI.Forms.Player;
using Pipe_Hub.UI.Forms.Publisher;
using Pipe_Hub.UI.Forms.Shared;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Main;

public class MainForm : Form
{
    private readonly CurrentUserContext _currentUser;
    private readonly IServiceProvider _serviceProvider;

    private MenuStrip _menuStrip = null!;
    private StatusStrip _statusStrip = null!;
    private ToolStripStatusLabel _lblStatus = null!;
    private ToolStripStatusLabel _lblRole = null!;
    private ToolStripStatusLabel _lblWallet = null!;
    private Panel _tabContent = null!;
    private Form? _currentForm;
    private IDisposable? _currentScope;
    private Type? _currentFormType;
    private Panel _navBar = null!;
    private FlowLayoutPanel _navFlow = null!;
    private Button? _btnNavWallet;
    private readonly List<(Type FormType, Button Button)> _navButtons = new();

    public bool LogoutRequested { get; private set; }

    public MainForm(CurrentUserContext currentUser, IServiceProvider serviceProvider)
    {
        _currentUser = currentUser;
        _serviceProvider = serviceProvider;

        InitializeComponents();
        BuildMenuByRole();
        BuildNavButtons();
        // MenuStrip chìm vào nền thanh tiêu đề #171a21 (T13 mục 1) — không ghi đè về PanelSoft như trước.
        _menuStrip.BackColor = FrostyTheme.Page;
        _ = LoadWalletBalanceAsync();

        // Mở tab mặc định theo vai trò để màn hình chính không trống.
        try
        {
            if (_currentUser.IsAdmin) OpenMdiChild<DashboardForm>();
            else if (_currentUser.IsPublisher) OpenMdiChild<GameManagementForm>();
            else if (_currentUser.IsPlayer) OpenMdiChild<StorefrontForm>();
        }
        catch
        {
            // Mở tab mặc định lỗi không được chặn đăng nhập.
        }

        // Chụp ngầm: mở thẳng trang đích theo PIPEHUB_START_PAGE (cart|wallet|profile|search|library|wishlist|storefront)
        // để script không phải điều hướng qua MenuStrip/phím tắt (menu không bao giờ hiện lên màn hình thật).
        if (Environment.GetEnvironmentVariable("PIPEHUB_OFFSCREEN") == "1"
            || Environment.GetEnvironmentVariable("PIPEHUB_CAPTURE") == "1")
        {
            try
            {
                switch ((Environment.GetEnvironmentVariable("PIPEHUB_START_PAGE") ?? string.Empty).Trim().ToLowerInvariant())
                {
                    case "cart": OpenCartPage(); break;
                    case "wallet": OpenWalletPage(); break;
                    case "profile": OpenProfilePage(); break;
                    case "search": OpenSearchPage(string.Empty); break;
                    case "library": OpenMdiChild<LibraryForm>(); break;
                    case "wishlist": OpenMdiChild<WishlistForm>(); break;
                    case "notifications": OpenMdiChild<MyNotificationsForm>(); break;
                    case "explore": OpenExplorePage(null, null, null); break;
                    case "info": OpenInfoPage(); break;
                }
            }
            catch
            {
                // Mở trang đích chụp lỗi không được chặn đăng nhập.
            }
        }
    }

    private void InitializeComponents()
    {
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;

        Text = "Pipe Hub — Hệ thống quản lý phát hành game";

        // Chế độ test ngầm (PIPEHUB_OFFSCREEN=1): không maximize, đặt cửa sổ ngoài màn hình ngay từ đầu
        // để không bao giờ hiện lên desktop người dùng khi script kiểm tra tự động chạy.
        if (Environment.GetEnvironmentVariable("PIPEHUB_OFFSCREEN") == "1")
        {
            WindowState = FormWindowState.Normal;
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-3200, -200);
            Size = new Size(1920, 1040);
        }
        else
        {
            WindowState = FormWindowState.Maximized;
            StartPosition = FormStartPosition.CenterScreen;
        }
        Font = FrostyTheme.UiFont;

        _menuStrip = new MenuStrip
        {
            Dock = DockStyle.Top,
            // T13 mục 1: ≈12px (9pt), không đậm — ApplyMenuStrip lo màu nền/chữ.
            Font = FrostyTheme.MenuFont
        };
        MainMenuStrip = _menuStrip;

        // Chụp ngầm: cấm MỌI dropdown MenuStrip (mọi cấp, mọi vai trò) bật lên màn hình thật.
        // Gắn ngay tại đây cho các item hiện có và gắn lại trong BuildMenuByRole sau mỗi lần dựng lại.
        SuppressMenuDropdownsWhenCapturing(_menuStrip.Items);

        // T14 mục 1: chỉ giữ MỘT StatusStrip mỏng ở đáy cửa sổ — SizingGrip=false, chữ nhỏ #8f98a0.
        _statusStrip = new StatusStrip { Dock = DockStyle.Bottom, SizingGrip = false };

        _lblStatus = new ToolStripStatusLabel
        {
            Text = $"Xin chào, {_currentUser.FullName ?? _currentUser.Username}",
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = FrostyTheme.TextMuted,
            Font = FrostyTheme.CaptionFont
        };

        _lblRole = new ToolStripStatusLabel
        {
            Text = $"Vai trò: {_currentUser.RoleName}",
            ForeColor = FrostyTheme.TextMuted,
            Font = FrostyTheme.CaptionFont
        };

        _lblWallet = new ToolStripStatusLabel
        {
            Text = string.Empty,
            Spring = true,
            TextAlign = ContentAlignment.MiddleRight,
            ForeColor = FrostyTheme.TextMuted,
            Font = FrostyTheme.CaptionFont
        };

        _statusStrip.Items.AddRange(new ToolStripItem[] { _lblStatus, _lblRole, _lblWallet });

        // Một trang lớn duy nhất: mỗi chức năng mở sẽ thay thế toàn bộ vùng nội dung
        // (không thanh tab, không cửa sổ con nhỏ lơ lửng như MDI cũ).
        _tabContent = new Panel { Dock = DockStyle.Fill, BackColor = FrostyTheme.Panel };
        _tabContent.Paint += (s, e) => FrostyTheme.DrawVerticalGradient(e.Graphics, _tabContent.ClientRectangle,
            FrostyTheme.Panel, FrostyTheme.Page);

        // Thanh điều hướng kiểu Steam ngay dưới MenuStrip: tab lớn bên trái,
        // ví + chuông thông báo + tên người dùng bên phải. MenuStrip vẫn giữ nguyên
        // để điều hướng đầy đủ theo vai trò (yêu cầu đồ án).
        _navBar = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = FrostyTheme.Page };
        _navBar.Paint += (s, e) => FrostyTheme.DrawVerticalGradient(e.Graphics, _navBar.ClientRectangle,
            FrostyTheme.PanelSoft, FrostyTheme.Panel);
        _navFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent,
            Padding = new Padding(8, 4, 0, 0),
            WrapContents = false
        };
        _navBar.Controls.Add(_navFlow);

        // FINAL mục B1 (theo PipeWeb): logo chấm tròn + tên PIPE HUB ở đầu thanh điều hướng.
        var lblLogoDot = new Label
        {
            Text = "●",
            AutoSize = true,
            Margin = new Padding(8, 10, 2, 0),
            ForeColor = FrostyTheme.Accent,
            Font = new Font("Segoe UI", 11F, FontStyle.Bold),
            BackColor = Color.Transparent
        };
        var lblLogo = new Label
        {
            Text = "PIPE HUB",
            AutoSize = true,
            Margin = new Padding(0, 10, 16, 0),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 11F, FontStyle.Bold),
            BackColor = Color.Transparent
        };
        _navFlow.Controls.Add(lblLogoDot);
        _navFlow.Controls.Add(lblLogo);

        var navRight = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            Width = 380,
            BackColor = Color.Transparent,
            Padding = new Padding(0, 4, 8, 0),
            WrapContents = false,
            FlowDirection = FlowDirection.RightToLeft
        };
        _btnNavWallet = new Button
        {
            Text = "Ví: …",
            AutoSize = false,
            Width = 176,
            Height = 32,
            Padding = new Padding(10, 0, 10, 0),
            Margin = new Padding(6, 0, 0, 0),
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            ForeColor = FrostyTheme.Lime,
            BackColor = Color.FromArgb(74, 107, 34),
            Font = FrostyTheme.HeaderFont,
            Visible = _currentUser.IsPlayer
        };
        _btnNavWallet.FlatAppearance.BorderSize = 0;
        _btnNavWallet.Click += (s, e) => OpenMdiChild<WalletForm>();

        var btnBell = new Button
        {
            Text = "🔔",
            Width = 38,
            Height = 32,
            Margin = new Padding(6, 0, 0, 0),
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            ForeColor = FrostyTheme.Text,
            BackColor = Color.Transparent
        };
        btnBell.FlatAppearance.BorderSize = 0;
        btnBell.Click += (s, e) => OpenMdiChild<MyNotificationsForm>();

        var lblNavUser = new Label
        {
            AutoSize = true,
            Margin = new Padding(6, 8, 0, 0),
            ForeColor = FrostyTheme.Text,
            Font = FrostyTheme.HeaderFont,
            Text = _currentUser.FullName ?? _currentUser.Username
        };
        // FINAL mục B1: ô avatar chữ cái đầu (thay emoji người dùng) ngay bên trái tên.
        var avatarSource = (_currentUser.FullName ?? _currentUser.Username ?? "?").Trim();
        var lblAvatar = new Label
        {
            Text = avatarSource.Length > 0 ? avatarSource[..1].ToUpperInvariant() : "?",
            Size = new Size(26, 26),
            Margin = new Padding(0, 3, 6, 0),
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = FrostyTheme.PanelSoft,
            ForeColor = FrostyTheme.Accent,
            Font = FrostyTheme.HeaderFont
        };
        navRight.Controls.Add(_btnNavWallet);
        navRight.Controls.Add(btnBell);
        navRight.Controls.Add(lblNavUser);
        navRight.Controls.Add(lblAvatar);
        _navBar.Controls.Add(navRight);

        Controls.Add(_tabContent);
        Controls.Add(_navBar);
        Controls.Add(_menuStrip);
        Controls.Add(_statusStrip);

        // Theme Frosty/Steam-style nhưng vẫn là MainForm MDI chuẩn WinForms.
        FrostyTheme.Apply(this);

        // Nền vùng tab gradient sâu dần xuống dưới (phong cách Steam library/store).

        FrostyTheme.ApplyMenuStrip(_menuStrip);
        FrostyTheme.ApplyStatusStrip(_statusStrip);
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

    private void BuildMenuByRole()
    {
        _menuStrip.Items.Clear();

        // Menu Hệ thống — chung
        var menuSystem = new ToolStripMenuItem("Hệ thống");

        var menuChangePassword = new ToolStripMenuItem("Đổi mật khẩu")
        {
            ShortcutKeys = Keys.Control | Keys.P
        };
        menuChangePassword.Click += MenuChangePassword_Click;
        menuSystem.DropDownItems.Add(menuChangePassword);

        menuSystem.DropDownItems.Add(new ToolStripSeparator());

        var menuLogout = new ToolStripMenuItem("Đăng xuất")
        {
            ShortcutKeys = Keys.Control | Keys.Q
        };
        menuLogout.Click += MenuLogout_Click;
        menuSystem.DropDownItems.Add(menuLogout);

        menuSystem.DropDownItems.Add(new ToolStripSeparator());

        var menuExit = new ToolStripMenuItem("Thoát")
        {
            ShortcutKeys = Keys.Alt | Keys.F4
        };
        menuExit.Click += (s, e) => Close();
        menuSystem.DropDownItems.Add(menuExit);

        _menuStrip.Items.Add(menuSystem);

        // Menu theo role
        if (_currentUser.IsAdmin)
        {
            BuildAdminMenu();
        }
        else if (_currentUser.IsPublisher)
        {
            BuildPublisherMenu();
        }
        else if (_currentUser.IsPlayer)
        {
            BuildPlayerMenu();
        }
    }

    private void BuildAdminMenu()
    {
        var menuAdmin = new ToolStripMenuItem("Quản trị");

        var menuUser = new ToolStripMenuItem("Quản lý người dùng");
        menuUser.Click += (s, e) => OpenMdiChild<UserManagementForm>();
        menuAdmin.DropDownItems.Add(menuUser);

        var menuCategory = new ToolStripMenuItem("Quản lý thể loại");
        menuCategory.Click += (s, e) => OpenMdiChild<CategoryForm>();
        menuAdmin.DropDownItems.Add(menuCategory);

        var menuApproveGame = new ToolStripMenuItem("Duyệt game");
        menuApproveGame.Click += (s, e) => OpenMdiChild<ApprovalForm>();
        menuAdmin.DropDownItems.Add(menuApproveGame);

        var menuApproveTopUp = new ToolStripMenuItem("Duyệt nạp tiền");
        menuApproveTopUp.Click += (s, e) => OpenMdiChild<TopUpApprovalForm>();
        menuAdmin.DropDownItems.Add(menuApproveTopUp);

        var menuLog = new ToolStripMenuItem("Xem log hệ thống");
        menuLog.Click += (s, e) => OpenMdiChild<LogViewerForm>();
        menuAdmin.DropDownItems.Add(menuLog);

        var menuSupportAdmin = new ToolStripMenuItem("Hỗ trợ người dùng");
        menuSupportAdmin.Click += (s, e) => OpenMdiChild<SupportForm>();
        menuAdmin.DropDownItems.Add(menuSupportAdmin);

        var menuNotification = new ToolStripMenuItem("Lịch sử Email");
        menuNotification.Click += (s, e) => OpenMdiChild<NotificationForm>();
        menuAdmin.DropDownItems.Add(menuNotification);

        var menuConfig = new ToolStripMenuItem("Cấu hình hệ thống");
        menuConfig.Click += (s, e) => OpenMdiChild<SystemConfigForm>();
        menuAdmin.DropDownItems.Add(menuConfig);
        _menuStrip.Items.Add(menuAdmin);

        var menuShared = new ToolStripMenuItem("Báo cáo");
        var menuDashboard = new ToolStripMenuItem("Dashboard");
        menuDashboard.Click += (s, e) => OpenMdiChild<DashboardForm>();
        menuShared.DropDownItems.Add(menuDashboard);

        var menuRevenue = new ToolStripMenuItem("Báo cáo doanh thu");
        menuRevenue.Click += (s, e) => OpenMdiChild<ReportForm>();
        menuShared.DropDownItems.Add(menuRevenue);

        _menuStrip.Items.Add(menuShared);
    }

    private void BuildPublisherMenu()
    {
        var menuPublisher = new ToolStripMenuItem("Nhà phát hành");

        var menuGameManage = new ToolStripMenuItem("Quản lý game");
        menuGameManage.Click += (s, e) => OpenMdiChild<GameManagementForm>();
        menuPublisher.DropDownItems.Add(menuGameManage);

        var menuBuild = new ToolStripMenuItem("Bản phát hành (Build)");
        menuBuild.Click += (s, e) => OpenMdiChild<BuildForm>();
        menuPublisher.DropDownItems.Add(menuBuild);

        var menuPricing = new ToolStripMenuItem("Cấu hình giá");
        menuPricing.Click += (s, e) => OpenMdiChild<PricingForm>();
        menuPublisher.DropDownItems.Add(menuPricing);

        var menuKeyGen = new ToolStripMenuItem("Sinh key");
        menuKeyGen.Click += (s, e) => OpenMdiChild<KeyGeneratorForm>();
        menuPublisher.DropDownItems.Add(menuKeyGen);

        var menuStorePage = new ToolStripMenuItem("Trang game");
        menuStorePage.Click += (s, e) => OpenMdiChild<StorePageForm>();
        menuPublisher.DropDownItems.Add(menuStorePage);
        var menuAchievement = new ToolStripMenuItem("Thành tích");
        menuAchievement.Click += (s, e) => OpenMdiChild<AchievementForm>();
        menuPublisher.DropDownItems.Add(menuAchievement);
        var menuMarketing = new ToolStripMenuItem("Thanh toán Marketing");
        menuMarketing.Click += (s, e) => OpenMdiChild<MarketingPaymentForm>();
        menuPublisher.DropDownItems.Add(menuMarketing);
        var menuPlayerMap = new ToolStripMenuItem("Bản đồ người chơi");
        menuPlayerMap.Click += (s, e) => OpenMdiChild<MapForm>();
        menuPublisher.DropDownItems.Add(menuPlayerMap);
        _menuStrip.Items.Add(menuPublisher);

        var menuShared = new ToolStripMenuItem("Báo cáo");
        var menuDashboard = new ToolStripMenuItem("Dashboard");
        menuDashboard.Click += (s, e) => OpenMdiChild<DashboardForm>();
        menuShared.DropDownItems.Add(menuDashboard);
        var menuPublisherReport = new ToolStripMenuItem("Báo cáo doanh thu");
        menuPublisherReport.Click += (s, e) => OpenMdiChild<PublisherReportForm>();
        menuShared.DropDownItems.Add(menuPublisherReport);
        _menuStrip.Items.Add(menuShared);
    }

    private void BuildPlayerMenu()
    {
        var menuPlayer = new ToolStripMenuItem("Người chơi");

        var menuStorefront = new ToolStripMenuItem("Trang chủ cửa hàng")
        {
            ShortcutKeys = Keys.Control | Keys.Shift | Keys.H
        };
        menuStorefront.Click += (s, e) => OpenMdiChild<StorefrontForm>();
        menuPlayer.DropDownItems.Add(menuStorefront);

        var menuStore = new ToolStripMenuItem("Cửa hàng game")
        {
            ShortcutKeys = Keys.Control | Keys.S
        };
        menuStore.Click += (s, e) => OpenMdiChild<StoreForm>();
        menuPlayer.DropDownItems.Add(menuStore);

        var menuSearch = new ToolStripMenuItem("Tìm kiếm game")
        {
            ShortcutKeys = Keys.Control | Keys.Shift | Keys.F
        };
        menuSearch.Click += (s, e) => OpenMdiChild<SearchForm>();
        menuPlayer.DropDownItems.Add(menuSearch);

        var menuCart = new ToolStripMenuItem("Giỏ hàng")
        {
            ShortcutKeys = Keys.Control | Keys.Shift | Keys.C
        };
        menuCart.Click += (s, e) => OpenMdiChild<CartForm>();
        menuPlayer.DropDownItems.Add(menuCart);

        var menuNotifications = new ToolStripMenuItem("Thông báo của tôi");
        menuNotifications.Click += (s, e) => OpenMdiChild<MyNotificationsForm>();
        menuPlayer.DropDownItems.Add(menuNotifications);

        var menuWishlist = new ToolStripMenuItem("Wishlist của tôi");
        menuWishlist.Click += (s, e) => OpenMdiChild<WishlistForm>();
        menuPlayer.DropDownItems.Add(menuWishlist);

        var menuLibrary = new ToolStripMenuItem("Thư viện game")
        {
            ShortcutKeys = Keys.Control | Keys.L
        };
        menuLibrary.Click += (s, e) => OpenMdiChild<LibraryForm>();
        menuPlayer.DropDownItems.Add(menuLibrary);

        var menuWallet = new ToolStripMenuItem("Ví của tôi")
        {
            ShortcutKeys = Keys.Control | Keys.W
        };
        menuWallet.Click += (s, e) => OpenMdiChild<WalletForm>();
        menuPlayer.DropDownItems.Add(menuWallet);

        var menuOrders = new ToolStripMenuItem("Lịch sử đơn hàng");
        menuOrders.Click += (s, e) => OpenMdiChild<OrderHistoryForm>();
        menuPlayer.DropDownItems.Add(menuOrders);

        var menuProfile = new ToolStripMenuItem("Hồ sơ cá nhân");
        menuProfile.Click += (s, e) => OpenMdiChild<ProfileForm>();
        menuPlayer.DropDownItems.Add(menuProfile);

        var menuAchievements = new ToolStripMenuItem("Thành tích của tôi");
        menuAchievements.Click += (s, e) => OpenMdiChild<PlayerAchievementForm>();
        menuPlayer.DropDownItems.Add(menuAchievements);

        var menuMap = new ToolStripMenuItem("Bản đồ cộng đồng");
        menuMap.Click += (s, e) => OpenMdiChild<MapForm>();
        menuPlayer.DropDownItems.Add(menuMap);
        _menuStrip.Items.Add(menuPlayer);

        var menuChat = new ToolStripMenuItem("Trợ giúp");
        var menuSupport = new ToolStripMenuItem("Trung tâm hỗ trợ");
        menuSupport.Click += (s, e) => OpenMdiChild<SupportForm>();
        menuChat.DropDownItems.Add(menuSupport);

        var menuChatbot = new ToolStripMenuItem("Trợ lý ảo");
        menuChatbot.Click += (s, e) => OpenMdiChild<ChatForm>();
        menuChat.DropDownItems.Add(menuChatbot);

        var menuAiSpecs = new ToolStripMenuItem("AI Check cấu hình PC");
        menuAiSpecs.Click += (s, e) => OpenMdiChild<AiSpecsForm>();
        menuChat.DropDownItems.Add(menuAiSpecs);
        _menuStrip.Items.Add(menuChat);
        SuppressMenuDropdownsWhenCapturing(_menuStrip.Items);
    }

    /// <summary>Dựng thanh điều hướng kiểu Steam theo vai trò (MenuStrip vẫn giữ nguyên bên trên).</summary>
    private void BuildNavButtons()
    {
        _navButtons.Clear();

        void AddNav(string text, Type formType, Action open)
        {
            // FINAL mục B1: tab kiểu PipeWeb — chữ hoa nhẹ, gạch chân xanh khi chọn (NavButton tự vẽ).
            // Bề rộng đo tường minh + AutoSize=false (UserPaint làm hỏng phép đo AutoSize của Button).
            var navTextW = TextRenderer.MeasureText(text, FrostyTheme.HeaderFont, new Size(int.MaxValue, 0), TextFormatFlags.NoPadding).Width;
            var btn = new NavButton
            {
                Text = text,
                AutoSize = false,
                Width = navTextW + 28,
                Height = 36,
                Padding = new Padding(12, 0, 12, 0),
                Margin = new Padding(0, 4, 4, 0),
                Cursor = Cursors.Hand,
                TabStop = false,
                ForeColor = FrostyTheme.TextMuted,
                BackColor = Color.Transparent,
                Font = FrostyTheme.HeaderFont
            };
            btn.Click += (s, e) => { open(); try { _tabContent.Focus(); } catch { } };
            _navFlow.Controls.Add(btn);
            _navButtons.Add((formType, btn));
        }

        if (_currentUser.IsAdmin)
        {
            AddNav("TỔNG QUAN", typeof(DashboardForm), () => OpenMdiChild<DashboardForm>());
            AddNav("DUYỆT GAME", typeof(ApprovalForm), () => OpenMdiChild<ApprovalForm>());
            AddNav("NGƯỜI DÙNG", typeof(UserManagementForm), () => OpenMdiChild<UserManagementForm>());
            AddNav("BÁO CÁO", typeof(ReportForm), () => OpenMdiChild<ReportForm>());
            AddNav("HỖ TRỢ", typeof(SupportForm), () => OpenMdiChild<SupportForm>());
        }
        else if (_currentUser.IsPublisher)
        {
            AddNav("GAME CỦA TÔI", typeof(GameManagementForm), () => OpenMdiChild<GameManagementForm>());
            AddNav("THỐNG KÊ", typeof(DashboardForm), () => OpenMdiChild<DashboardForm>());
            AddNav("BÁO CÁO", typeof(PublisherReportForm), () => OpenMdiChild<PublisherReportForm>());
            AddNav("HỖ TRỢ", typeof(SupportForm), () => OpenMdiChild<SupportForm>());
        }
        else
        {
            AddNav("CỬA HÀNG", typeof(StorefrontForm), () => OpenMdiChild<StorefrontForm>());
            AddNav("LIBRARY", typeof(LibraryForm), () => OpenMdiChild<LibraryForm>());
            AddNav("CỘNG ĐỒNG", typeof(MapForm), () => OpenMdiChild<MapForm>());
            AddNav("HỖ TRỢ", typeof(SupportForm), () => OpenMdiChild<SupportForm>());
            AddNav("THÔNG TIN", typeof(InfoForm), () => OpenInfoPage());
        }

        UpdateNavActive();
    }

    private void UpdateNavActive()
    {
        // Trang chi tiết game và trang Khám phá (Explore) thuộc nhóm Cửa hàng.
        var effectiveType = _currentFormType == typeof(GameDetailForm) || _currentFormType == typeof(ExploreForm)
            ? typeof(StorefrontForm)
            : _currentFormType;

        foreach (var (formType, btn) in _navButtons)
        {
            var active = formType == effectiveType;
            // FINAL mục B1: gạch chân xanh khi chọn (NavButton), không còn nền đặc.
            if (btn is NavButton navBtn) navBtn.IsActiveNav = active;
            btn.ForeColor = active ? Color.White : FrostyTheme.TextMuted;
            // Font giữ nguyên cho cả tab chọn/chưa chọn (T13) — tránh nhảy cỡ chữ khi chuyển trang.
            // T14 mục 4: tab đang chọn không được giữ focus (tránh viền focus rectangle).
            if (active && btn.Focused) { try { _tabContent.Focus(); } catch { } }
        }
    }

    private async Task LoadWalletBalanceAsync()
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var walletService = scope.ServiceProvider.GetRequiredService<IWalletService>();
            var wallet = await walletService.GetMyWalletAsync();
            if (!IsDisposed)
            {
                var walletText = $"Ví: {wallet.Balance:N0}đ";
                _lblWallet.Text = walletText;
                if (_btnNavWallet is not null) _btnNavWallet.Text = walletText;
            }
        }
        catch
        {
            // Chưa đọc được ví (chưa seed/chưa đăng nhập) thì bỏ qua, không làm crash MainForm.
        }
    }

    private void MenuChangePassword_Click(object? sender, EventArgs e)
    {
        // Tạo scope riêng → dispose cùng form, tránh root container giữ tham chiếu
        using var scope = _serviceProvider.CreateScope();
        var changePassForm = scope.ServiceProvider.GetRequiredService<ChangePasswordForm>();
        changePassForm.ShowDialog(this);
    }

    /// <summary>
    /// Mở form chức năng thành trang lớn duy nhất đầy vùng làm việc:
    /// đóng form đang hiển thị và thay bằng form mới (không thanh tab, không cửa sổ con nhỏ).
    /// Giữ tên OpenMdiChild để không phải sửa mọi điểm gọi menu.
    /// </summary>
    private void OpenMdiChild<TForm>() where TForm : Form
    {
        if (_currentFormType == typeof(TForm) && _currentForm is not null) return;

        CloseCurrentForm();

        // Tạo scope riêng cho form → dispose scope khi đóng form (tránh root container track Transient IDisposable)
        var scope = _serviceProvider.CreateScope();
        Form form;
        try
        {
            form = scope.ServiceProvider.GetRequiredService<TForm>();
        }
        catch
        {
            scope.Dispose();
            throw;
        }

        EmbedForm(form, typeof(TForm), scope);
    }

    /// <summary>Mở trang chi tiết game dạng trang lớn (thay thế form hiện tại) — dùng từ thẻ game/kết quả tìm kiếm.</summary>
    public void OpenGameDetailPage(int gameId)
    {
        CloseCurrentForm();

        var scope = _serviceProvider.CreateScope();
        Form form;
        try
        {
            form = ActivatorUtilities.CreateInstance<GameDetailForm>(_serviceProvider, gameId);
        }
        catch
        {
            scope.Dispose();
            throw;
        }

        EmbedForm(form, typeof(GameDetailForm), scope);
    }

    /// <summary>Mở trang Tìm kiếm kèm từ khóa (T9 Bước 4: Enter ở ô tìm Trang chủ).</summary>
    public void OpenSearchPage(string keyword)
    {
        CloseCurrentForm();

        var scope = _serviceProvider.CreateScope();
        SearchForm form;
        try
        {
            form = ActivatorUtilities.CreateInstance<SearchForm>(scope.ServiceProvider, keyword);
        }
        catch
        {
            scope.Dispose();
            throw;
        }

        EmbedForm(form, typeof(SearchForm), scope);
    }

    /// <summary>Mở trang Ví dạng trang lớn — dùng từ khung Tổng ước tính khi thiếu số dư (T7 Bước 1).</summary>
    public void OpenWalletPage()
    {
        OpenMdiChild<WalletForm>();
    }

    /// <summary>Mở trang Giỏ hàng dạng trang lớn (không qua MenuStrip — dùng cho chụp ngầm).</summary>
    public void OpenCartPage()
    {
        OpenMdiChild<CartForm>();
    }

    /// <summary>Mở trang Hồ sơ dạng trang lớn (không qua MenuStrip — dùng cho chụp ngầm).</summary>
    public void OpenProfilePage()
    {
        OpenMdiChild<ProfileForm>();
    }

    /// <summary>Mở Trang chủ cửa hàng dạng trang lớn — dùng từ trạng thái trống của Wishlist/Giỏ hàng.</summary>
    public void OpenStorefrontPage()
    {
        OpenMdiChild<StorefrontForm>();
    }

    /// <summary>Mở trang Khám phá (bộ lọc + lưới thẻ) dạng trang lớn — từ ô tìm/thể loại/ưu đãi ở Trang chủ.</summary>
    public void OpenExplorePage(string? keyword, string? genre, string? mode)
    {
        if (_currentFormType == typeof(ExploreForm) && _currentForm is not null) return;
        CloseCurrentForm();

        var scope = _serviceProvider.CreateScope();
        ExploreForm form;
        try
        {
            form = ActivatorUtilities.CreateInstance<ExploreForm>(scope.ServiceProvider, keyword, genre, mode);
        }
        catch
        {
            scope.Dispose();
            throw;
        }

        EmbedForm(form, typeof(ExploreForm), scope);
    }

    /// <summary>Mở trang Yêu thích dạng trang lớn — dùng từ nút Yêu thích (n) trên thanh phụ Trang chủ.</summary>
    public void OpenWishlistPage()
    {
        OpenMdiChild<WishlistForm>();
    }

    /// <summary>Mở trang Thông tin dạng trang lớn.</summary>
    public void OpenInfoPage()
    {
        CloseCurrentForm();
        var scope = _serviceProvider.CreateScope();
        var form = ActivatorUtilities.CreateInstance<InfoForm>(scope.ServiceProvider);
        EmbedForm(form, typeof(InfoForm), scope);
    }

    /// <summary>Mở Trợ lý ảo (ChatForm) dạng trang lớn — dùng từ nút Pipe AI nổi (Đợt C).</summary>
    public void OpenChatPage()
    {
        OpenMdiChild<ChatForm>();
    }

    /// <summary>Mở Trung tâm Hỗ trợ dạng trang lớn — dùng từ form Thông tin.</summary>
    public void OpenSupportPage()
    {
        OpenMdiChild<SupportForm>();
    }

    private void EmbedForm(Form form, Type formType, IServiceScope scope)
    {
        form.TopLevel = false;
        form.FormBorderStyle = FormBorderStyle.None;
        // T13 kiểm chứng chụp: form con còn WindowState=Maximized (vd StorefrontForm) sẽ không
        // dock-fill vào _tabContent khi mở lần đầu trong ctor — ép Normal để Dock=Fill có tác dụng.
        form.WindowState = FormWindowState.Normal;
        form.Dock = DockStyle.Fill;

        // Đồng bộ theme cho mọi form hiển thị dạng trang lớn (kể cả form tự dựng không kế thừa BaseCrudForm).
        FrostyTheme.ApplyAll(form);

        _currentForm = form;
        _currentScope = scope;
        _currentFormType = formType;
        _tabContent.Controls.Add(form);
        form.Show();
        UpdateNavActive();
    }

    private void CloseCurrentForm()
    {
        if (_currentForm is null) return;

        _tabContent.Controls.Remove(_currentForm);
        try { _currentForm.Close(); } catch { /* form nhúng đóng lỗi không được làm crash luồng chính */ }
        _currentForm.Dispose();
        _currentScope?.Dispose();

        _currentForm = null;
        _currentScope = null;
        _currentFormType = null;
    }

    private void MenuLogout_Click(object? sender, EventArgs e)
    {
        var confirm = MessageBox.Show(
            "Bạn có chắc chắn muốn đăng xuất?",
            "Đăng xuất",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);

        if (confirm != DialogResult.Yes) return;

        CloseCurrentForm();

        LogoutRequested = true;
        _currentUser.Clear();
        Close();
    }
}
