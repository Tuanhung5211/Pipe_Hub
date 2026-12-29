using Pipe_Hub.UI.Forms.Player;
using Pipe_Hub.UI.Forms.Shared;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Main;

public partial class MainForm
{
    private Action? _layoutNav;
    private readonly List<Button> _historyButtons = [];
    private Panel _navBar = null!;
    private FlowLayoutPanel _navFlow = null!;
    private Button _btnNavWallet = null!;
    private readonly List<(Type FormType, Button Button)> _navButtons = new();

    private bool UseStoreNavigation => _currentUser.HasPlayerAccess || _currentUser.IsAdmin;

    private void InitializeNavigation()
    {
        // Thanh điều hướng kiểu Steam ngay dưới MenuStrip: tab lớn bên trái,
        // ví + chuông thông báo + tên người dùng bên phải. MenuStrip vẫn giữ nguyên
        // để điều hướng đầy đủ theo vai trò (yêu cầu đồ án).
        _navBar = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = FrostyTheme.Page };
        if (UseStoreNavigation)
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

        if (_currentUser.HasPlayerAccess) AddHistoryButtons();
        var (logoIcon, logoText) = AddLogo();
        var (account, bell, username, avatar) = AddAccountControls();
        if (UseStoreNavigation) ConfigureNavigationLayout(logoIcon, logoText, account, bell, username, avatar);
    }

    private (Label Icon, Label Text) AddLogo()
    {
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
        if (UseStoreNavigation)
        {
            _navFlow.BackColor = FrostyTheme.StoreNav;
            _navFlow.Padding = Padding.Empty;
            lblLogoDot.AutoSize = false;
            lblLogoDot.Text = string.Empty;
            lblLogoDot.Paint += DrawPipeLogo;
            lblLogo.Text = "P I P E  H U B";
        }
        _navFlow.Controls.Add(lblLogoDot);
        _navFlow.Controls.Add(lblLogo);

        return (lblLogoDot, lblLogo);
    }

    private void AddHistoryButtons()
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

    private (FlowLayoutPanel Account, Button Bell, Label User, Label Avatar) AddAccountControls()
    {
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
            BackColor = FrostyTheme.DiscountBg,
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
        return (navRight, btnBell, lblNavUser, lblAvatar);
    }

    private void ConfigureNavigationLayout(Label lblLogoDot, Label lblLogo, FlowLayoutPanel navRight,
        Button btnBell, Label lblNavUser, Label lblAvatar)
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
            var compact = _navBar.Width - inset * 2 < Px(_currentUser.HasPublisherAccess ? 1230 : 1060);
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

    private void AddTab<TForm>(string text) where TForm : Form
    {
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
            BackColor = UseStoreNavigation ? FrostyTheme.StoreNav : Color.Transparent,
            Font = FrostyTheme.HeaderFont
        };
        btn.Click += (_, _) => OpenMdiChild<TForm>();
        _navFlow.Controls.Add(btn);
        _navButtons.Add((typeof(TForm), btn));
    }

    private void AddTabSeparator()
    {
        _navFlow.Controls.Add(new Label
        {
            Text = "│", AutoSize = true, Margin = new Padding(8, 8, 8, 0),
            ForeColor = FrostyTheme.TextMuted, Font = FrostyTheme.HeaderFont
        });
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
            btn.ForeColor = UseStoreNavigation
                ? (active ? FrostyTheme.NavUnderline : FrostyTheme.StoreNavText)
                : (active ? Color.White : FrostyTheme.TextMuted);
            // Font giữ nguyên cho cả tab chọn/chưa chọn (T13) — tránh nhảy cỡ chữ khi chuyển trang.
            // T14 mục 4: tab đang chọn không được giữ focus (tránh viền focus rectangle).
            if (active && btn.Focused) _workspace.SelectNextControl(_navBar, true, true, true, true);
        }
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
}
