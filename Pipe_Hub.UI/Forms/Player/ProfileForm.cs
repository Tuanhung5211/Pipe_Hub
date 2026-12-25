using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

/// <summary>
/// Hồ sơ (T7 Bước 3, làm theo mô tả — chưa đối chiếu ảnh `ref/client/`):
/// trái là avatar lớn (chữ cái đầu), tên hiển thị, quốc gia, vai trò và nút
/// "Sửa hồ sơ" mở hộp thoại riêng (giữ toàn bộ validate cũ trong EditProfileDialog);
/// phải là số liệu (game sở hữu, giờ chơi, thành tích), khối Chơi gần đây
/// (bìa nhỏ) và thành tích gần đây. Dữ liệu lấy từ service có sẵn.
/// </summary>
public class ProfileForm : Form
{
    private readonly IUserService _userService;
    private readonly ILibraryService _libraryService;
    private readonly IAchievementService _achievementService;
    private readonly ImageCache _cache = new(ImageCacheCapacity);
    private const int ImageCacheCapacity = 60;

    private Label _lblAvatarLetter = null!;
    private Label _lblDisplayName = null!;
    private Label _lblUsername = null!;
    private Label _lblCountry = null!;
    private Label _lblRole = null!;
    private Label _lblStats = null!;
    private FlowLayoutPanel _recentFlow = null!;
    private Label _lblRecentEmpty = null!;
    private FlowLayoutPanel _achFlow = null!;
    private Label _lblAchEmpty = null!;
    private FrostyButton _btnEdit = null!;
    private FrostyButton _btnReload = null!;

    private UserDto? _currentUser;

    public ProfileForm(
        IUserService userService,
        ILibraryService libraryService,
        IAchievementService achievementService)
    {
        _userService = userService;
        _libraryService = libraryService;
        _achievementService = achievementService;
        InitializeComponents();
        Load += async (s, e) => await LoadDataAsync();
    }

