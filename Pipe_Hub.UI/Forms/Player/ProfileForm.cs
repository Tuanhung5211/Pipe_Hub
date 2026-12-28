using System.Drawing.Drawing2D;
using System.Globalization;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Forms.Main;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

public class ProfileForm : Form
{
    private readonly IUserService _userService;
    private readonly ILibraryService _libraryService;
    private readonly IAchievementService _achievementService;
    private readonly ImageCache _cache = new(16);
    private readonly DarkScrollPanel _scroll = new()
    {
        Dock = DockStyle.Fill, BackColor = FrostyTheme.DetailBackdrop, Tag = FrostyTheme.StoreStyled
    };
    private readonly BufferedPanel _banner = new() { Dock = DockStyle.Top, BackColor = FrostyTheme.Panel };
    private readonly BufferedPanel _activity = new() { Dock = DockStyle.Fill, BackColor = FrostyTheme.DetailBackdrop };
    private readonly BufferedPanel _summary = new() { Dock = DockStyle.Fill, BackColor = FrostyTheme.PanelSoft };
    private readonly TableLayoutPanel _body = new() { Dock = DockStyle.Top, RowCount = 1, ColumnCount = 2 };
    private readonly FrostyButton _btnEdit = new(secondary: true) { Text = "Sửa hồ sơ", Dock = DockStyle.Top };
    private readonly FrostyButton _btnReload = new() { Text = "Tải lại", Dock = DockStyle.Top };
    private UserDto? _currentUser;
    private Image? _backdrop;
    private int _loadVersion;
    private int Px(int value) => FrostyTheme.StorePixels(value, DeviceDpi);
    private FrostyTheme.StoreFonts Fonts => FrostyTheme.StoreText(DeviceDpi);
    private MainForm? Shell => TopLevelControl as MainForm;
    private bool Player => string.Equals(_currentUser?.RoleName, "Player", StringComparison.OrdinalIgnoreCase);

