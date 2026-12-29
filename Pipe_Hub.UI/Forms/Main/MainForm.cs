using Microsoft.Extensions.DependencyInjection;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.BLL.Security;
using Pipe_Hub.UI.Forms.Auth;
using Pipe_Hub.UI.Forms.Player;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Main;

// MainForm.Commands.cs  — menu, phím tắt và tab theo vai trò.
// MainForm.Navigation.cs — bố cục thanh điều hướng và trạng thái tab.
// MainForm.Pages.cs      — mở trang, truyền tham số và quay lại.
public partial class MainForm : Form
{
    private readonly CurrentUserContext _currentUser;
    private readonly IServiceProvider _serviceProvider;

    private MenuStrip _menuStrip = null!;
    private StatusStrip _statusStrip = null!;
    private ToolStripStatusLabel _lblStatus = null!;
    private ToolStripStatusLabel _lblRole = null!;
    private ToolStripStatusLabel _lblWallet = null!;
    private DesktopWorkspace _workspace = null!;
    public bool LogoutRequested { get; private set; }

    public MainForm(CurrentUserContext currentUser, IServiceProvider serviceProvider)
    {
        _currentUser = currentUser;
        _serviceProvider = serviceProvider;

        InitializeComponents();
        BuildCommands();
        var maintenance = new System.Windows.Forms.Timer { Interval = 60000 };
        Shown += async (_, _) => { maintenance.Start(); await RunMaintenanceAsync(); };
        maintenance.Tick += async (_, _) => await RunMaintenanceAsync();
        Disposed += (_, _) => maintenance.Dispose();
        _menuStrip.BackColor = UseStoreNavigation ? FrostyTheme.StoreNav : FrostyTheme.Page;
        _ = LoadWalletBalanceAsync();

        try { OpenRoleHome(); }
        catch (Exception ex) { Serilog.Log.Error(ex, "Không mở được trang mặc định"); }

        OpenCapturePage();
    }

    private void OpenCapturePage()
    {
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
                    case "market" when _currentUser.HasPlayerAccess: OpenMdiChild<MarketForm>(); break;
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

        _statusStrip.Items.AddRange(new ToolStripItem[] { _lblStatus, _lblRole });

        InitializeNavigation();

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
            _statusStrip.Items.Add(downloads);
            _workspace.Session.Downloads.Changed += _ =>
            {
                var jobs = _workspace.Session.Downloads.Jobs;
                var active = jobs.FirstOrDefault(j => j.Busy);
                downloads.Text = active != null ? $"↓  {active.Status}   {active.Percent}%   ·   {jobs.Count(j => j.Busy)} game" :
                    jobs.Any(j => j.Phase == DownloadPhase.Failed) ? "↓  Tải xuống   ·   Có lỗi" :
                    jobs.Any(j => j.Phase == DownloadPhase.Paused) ? "↓  Tải xuống   ·   Đã tạm dừng" : "↓  Tải xuống";
            };
        }
        _statusStrip.Items.Add(_lblWallet);

        var host = new Panel { Dock = DockStyle.Fill, BackColor = FrostyTheme.Panel };
        host.Controls.Add(_workspace);
        Controls.Add(host);
        Controls.Add(_menuStrip);
        Controls.Add(_statusStrip);

        FrostyTheme.Apply(this);

        FrostyTheme.ApplyMenuStrip(_menuStrip);
        FrostyTheme.ApplyStatusStrip(_statusStrip);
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

    private void ChangePassword()
    {
        // Tạo scope riêng → dispose cùng form, tránh root container giữ tham chiếu
        using var scope = _serviceProvider.CreateScope();
        var changePassForm = scope.ServiceProvider.GetRequiredService<ChangePasswordForm>();
        changePassForm.ShowDialog(this);
    }

    private void Logout()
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