    private void InitializeComponents()
    {
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;

        Text = "Hồ sơ cá nhân";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(1100, 640);
        MinimumSize = new Size(880, 480);
        Font = FrostyTheme.UiFont;
        BackColor = FrostyTheme.Page;

        var root = new Panel { Dock = DockStyle.Fill, BackColor = FrostyTheme.Page, Padding = new Padding(16) };
        // T10 Bước 4: căn cột giữa theo ContentColumnWidth (trừ thanh cuộn dọc).
        root.Resize += (_, _) =>
        {
            var available = Math.Max(280, root.ClientSize.Width - (SystemInformation.VerticalScrollBarWidth + 36));
            var w = FrostyTheme.ContentColumnWidth(available);
            root.Padding = new Padding(Math.Max(16, (root.ClientSize.Width - w) / 2), 16, 16, 16);
        };

        // ===== Trái: avatar + thông tin hiển thị + nút sửa =====
        var left = new Panel
        {
            Dock = DockStyle.Left,
            Width = 280,
            BackColor = FrostyTheme.PanelSoft,
            Padding = new Padding(16)
        };

        var avatarPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 150,
            BackColor = FrostyTheme.AccentDark
        };
        _lblAvatarLetter = new Label
        {
            Dock = DockStyle.Fill,
            Text = "?",
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 48F, FontStyle.Bold),
            ForeColor = Color.White,
            BackColor = FrostyTheme.AccentDark
        };
        avatarPanel.Controls.Add(_lblAvatarLetter);

        _lblDisplayName = new Label
        {
            Dock = DockStyle.Top,
            Height = 34,
            Margin = new Padding(0, 12, 0, 0),
            Text = "—",
            Font = new Font("Segoe UI", 16F, FontStyle.Bold),
            ForeColor = Color.White,
            BackColor = FrostyTheme.PanelSoft,
            TextAlign = ContentAlignment.MiddleCenter,
            AutoEllipsis = true
        };

        _lblUsername = new Label
        {
            Dock = DockStyle.Top,
            Height = 20,
            Text = string.Empty,
            ForeColor = FrostyTheme.TextMuted,
            BackColor = FrostyTheme.PanelSoft,
            TextAlign = ContentAlignment.MiddleCenter,
            AutoEllipsis = true
        };

        _lblCountry = new Label
        {
            Dock = DockStyle.Top,
            Height = 20,
            Margin = new Padding(0, 6, 0, 0),
            Text = string.Empty,
            ForeColor = FrostyTheme.Text,
            BackColor = FrostyTheme.PanelSoft,
            TextAlign = ContentAlignment.MiddleCenter,
            AutoEllipsis = true
        };

        _lblRole = new Label
        {
            Dock = DockStyle.Top,
            Height = 20,
            Text = string.Empty,
            Font = FrostyTheme.HeaderFont,
            ForeColor = FrostyTheme.Accent,
            BackColor = FrostyTheme.PanelSoft,
            TextAlign = ContentAlignment.MiddleCenter,
            AutoEllipsis = true
        };

        _btnEdit = new FrostyButton(primary: true)
        {
            Text = "Sửa hồ sơ",
            Dock = DockStyle.Top,
            Height = 38,
            Margin = new Padding(0, 16, 0, 0)
        };
        _btnEdit.Click += async (s, e) => await OpenEditDialogAsync();

        _btnReload = new FrostyButton
        {
            Text = "Tải lại",
            Dock = DockStyle.Top,
            Height = 34,
            Margin = new Padding(0, 8, 0, 0)
        };
        _btnReload.Click += async (s, e) => await LoadDataAsync();

        // Dock.Top xếp ngược thứ tự thêm: thêm từ dưới lên trên.
        left.Controls.Add(_btnReload);
        left.Controls.Add(_btnEdit);
        left.Controls.Add(_lblRole);
        left.Controls.Add(_lblCountry);
        left.Controls.Add(_lblUsername);
        left.Controls.Add(_lblDisplayName);
        left.Controls.Add(avatarPanel);

        // ===== Phải: số liệu + thành tựu gần đây + chơi gần đây (cuộn, T11 Bước 2 đổi thứ tự) =====
        var rightScroll = new DarkScrollPanel { Dock = DockStyle.Fill, BackColor = FrostyTheme.Page, Padding = new Padding(16, 0, 0, 0) };
        var right = new Panel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowOnly,
            BackColor = Color.Transparent,
            Tag = "frosty-transparent"
        };

        var lblStatsTitle = SectionHeader("THỐNG KÊ");
        _lblStats = new Label
        {
            Dock = DockStyle.Top,
            Height = 66,
            ForeColor = FrostyTheme.TextMuted,
            BackColor = Color.Transparent,
            Tag = "frosty-transparent",
            Font = FrostyTheme.UiFont
        };

        var lblRecentTitle = SectionHeader("CHƠI GẦN ĐÂY");
        _lblRecentEmpty = new Label
        {
            Dock = DockStyle.Top,
            Height = 22,
            Text = "Chưa chơi game nào gần đây.",
            ForeColor = FrostyTheme.TextMuted,
            BackColor = Color.Transparent,
            Tag = "frosty-transparent",
            Visible = false
        };
        _recentFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowOnly,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            BackColor = Color.Transparent,
            Tag = "frosty-transparent",
            Margin = new Padding(0, 4, 0, 14)
        };

        var lblAchTitle = SectionHeader("THÀNH TỰU GẦN ĐÂY");
        _lblAchEmpty = new Label
        {
            Dock = DockStyle.Top,
            Height = 22,
            Text = "Chưa có thành tích nào.",
            ForeColor = FrostyTheme.TextMuted,
            BackColor = Color.Transparent,
            Tag = "frosty-transparent",
            Visible = false
        };
        _achFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowOnly,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = Color.Transparent,
            Tag = "frosty-transparent"
        };

        // Dock.Top xếp ngược thứ tự thêm: thêm từ dưới lên trên.
        // T11 Bước 2: THÀNH TỰU GẦN ĐÂY nằm trên CHƠI GẦN ĐÂY.
        right.Controls.Add(_recentFlow);
        right.Controls.Add(_lblRecentEmpty);
        right.Controls.Add(lblRecentTitle);
        right.Controls.Add(_achFlow);
        right.Controls.Add(_lblAchEmpty);
        right.Controls.Add(lblAchTitle);
        right.Controls.Add(_lblStats);
        right.Controls.Add(lblStatsTitle);

        rightScroll.Content.Controls.Add(right);
        rightScroll.Content.Controls.Add(left);

        root.Controls.Add(rightScroll);
        Controls.Add(root);

        FrostyTheme.ApplyAll(this);
    }

    private Label SectionHeader(string text) => new()
    {
        Dock = DockStyle.Top,
        Height = 26,
        Margin = new Padding(0, 10, 0, 2),
        Text = text,
        Font = new Font("Segoe UI", 10.5F, FontStyle.Bold),
        ForeColor = FrostyTheme.Text,
        BackColor = Color.Transparent,
        Tag = "frosty-transparent",
        TextAlign = ContentAlignment.MiddleLeft
    };

    private async Task LoadDataAsync()
    {
        await this.RunSafeAsync(async () =>
        {
            var profile = await _userService.GetMyProfileAsync();
            _currentUser = profile;

            var displayName = string.IsNullOrWhiteSpace(profile.FullName) ? profile.Username : profile.FullName;
            _lblDisplayName.Text = displayName;
            _lblUsername.Text = $"@{profile.Username}";
            _lblCountry.Text = string.IsNullOrWhiteSpace(profile.Country) ? "Chưa có quốc gia" : profile.Country;
            _lblRole.Text = profile.RoleName;
            _lblAvatarLetter.Text = displayName[..1].ToUpperInvariant();

            List<LibraryItemDto> library;
            List<PlayerAchievementDto> achievements;
            try
            {
                library = (await _libraryService.GetMyLibraryAsync()).ToList();
                achievements = (await _achievementService.GetMyAchievementsAsync()).ToList();
            }
            catch
            {
                library = new List<LibraryItemDto>();
                achievements = new List<PlayerAchievementDto>();
            }

            _lblStats.Text =
                $"Số game đã sở hữu: {library.Count}\n" +
                $"Tổng thời gian chơi: {FrostyTheme.FormatPlaytime(library.Sum(g => g.TotalPlayMinutes))}\n" +
                $"Số thành tích đã đạt: {achievements.Count}";

            BuildRecent(library);
            BuildRecentAchievements(achievements);
        });
    }

    private void BuildRecent(List<LibraryItemDto> library)
    {
        foreach (Control c in _recentFlow.Controls)
            c.Dispose();
        _recentFlow.Controls.Clear();

        var recent = library
            .Where(g => g.LastPlayedAt.HasValue || g.TotalPlayMinutes > 0)
            .OrderByDescending(g => g.LastPlayedAt ?? DateTime.MinValue)
            .ThenByDescending(g => g.TotalPlayMinutes)
            .Take(4)
            .ToList();

        _lblRecentEmpty.Visible = recent.Count == 0;
        _recentFlow.Visible = recent.Count > 0;
        foreach (var item in recent)
            _recentFlow.Controls.Add(BuildMiniCard(item));
    }

    private Panel BuildMiniCard(LibraryItemDto item)
    {
        var card = new Panel
        {
            Size = new Size(120, 196),
            Margin = new Padding(0, 0, 12, 12),
            BackColor = FrostyTheme.Panel
        };

        var pic = new PictureBox
        {
            Dock = DockStyle.Top,
            Height = 160,
            SizeMode = PictureBoxSizeMode.Normal,
            BackColor = FrostyTheme.PanelSoft,
            Tag = item.GameTitle
        };
        pic.Paint += MiniCover_Paint;

        var title = new Label
        {
            Dock = DockStyle.Top,
            Height = 20,
            Padding = new Padding(6, 2, 6, 0),
            Font = FrostyTheme.UiFont,
            ForeColor = FrostyTheme.Text,
            BackColor = FrostyTheme.Panel,
            Text = item.GameTitle,
            AutoEllipsis = true
        };

        var sub = new Label
        {
            Dock = DockStyle.Top,
            Height = 16,
            Padding = new Padding(6, 0, 6, 0),
            Font = new Font("Segoe UI", 8.5F),
            ForeColor = FrostyTheme.TextMuted,
            BackColor = FrostyTheme.Panel,
            Text = FrostyTheme.FormatPlaytime(item.TotalPlayMinutes),
            AutoEllipsis = true
        };

        card.Controls.Add(sub);
        card.Controls.Add(title);
        card.Controls.Add(pic);

        _ = LoadMiniCoverAsync(pic, item.CoverImagePath);
        return card;
    }

    private async Task LoadMiniCoverAsync(PictureBox target, string? coverImagePath)
    {
        if (string.IsNullOrWhiteSpace(coverImagePath))
        {
            target.Image?.Dispose();
            target.Image = null;
            return;
        }
        var variant = VariantWebPath(coverImagePath, "library_600x900.jpg");
        if (variant is not null && SteamGameCard.ResolveImagePath(variant) is not null)
        {
            await _cache.LoadIntoAsync(target, variant);
            return;
        }
        await _cache.LoadIntoAsync(target, coverImagePath);
    }

    private static string? VariantWebPath(string coverImagePath, string variantFile)
    {
        var idx = coverImagePath.LastIndexOf('/');
        if (idx < 0) idx = coverImagePath.LastIndexOf('\\');
        return idx >= 0 ? coverImagePath[..(idx + 1)] + variantFile : variantFile;
    }

    private void MiniCover_Paint(object? sender, PaintEventArgs e)
    {
        var pic = (PictureBox)sender!;
        if (pic.Image is not null)
        {
            var img = pic.Image;
            var bounds = pic.ClientRectangle;
            if (img.Width > 0 && img.Height > 0 && bounds.Width > 0 && bounds.Height > 0)
            {
                var scale = Math.Max((double)bounds.Width / img.Width, (double)bounds.Height / img.Height);
                var w = (int)(img.Width * scale);
                var h = (int)(img.Height * scale);
                var x = (bounds.Width - w) / 2;
                var y = (bounds.Height - h) / 2;
                System.Drawing.Drawing2D.InterpolationMode old = e.Graphics.InterpolationMode;
                e.Graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                e.Graphics.DrawImage(img, x, y, w, h);
                e.Graphics.InterpolationMode = old;
            }
            return;
        }

        GeneratedCover.Draw(e.Graphics, pic.ClientRectangle, pic.Tag as string);
    }

    private void BuildRecentAchievements(List<PlayerAchievementDto> achievements)
    {
        foreach (Control c in _achFlow.Controls)
            c.Dispose();
        _achFlow.Controls.Clear();

        var recent = achievements
            .OrderByDescending(a => a.UnlockedAt)
            .Take(6)
            .ToList();

        _lblAchEmpty.Visible = recent.Count == 0;
        _achFlow.Visible = recent.Count > 0;
        foreach (var a in recent)
        {
            var row = new Panel
            {
                Dock = DockStyle.Top,
                Height = 44,
                Margin = new Padding(0, 0, 0, 4),
                BackColor = FrostyTheme.Panel,
                Padding = new Padding(10, 4, 10, 4)
            };
            var lblName = new Label
            {
                Dock = DockStyle.Top,
                Height = 18,
                AutoEllipsis = true,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = FrostyTheme.Text,
                BackColor = FrostyTheme.Panel,
                Text = a.Name
            };
            var lblSub = new Label
            {
                Dock = DockStyle.Top,
                Height = 16,
                AutoEllipsis = true,
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = FrostyTheme.TextMuted,
                BackColor = FrostyTheme.Panel,
                Text = $"{a.GameTitle} · {a.UnlockedAt.ToLocalTime():dd/MM/yyyy}" +
                       (string.IsNullOrWhiteSpace(a.Description) ? string.Empty : $" · {a.Description}")
            };
            row.Controls.Add(lblSub);
            row.Controls.Add(lblName);
            _achFlow.Controls.Add(row);
        }
    }

    private async Task OpenEditDialogAsync()
    {
        if (_currentUser is null)
        {
            await LoadDataAsync();
            if (_currentUser is null) return;
        }

        using var dialog = new EditProfileDialog(_currentUser!);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        var dto = dialog.GetDto();
        await this.RunSafeAsync(async () =>
        {
            var result = await _userService.UpdateProfileAsync(dto);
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
            _cache?.Dispose();
        }
        base.Dispose(disposing);
    }
}