    public ProfileForm(IUserService userService, ILibraryService libraryService, IAchievementService achievementService)
    {
        _userService = userService;
        _libraryService = libraryService;
        _achievementService = achievementService;
        AutoScaleMode = AutoScaleMode.None;
        Text = "Hồ sơ cá nhân";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(1100, 640);
        MinimumSize = new Size(880, 480);
        Font = FrostyTheme.UiFont;

        _banner.Paint += DrawIdentity;
        _btnEdit.Click += async (_, _) => await OpenEditDialogAsync();
        _btnReload.Click += async (_, _) => await LoadDataAsync();
        var actions = new Panel { Dock = DockStyle.Right, BackColor = Color.Transparent };
        actions.Controls.AddRange([_btnReload, new Panel { Dock = DockStyle.Top, Height = Px(8), BackColor = Color.Transparent }, _btnEdit]);
        _banner.Controls.Add(actions);
        _body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65));
        _body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35));
        _body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _body.Controls.Add(_activity, 0, 0);
        _body.Controls.Add(_summary, 1, 0);
        _scroll.Controls.AddRange([_body, _banner]);
        Controls.Add(_scroll);
        FrostyTheme.ApplyAll(this);

        void LayoutProfile()
        {
            int side = Math.Max(Px(18), (_scroll.ClientSize.Width - Px(1180)) / 2);
            _scroll.Padding = new Padding(side, Px(22), side, Px(28));
            _banner.Height = Px(190);
            actions.Width = Px(204);
            actions.Padding = new Padding(0, Px(53), Px(24), 0);
            _btnEdit.Height = Px(40);
            _btnReload.Height = Px(36);
            _activity.Margin = new Padding(0, Px(16), Px(16), 0);
            _summary.Margin = new Padding(0, Px(16), 0, 0);
            _summary.Padding = new Padding(Px(14), Px(4), Px(14), Px(10));
            _banner.Invalidate();
        }
        _scroll.ClientSizeChanged += (_, _) => LayoutProfile();
        LayoutProfile();
        Load += async (_, _) => await LoadDataAsync();
        this.RegisterShortcut(Keys.F5, async () => await LoadDataAsync());
    }

    private void DrawIdentity(object? sender, PaintEventArgs e)
    {
        var area = _banner.ClientRectangle;
        if (area.Width < 1 || area.Height < 1) return;
        var g = e.Graphics;
        if (_backdrop != null) FrostyTheme.DrawStoreImage(g, _backdrop, area);
        using var tint = new LinearGradientBrush(area, FrostyTheme.Panel, FrostyTheme.DetailShade, 0f);
        g.FillRectangle(tint, area);
        if (_currentUser is not { } user) return;
        string name = string.IsNullOrWhiteSpace(user.FullName) ? user.Username : user.FullName.Trim();
        var avatar = new Rectangle(Px(23), Px(23), Px(144), Px(144));
        using var border = new Pen(FrostyTheme.Accent, Px(2));
        using var fill = new LinearGradientBrush(avatar, FrostyTheme.GradientSecondaryTop, FrostyTheme.DetailSide, 55f);
        g.FillRectangle(fill, avatar);
        g.DrawRectangle(border, avatar);
        const TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix |
            TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter;
        string letter = name.Length > 0 ? StringInfo.GetNextTextElement(name).ToUpperInvariant() : "?";
        TextRenderer.DrawText(g, letter, Fonts.Campaign, avatar, FrostyTheme.StoreWhite, flags | TextFormatFlags.HorizontalCenter);
        int x = avatar.Right + Px(26), w = Math.Max(1, area.Width - x - Px(216));
        void Line(string text, Font font, Color color, int y, int h) =>
            TextRenderer.DrawText(g, text, font, new Rectangle(x, Px(y - 10), w, Px(h)), color, flags);
        Line(name, Fonts.ProductTitle, FrostyTheme.StoreWhite, 31, 50);
        Line($"@{user.Username}    ·    {(Player ? "Người chơi" : user.RoleName)}", Fonts.Section, FrostyTheme.Accent, 84, 28);
        Line(string.IsNullOrWhiteSpace(user.Country) ? "Chưa có quốc gia" : user.Country, Fonts.Body, FrostyTheme.Text, 118, 25);
        if (user.CreatedAt != default)
            Line($"Thành viên từ {user.CreatedAt.ToLocalTime():dd/MM/yyyy}", Fonts.Body, FrostyTheme.Text, 147, 26);
    }

    private async Task LoadDataAsync()
    {
        int version = ++_loadVersion;
        bool Stale() => IsDisposed || Disposing || version != _loadVersion;
        await this.RunSafeAsync(async () =>
        {
            var user = await _userService.GetMyProfileAsync();
            if (Stale()) return;
            _currentUser = user;
            _banner.AccessibleName = $"{user.FullName} @{user.Username} · {user.RoleName} · {user.Country}";
            _banner.Invalidate();
            IReadOnlyList<LibraryItemDto>? library = null;
            IReadOnlyList<PlayerAchievementDto>? achievements = null;
            try { library = await _libraryService.GetMyLibraryAsync(); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex.Message); }
            if (Stale()) return;
            try { achievements = await _achievementService.GetMyAchievementsAsync(); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex.Message); }
            if (Stale()) return;
            RenderActivity(library, achievements);

            var art = library?.OrderByDescending(g => g.TotalPlayMinutes)
                .Select(g => SteamGameCard.ResolveImagePath(g.CoverImagePath)).OfType<string>()
                .Select(path => Path.Combine(Path.GetDirectoryName(path) ?? "", "library_hero.jpg")).FirstOrDefault(File.Exists);
            var image = await _cache.GetCopyAsync(art);
            if (Stale()) { image?.Dispose(); return; }
            _backdrop?.Dispose();
            _backdrop = image;
            _banner.Invalidate(true);
        });
    }

    private Label Caption(string text, Font font, Color color, int height) => new()
    {
        Text = text, ForeColor = color, Font = font, AutoEllipsis = true,
        Dock = DockStyle.Top, Height = Px(height), BackColor = Color.Transparent,
        TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false
    };

    // Dock.Top xếp theo thứ tự ngược. Đặt chiều cao tường minh để các dòng không co về 0 khi nhúng form.
    private static int Populate(Panel panel, List<Control> rows)
    {
        panel.SuspendLayout();
        try
        {
            while (panel.Controls.Count > 0) panel.Controls[^1].Dispose();
            for (int i = rows.Count - 1; i >= 0; i--) panel.Controls.Add(rows[i]);
            return panel.Padding.Vertical + rows.Sum(row => row.Height);
        }
        finally { panel.ResumeLayout(true); }
    }

    private void RenderActivity(IReadOnlyList<LibraryItemDto>? library, IReadOnlyList<PlayerAchievementDto>? achievements)
    {
        List<Control> recent = [Caption("Hoạt động gần đây", Fonts.Price, FrostyTheme.StoreWhite, 48)];
        foreach (var item in (library ?? []).Where(g => g.LastPlayedAt.HasValue || g.TotalPlayMinutes > 0)
            .OrderByDescending(g => g.LastPlayedAt).ThenByDescending(g => g.TotalPlayMinutes).Take(4))
        {
            recent.Add(RecentGame(item));
            recent.Add(new Panel { Dock = DockStyle.Top, Height = Px(10), BackColor = _activity.BackColor });
        }
        if (recent.Count == 1)
            recent.Add(Caption(library == null ? "Không tải được thư viện. Hãy thử tải lại." : "Chưa có hoạt động chơi game.",
                Fonts.Body, FrostyTheme.TextMuted, 40));

        List<Control> summary = [Caption("Thống kê", Fonts.Price, FrostyTheme.StoreWhite, 44)];
        void Stat(string title, string value)
        {
            var row = new Panel { Dock = DockStyle.Top, Height = Px(32) };
            var label = Caption(title, Fonts.Body, FrostyTheme.Text, 32);
            label.Dock = DockStyle.Fill;
            var number = Caption(value, Fonts.Section, FrostyTheme.Accent, 32);
            number.Dock = DockStyle.Right;
            number.Width = Math.Max(Px(86), number.PreferredWidth + Px(6));
            number.TextAlign = ContentAlignment.MiddleRight;
            row.Controls.AddRange([label, number]);
            summary.Add(row);
        }
        Stat("Trò chơi sở hữu", library?.Count.ToString("N0") ?? "—");
        Stat("Thời gian chơi", library == null ? "—" : FrostyTheme.FormatPlaytime(library.Sum(g => g.TotalPlayMinutes)));
        Stat("Thành tựu", achievements?.Count.ToString("N0") ?? "—");
        summary.Add(Caption("Thành tựu gần đây", Fonts.Section, FrostyTheme.StoreWhite, 43));
        foreach (var a in (achievements ?? []).OrderByDescending(a => a.UnlockedAt).Take(6))
        {
            var row = new BufferedPanel
            {
                Dock = DockStyle.Top, Height = Px(84), Padding = new Padding(Px(10), Px(5), Px(8), Px(3)),
                BackColor = FrostyTheme.Panel
            };
            var name = Caption(a.Name, Fonts.Nav, FrostyTheme.StoreWhite, 23);
            var game = Caption($"{a.GameTitle}   ·   {a.UnlockedAt.ToLocalTime():dd/MM/yyyy}", Fonts.Caption, FrostyTheme.Accent, 21);
            var desc = Caption(a.Description ?? "", Fonts.Caption, FrostyTheme.Text, 34);
            desc.TextAlign = ContentAlignment.TopLeft;
            row.Controls.AddRange([desc, game, name]);
            summary.Add(row);
            summary.Add(new Panel { Dock = DockStyle.Top, Height = Px(6), BackColor = _summary.BackColor });
        }
        if (achievements is not { Count: > 0 })
            summary.Add(Caption(achievements == null ? "Không tải được thành tựu." : "Chưa mở khóa thành tựu nào.",
                Fonts.Body, FrostyTheme.TextMuted, 42));
        if (Player && Shell != null)
        {
            var all = new FrostyButton { Dock = DockStyle.Top, Height = Px(36), Text = "Xem tất cả thành tựu" };
            all.Click += (_, _) => Shell?.OpenAchievementsPage();
            summary.Add(all);
        }
        _body.Height = Math.Max(Populate(_activity, recent), Populate(_summary, summary)) + Px(16);
    }

    private Control RecentGame(LibraryItemDto item)
    {
        var row = new BufferedPanel { Dock = DockStyle.Top, Height = Px(110), BackColor = FrostyTheme.PanelSoft };
        var cover = new PictureBox { Dock = DockStyle.Left, Width = Px(205), BackColor = FrostyTheme.StorePrice };
        cover.Paint += (_, e) =>
        {
            if (cover.Image is { } image) FrostyTheme.DrawStoreImage(e.Graphics, image, cover.ClientRectangle);
            else GeneratedCover.Draw(e.Graphics, cover.ClientRectangle, item.GameTitle);
        };
        cover.Disposed += (_, _) => cover.Image?.Dispose();
        _ = _cache.LoadIntoAsync(cover, item.CoverImagePath);
        var details = new Panel { Dock = DockStyle.Fill, Padding = new Padding(Px(16), Px(11), Px(12), 0) };
        var title = Caption(item.GameTitle, Fonts.ProductMenu, FrostyTheme.StoreWhite, 31);
        var hours = Caption("Đã chơi " + FrostyTheme.FormatPlaytime(item.TotalPlayMinutes), Fonts.Body, FrostyTheme.Accent, 27);
        var last = Caption(item.LastPlayedAt is DateTime time ? $"Lần chơi cuối    {time.ToLocalTime():dd/MM/yyyy}" : "",
            Fonts.Caption, FrostyTheme.TextMuted, 25);
        details.Controls.AddRange([last, hours, title]);
        row.Controls.AddRange([details, cover]);
        if (Player && Shell != null)
        {
            var open = new Button
            {
                Dock = DockStyle.Right, Width = Px(52), Text = "›", Font = Fonts.Title,
                FlatStyle = FlatStyle.Flat, ForeColor = FrostyTheme.Accent, AccessibleName = $"Mở {item.GameTitle} trong thư viện"
            };
            open.FlatAppearance.BorderSize = 0;
            open.FlatAppearance.MouseOverBackColor = FrostyTheme.AccentDark;
            row.Controls.Add(open);
            foreach (var part in new Control[] { row, open, details, title, hours, last, cover })
            {
                part.Cursor = Cursors.Hand;
                part.Click += (_, _) => Shell?.OpenLibraryPage(item.GameId);
                part.MouseEnter += (_, _) => row.BackColor = FrostyTheme.Border;
                part.MouseLeave += (_, _) => row.BackColor = FrostyTheme.PanelSoft;
            }
        }
        return row;
    }

    private async Task OpenEditDialogAsync()
    {
        if (_currentUser is null)
        {
            await LoadDataAsync();
            if (IsDisposed || _currentUser is null) return;
        }

        using var dialog = new EditProfileDialog(_currentUser!);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        var dto = dialog.GetDto();
        await this.RunSafeAsync(async () =>
        {
            var result = await _userService.UpdateProfileAsync(dto);
            if (IsDisposed || Disposing) return;
            if (!result.IsSuccess)
            {
                MessageBox.Show(result.ErrorMessage ?? "Cập nhật thất bại.", "Hồ sơ",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            MessageBox.Show("Cập nhật hồ sơ thành công!", "Thành công",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            await LoadDataAsync();
        });
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _backdrop?.Dispose();
            _cache.Dispose();
        }
        base.Dispose(disposing);
    }
}
