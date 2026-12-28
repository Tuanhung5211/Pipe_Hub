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
    private DesktopWorkspace _workspace = null!;
    private Action? _layoutNav;
    private readonly List<Button> _historyButtons = [];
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
        var maintenance = new System.Windows.Forms.Timer { Interval = 60000 };
        Shown += async (_, _) => { maintenance.Start(); await RunMaintenanceAsync(); };
        maintenance.Tick += async (_, _) => await RunMaintenanceAsync();
        Disposed += (_, _) => maintenance.Dispose();
        // MenuStrip chìm vào nền thanh tiêu đề #171a21 (T13 mục 1) — không ghi đè về PanelSoft như trước.
        _menuStrip.BackColor = _currentUser.HasPlayerAccess || _currentUser.IsAdmin || _currentUser.HasPublisherAccess ? FrostyTheme.StoreNav : FrostyTheme.Page;
        _ = LoadWalletBalanceAsync();

        // Mở tab mặc định theo vai trò để màn hình chính không trống.
        try
        {
            if (_currentUser.IsAdmin) OpenMdiChild<ReportForm>();
            else if (_currentUser.IsPlayer || _currentUser.CanPublish) OpenMdiChild<StorefrontForm>();
            else if (_currentUser.HasPublisherAccess) OpenMdiChild<GameManagementForm>();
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
            catch (Exception ex)
            {
                // Mở trang đích chụp lỗi không được chặn đăng nhập.
                Serilog.Log.Error(ex, "Không mở được trang chụp ngầm");
            }
        }
    }

    private bool _checking;
    private async Task RunMaintenanceAsync()
    {
        if (_checking || IsDisposed || Disposing) return;
        _checking = true;
        try
        {
            await _serviceProvider.GetRequiredService<IBuildService>().ReleaseDueAsync();
            if (IsDisposed || Disposing || !_currentUser.HasPlayerAccess) return;
            await _workspace.Session.Downloads.CheckUpdatesAsync(
                _serviceProvider.GetRequiredService<ILibraryService>(),
                _serviceProvider.GetRequiredService<IGamePackageService>());
        }
        catch (Exception ex) { Serilog.Log.Warning(ex, "Không thể kiểm tra bản phát hành mới"); }
        finally { _checking = false; }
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

        // Thanh điều hướng kiểu Steam ngay dưới MenuStrip: tab lớn bên trái,
        // ví + chuông thông báo + tên người dùng bên phải. MenuStrip vẫn giữ nguyên
        // để điều hướng đầy đủ theo vai trò (yêu cầu đồ án).
        _navBar = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = FrostyTheme.Page };
        if (_currentUser.HasPlayerAccess || _currentUser.IsAdmin || _currentUser.HasPublisherAccess)
            _navBar.BackColor = FrostyTheme.StoreNav;
        else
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
            Font = FrostyTheme.StoreLogoFont,
            BackColor = Color.Transparent
        };
        var lblLogo = new Label
        {
            Text = "PIPE HUB",
            AutoSize = true,
            Margin = new Padding(0, 10, 16, 0),
            ForeColor = Color.White,
            Font = FrostyTheme.StoreLogoFont,
            BackColor = Color.Transparent
        };
        if (_currentUser.HasPlayerAccess || _currentUser.IsAdmin || _currentUser.HasPublisherAccess)
        {
            _navFlow.BackColor = FrostyTheme.StoreNav;
            _navFlow.Padding = Padding.Empty;
            lblLogoDot.AutoSize = false;
            lblLogoDot.Text = string.Empty;
            lblLogoDot.Paint += DrawPipeLogo;
            lblLogo.Text = "P I P E  H U B";
        }
        if (_currentUser.HasPlayerAccess)
        {
            foreach (bool back in new[] { true, false })
            {
                var button = new Button
                {
                    Text = back ? "\uE72B" : "\uE72A", Font = FrostyTheme.StoreText(DeviceDpi).Glyph,
                    AccessibleName = back ? "Quay lại (Alt + ←)" : "Đi tới (Alt + →)",
                    BackColor = FrostyTheme.StoreNav, ForeColor = FrostyTheme.Text, FlatStyle = FlatStyle.Flat,
                    Cursor = Cursors.Hand, TabStop = false, Enabled = false, Margin = Padding.Empty
                };
                button.FlatAppearance.BorderSize = 0;
                button.FlatAppearance.MouseOverBackColor = FrostyTheme.StoreTab;
                button.Click += (_, _) => { if (back) _workspace.Back(); else _workspace.Forward(); };
                _historyButtons.Add(button);
                _navFlow.Controls.Add(button);
            }
        }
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
            Visible = _currentUser.HasPlayerAccess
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
        if (_currentUser.HasPlayerAccess)
        {
            lblAvatar.Cursor = lblNavUser.Cursor = Cursors.Hand;
            lblNavUser.Click += (_, _) => OpenProfilePage();
            lblAvatar.Click += (_, _) => OpenProfilePage();
        }
        _navBar.Controls.Add(navRight);
        if (_currentUser.HasPlayerAccess || _currentUser.IsAdmin || _currentUser.HasPublisherAccess)
        {
            navRight.BackColor = FrostyTheme.StoreNav;
            lblNavUser.AutoSize = false;
            lblNavUser.AutoEllipsis = true;
            lblNavUser.TextAlign = ContentAlignment.MiddleLeft;
            lblAvatar.Paint += (_, e) => ControlPaint.DrawBorder(e.Graphics, lblAvatar.ClientRectangle,
                FrostyTheme.Border, ButtonBorderStyle.Solid);
            btnBell.Text = "\uEA8F";
            btnBell.AccessibleName = "Thông báo";
            _btnNavWallet.BackColor = FrostyTheme.DiscountBg;
            _btnNavWallet.ForeColor = FrostyTheme.StoreWhite;

            void LayoutNav()
            {
                int Px(int value) => FrostyTheme.StorePixels(value, DeviceDpi);
                var fonts = FrostyTheme.StoreText(DeviceDpi);
                lblLogo.Font = fonts.Logo;
                lblNavUser.Font = fonts.Caption;
                lblAvatar.Font = fonts.Nav;
                btnBell.Font = fonts.Glyph;
                _btnNavWallet.Font = fonts.SmallBold;
                _navBar.Height = Px(40);
                int inset = !_currentUser.HasPlayerAccess ? Math.Max(Px(22), (_navBar.Width - WorkspaceStyle.AdminWidth) / 2)
                    : _workspace?.ActivePage == typeof(GameDetailForm) ? Math.Max(Px(24), (_navBar.Width - GameDetailForm.MaxProductWidth) / 2)
                    : FrostyTheme.StoreInset(_navBar.Width, DeviceDpi);
                var compact = _navBar.Width - inset * 2 < Px(1060);
                _navBar.Padding = new Padding(inset, 0, inset, 0);
                var menuPadding = new Padding(inset, 0, 0, 0);
                if (_menuStrip.Padding != menuPadding) _menuStrip.Padding = menuPadding;
                var h = _navBar.ClientSize.Height;
                foreach (var button in _historyButtons)
                {
                    button.Font = fonts.Glyph;
                    button.Size = new Size(Px(compact ? 25 : 32), h);
                }
                Padding Spacing(int height, int right) => new(0, Math.Max(0, (h - height) / 2), right, 0);
                lblLogoDot.Size = new Size(Px(27), Px(27));
                lblLogoDot.Margin = Spacing(lblLogoDot.Height, Px(6));
                lblLogo.Text = compact ? "PIPE HUB" : "P I P E  H U B";
                lblLogo.Margin = Spacing(lblLogo.PreferredHeight, Px(compact ? 4 : 12));
                foreach (var (_, button) in _navButtons)
                {
                    button.Font = compact ? fonts.SmallBold : fonts.Nav;
                    int pad = Px(compact ? 5 : 9);
                    button.Padding = new Padding(pad, 0, pad, 0);
                    button.Margin = Padding.Empty;
                    button.Size = new Size(TextRenderer.MeasureText(button.Text, button.Font, Size.Empty, TextFormatFlags.NoPadding).Width + 2 * pad + Px(4), h);
                }
                navRight.Padding = Padding.Empty;
                _btnNavWallet.Size = new Size(Math.Max(Px(108),
                    TextRenderer.MeasureText(_btnNavWallet.Text, fonts.SmallBold).Width + Px(22)), Px(26));
                _btnNavWallet.Padding = new Padding(Px(4), 0, Px(4), 0);
                _btnNavWallet.Margin = Spacing(_btnNavWallet.Height, 0);
                btnBell.Size = new Size(Px(31), Px(28));
                btnBell.Margin = Spacing(btnBell.Height, Px(4));
                lblAvatar.Size = new Size(Px(26), Px(26));
                lblAvatar.Margin = Spacing(lblAvatar.Height, Px(5));
                lblNavUser.Size = new Size(Math.Min(Px(compact ? 54 : 140),
                    TextRenderer.MeasureText(lblNavUser.Text, lblNavUser.Font).Width), Px(26));
                lblNavUser.Margin = Spacing(lblNavUser.Height, 0);
                navRight.Width = navRight.Controls.Cast<Control>()
                    .Where(c => c != _btnNavWallet || _currentUser.HasPlayerAccess).Sum(c => c.Width + c.Margin.Horizontal);
            }
            _layoutNav = LayoutNav;
            _btnNavWallet.TextChanged += (_, _) => LayoutNav();
            _navBar.SizeChanged += (_, _) => LayoutNav();
            Shown += (_, _) => LayoutNav();
            DpiChanged += (_, _) => LayoutNav();
            LayoutNav();
        }

        _workspace = new DesktopWorkspace(this, _serviceProvider, _navBar);
        _workspace.PageChanged += UpdateNavActive;
        if (_currentUser.HasPlayerAccess)
        {
            var downloads = new ToolStripStatusLabel("↓  Tải xuống")
            {
                IsLink = true, LinkBehavior = LinkBehavior.HoverUnderline, LinkColor = FrostyTheme.Accent,
                ActiveLinkColor = FrostyTheme.StoreWhite, VisitedLinkColor = FrostyTheme.Accent,
                ToolTipText = "Quản lý tải xuống (Ctrl+J)", Margin = new Padding(24, 0, 6, 0)
            };
            downloads.Click += (_, _) => OpenMdiChild<DownloadsForm>();
            _statusStrip.Items.Insert(2, downloads);
            _workspace.Session.Downloads.Changed += _ =>
            {
                var jobs = _workspace.Session.Downloads.Jobs;
                var active = jobs.FirstOrDefault(j => j.Busy);
                downloads.Text = active != null ? $"↓  Đang tải   {active.Percent}%   ·   {jobs.Count(j => j.Busy)} game" :
                    jobs.Any(j => j.Phase == DownloadPhase.Failed) ? "↓  Tải xuống   ·   Có lỗi" :
                    jobs.Any(j => j.Phase == DownloadPhase.Paused) ? "↓  Tải xuống   ·   Đã tạm dừng" : "↓  Tải xuống";
            };
        }
        var host = new Panel { Dock = DockStyle.Fill, BackColor = FrostyTheme.Panel };
        host.Controls.Add(_workspace);
        Controls.Add(host);
        Controls.Add(_menuStrip);
        Controls.Add(_statusStrip);

        FrostyTheme.Apply(this);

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

        // Mọi tài khoản không phải Admin đều có menu Người chơi;
        // Role Publisher có thêm menu Nhà phát hành (được Admin nâng cấp từ Player hoặc tạo mới).
        if (_currentUser.IsAdmin)
        {
            BuildAdminMenu();
        }
        else
        {
            BuildPlayerMenu();
            if (_currentUser.HasPublisherAccess) BuildPublisherMenu();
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
        menuAdmin.DropDownItems.Add("Quản lý game", null, (_, _) => OpenMdiChild<GameManagementForm>());
        menuAdmin.DropDownItems.Add("Duyệt bộ cài", null, (_, _) => OpenMdiChild<PackageApprovalForm>());

        var menuOrders = new ToolStripMenuItem("Quản lý đơn hàng");
        menuOrders.Click += (_, _) => OpenMdiChild<OrderHistoryForm>();
        menuAdmin.DropDownItems.Add(menuOrders);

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

        var menuRevenue = new ToolStripMenuItem("Tổng quan và doanh thu");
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
        _menuStrip.Items.Add(menuPublisher);

        var menuShared = new ToolStripMenuItem("Báo cáo");
        var menuPublisherReport = new ToolStripMenuItem("Tổng quan và doanh thu");
        menuPublisherReport.Click += (s, e) => OpenMdiChild<ReportForm>();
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
        menuSearch.Click += (s, e) => OpenSearchPage(string.Empty);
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
        var menuDownloads = new ToolStripMenuItem("Tải xuống") { ShortcutKeys = Keys.Control | Keys.J };
        menuDownloads.Click += (_, _) => OpenMdiChild<DownloadsForm>();
        menuPlayer.DropDownItems.Add(menuDownloads);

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

    internal static void DrawPipeLogo(object? sender, PaintEventArgs e)
    {
        if (sender is not Control icon) return;
        var g = e.Graphics;
        var state = g.Save();
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.ScaleTransform(icon.Width / 28f, icon.Height / 28f);
        using var ring = new Pen(FrostyTheme.StoreAction, 1.4f);
        using var pipe = new Pen(FrostyTheme.StoreWhite, 2.4f);
        g.DrawEllipse(ring, 1, 1, 26, 26);
        g.DrawLines(pipe, new Point[] { new(8, 19), new(8, 14), new(19, 14), new(19, 9) });
        g.DrawLine(ring, 5, 19, 11, 19);
        g.DrawLine(ring, 16, 9, 22, 9);
        g.Restore(state);
    }

    /// <summary>Dựng thanh điều hướng theo vai trò, giữ MenuStrip bên trên.</summary>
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
                BackColor = _currentUser.HasPlayerAccess || _currentUser.IsAdmin || _currentUser.HasPublisherAccess ? FrostyTheme.StoreNav : Color.Transparent,
                Font = FrostyTheme.HeaderFont
            };
            btn.Click += (_, _) => open();
            _navFlow.Controls.Add(btn);
            _navButtons.Add((formType, btn));
        }

        if (_currentUser.IsAdmin)
        {
            AddNav("TỔNG QUAN", typeof(ReportForm), () => OpenMdiChild<ReportForm>());
            AddNav("QUẢN LÝ GAME", typeof(GameManagementForm), () => OpenMdiChild<GameManagementForm>());
            AddNav("DUYỆT GAME", typeof(ApprovalForm), () => OpenMdiChild<ApprovalForm>());
            AddNav("NGƯỜI DÙNG", typeof(UserManagementForm), () => OpenMdiChild<UserManagementForm>());
            AddNav("ĐƠN HÀNG", typeof(OrderHistoryForm), () => OpenMdiChild<OrderHistoryForm>());
            AddNav("HỖ TRỢ", typeof(SupportForm), () => OpenMdiChild<SupportForm>());
        }
        else
        {
            AddNav("CỬA HÀNG", typeof(StorefrontForm), () => OpenMdiChild<StorefrontForm>());
            AddNav("THƯ VIỆN", typeof(LibraryForm), () => OpenMdiChild<LibraryForm>());
            AddNav("HỒ SƠ", typeof(ProfileForm), OpenProfilePage);
            AddNav("HỖ TRỢ", typeof(SupportForm), () => OpenMdiChild<SupportForm>());
            AddNav("THÔNG TIN", typeof(InfoForm), () => OpenInfoPage());
            if (_currentUser.HasPublisherAccess) AddPublisherNav();
        }

        // Thêm 1 mục "GAME CỦA TÔI" trên nav (tránh chèn ép vùng ví/avatar);
        // đầy đủ chức năng Publisher có trong menu "Nhà phát hành" và thanh công cụ Quản lý game.
        void AddPublisherNav()
        {
            _navFlow.Controls.Add(new Label
            {
                Text = "│",
                AutoSize = true,
                Margin = new Padding(8, 8, 8, 0),
                ForeColor = FrostyTheme.TextMuted,
                Font = FrostyTheme.HeaderFont
            });
            AddNav("GAME CỦA TÔI", typeof(GameManagementForm), () => OpenMdiChild<GameManagementForm>());
        }

        UpdateNavActive();
    }

    private void UpdateNavActive()
    {
        _layoutNav?.Invoke();
        // Trang chi tiết game và trang Khám phá (Explore) thuộc nhóm Cửa hàng.
        var effectiveType = _workspace.ActivePage;
        if (_currentUser.HasPlayerAccess)
        {
            if (effectiveType == typeof(DownloadsForm)) effectiveType = typeof(LibraryForm);
            _historyButtons[0].Enabled = _workspace.CanBack;
            _historyButtons[1].Enabled = _workspace.CanForward;
            if (effectiveType == typeof(GameDetailForm) || effectiveType == typeof(ExploreForm)
                || effectiveType == typeof(StoreCategoryForm) || effectiveType == typeof(SearchForm)
                || effectiveType == typeof(StoreForm) || effectiveType == typeof(WishlistForm) || effectiveType == typeof(CartForm))
                effectiveType = typeof(StorefrontForm);
            else if (effectiveType == typeof(WalletForm) || effectiveType == typeof(OrderHistoryForm)
                || effectiveType == typeof(PlayerAchievementForm) || effectiveType == typeof(MyNotificationsForm))
                effectiveType = typeof(ProfileForm);
        }

        foreach (var (formType, btn) in _navButtons)
        {
            var active = formType == effectiveType;
            // FINAL mục B1: gạch chân xanh khi chọn (NavButton), không còn nền đặc.
            if (btn is NavButton navBtn) navBtn.IsActiveNav = active;
            btn.ForeColor = _currentUser.HasPlayerAccess || _currentUser.IsAdmin || _currentUser.HasPublisherAccess
                ? (active ? FrostyTheme.NavUnderline : FrostyTheme.StoreNavText)
                : (active ? Color.White : FrostyTheme.TextMuted);
            // Font giữ nguyên cho cả tab chọn/chưa chọn (T13) — tránh nhảy cỡ chữ khi chuyển trang.
            // T14 mục 4: tab đang chọn không được giữ focus (tránh viền focus rectangle).
            if (active && btn.Focused) _workspace.SelectNextControl(_navBar, true, true, true, true);
        }
    }

    internal async Task LoadWalletBalanceAsync()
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

    internal void OpenLibraryPage(int gameId) => _workspace.Open(new PageRequest(typeof(LibraryForm), gameId));

    internal void OpenAchievementsPage() => OpenMdiChild<PlayerAchievementForm>();
    internal void OpenSpecsPage() => OpenMdiChild<AiSpecsForm>();
    internal void OpenOrderHistoryPage() => OpenMdiChild<OrderHistoryForm>();

    internal void OpenBuildPage(int gameId)
    {
        if (_currentUser.HasPublisherAccess) _workspace.Open(new PageRequest(typeof(BuildForm), GameId: gameId));
    }

    internal void OpenNotificationTarget(string? entity, int id)
    {
        if (entity == "Order" && _currentUser.HasPlayerAccess)
            _workspace.Open(new PageRequest(typeof(OrderHistoryForm), OrderId: id));
        else if (entity == "GameBuild" && _currentUser.HasPublisherAccess) OpenBuildPage(id);
        else if (entity == "Game" && _currentUser.HasPlayerAccess)
            OpenGameDetailPage(id);
        else if (entity == "Game" && _currentUser.HasPublisherAccess)
            _workspace.Open(new PageRequest(typeof(GameManagementForm), GameId: id));
    }

    internal void OpenRoleHome()
    {
        // Tài khoản nâng cấp vẫn mặc định về Cửa hàng như Player; Publisher thuần về Gian hàng quản lý.
        if (_currentUser.IsAdmin) OpenMdiChild<ReportForm>();
        else if (_currentUser.IsPlayer || _currentUser.CanPublish) OpenStorefrontPage();
        else if (_currentUser.HasPublisherAccess) OpenMdiChild<GameManagementForm>();
        else OpenStorefrontPage();
    }

    private void OpenMdiChild<TForm>() where TForm : Form
    {
        if (_workspace.ActivePage != typeof(TForm))
            _workspace.Open(new PageRequest(typeof(TForm)));
    }

    public void OpenGameDetailPage(int gameId) => _workspace.Open(new PageRequest(typeof(GameDetailForm), gameId));

    internal void OpenCategoryPage(CategoryView view) =>
        _workspace.Open(new PageRequest(typeof(StoreCategoryForm), Category: view));

    internal void OpenSuggestion(int gameId, SearchView search) =>
        _workspace.Open(new PageRequest(typeof(GameDetailForm), gameId, Search: search));

    public void OpenSearchPage(string keyword) => OpenSearchPage(new SearchView(keyword));

    internal void OpenSearchPage(SearchView view) =>
        _workspace.Open(new PageRequest(typeof(SearchForm), Search: view));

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
        if (mode is "bestselling" or "hot" or "paid-hot")
        {
            OpenSearchPage(new SearchView(keyword ?? "", genre, HideFree: mode == "paid-hot")
            {
                Sellers = new SellerFilters(mode != "bestselling")
            });
            return;
        }
        _workspace.Open(new PageRequest(typeof(ExploreForm), Keyword: keyword, Genre: genre, Mode: mode));
    }

    /// <summary>Mở trang Yêu thích dạng trang lớn — dùng từ nút Yêu thích (n) trên thanh phụ Trang chủ.</summary>
    public void OpenWishlistPage()
    {
        OpenMdiChild<WishlistForm>();
    }

    /// <summary>Mở trang Thông tin dạng trang lớn.</summary>
    public void OpenInfoPage() => OpenMdiChild<InfoForm>();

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

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (_currentUser.HasPlayerAccess && _workspace != null)
        {
            if (keyData == (Keys.Alt | Keys.Left)) { _workspace.Back(); return true; }
            if (keyData == (Keys.Alt | Keys.Right)) { _workspace.Forward(); return true; }
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void MenuLogout_Click(object? sender, EventArgs e)
    {
        var confirm = MessageBox.Show(
            "Bạn có chắc chắn muốn đăng xuất?",
            "Đăng xuất",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);

        if (confirm != DialogResult.Yes) return;

        LogoutRequested = true;
        Close();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        _workspace.Session.FinishBeforeClose(this, e, async () =>
        {
            using var scope = _serviceProvider.CreateScope();
            await _workspace.Session.StopAsync(scope.ServiceProvider.GetRequiredService<ILibraryService>());
        }, () => LogoutRequested = false);
    }
}
