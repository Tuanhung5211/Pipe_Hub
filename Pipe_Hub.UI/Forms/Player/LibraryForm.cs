using System.Drawing.Drawing2D;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

/// <summary>
/// Thư viện (T6, làm theo mô tả bố cục — chưa đối chiếu ảnh Steam thật):
/// cột trái 250px (tìm kiếm, nút Trang chủ, danh sách icon 24px + tên, dòng chọn sáng nền),
/// trang chủ với hàng Chơi gần đây + lưới tất cả game + khối Gợi ý,
/// trang game với banner library_hero, nút CHƠI/DỪNG ghi PlaySession thật,
/// các ô Lần chơi cuối / Thời gian chơi / Thành tựu và danh sách thành tựu có thanh tiến độ.
/// </summary>
public class LibraryForm : Form
{
    private readonly ILibraryService _libraryService;
    private readonly IAchievementService _achievementService;
    private readonly IGameService _gameService;
    private readonly DebounceTimer _searchDebounce = new(300);
    private readonly ImageCache _cache = new(120);
    private readonly Font _fontRowBold = new("Segoe UI", 9F, FontStyle.Bold);
    private readonly Font _fontGameTitle = new("Segoe UI", 16F, FontStyle.Bold);
    private readonly System.Windows.Forms.Timer _playTimer = new() { Interval = 500 };

    private TextBox _txtSearch = null!;
    private DarkScrollPanel _leftList = null!;
    private DarkScrollPanel _rightScroll = null!;

    // Trang chủ thư viện
    private Panel _homePanel = null!;
    private FlowLayoutPanel _recentFlow = null!;
    private FlowLayoutPanel _gridFlow = null!;
    private FlowLayoutPanel _suggFlow = null!;
    private Label _lblRecentHeader = null!;
    private Label _lblAllHeader = null!;
    private Label _lblSuggHeader = null!;
    private Panel _emptyPanel = null!;

    // Trang một game
    private Panel _gamePanel = null!;
    private PictureBox _bannerBox = null!;
    private Label _lblGameTitle = null!;
    private FrostyButton _btnPlay = null!;
    private Label _lblLastPlayed = null!;
    private Label _lblPlaytimeStat = null!;
    private Label _lblAchStat = null!;
    private Panel _achPanel = null!;
    private Label _lblInfo = null!;

    private StatusStrip _statusStrip = null!;
    private ToolStripStatusLabel _lblStatus = null!;

    private List<LibraryItemDto> _allLibrary = new();
    private List<LibraryItemDto> _filteredLibrary = new();
    private List<PlayerAchievementDto> _allAchievements = new();
    private List<GameDto> _allGames = new();
    private LibraryItemDto? _selected;
    private string _infoText = string.Empty;

    private int? _playingGameId;
    private DateTime _playStartedAt;

    private readonly List<Panel> _leftRows = new();

    public LibraryForm(
        ILibraryService libraryService,
        IAchievementService achievementService,
        IGameService gameService)
    {
        _libraryService = libraryService;
        _achievementService = achievementService;
        _gameService = gameService;
        _playTimer.Tick += (_, _) => UpdatePlaytimeWhilePlaying();

        InitializeComponents();
        Load += async (s, e) => await OnRefreshClickedAsync();
    }

    private void InitializeComponents()
    {
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;

        Text = "Thư viện game";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(1100, 640);
        MinimumSize = new Size(800, 500);
        Font = FrostyTheme.UiFont;

        // T14 mục 2: bỏ dải ToolStrip "Làm mới" — thay bằng nút nhỏ gọn (phím F5 vẫn hoạt động).
        var refreshBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 34,
            Padding = new Padding(10, 4, 0, 0),
            BackColor = FrostyTheme.PanelSoft
        };
        var btnRefresh = new FrostyButton { Text = "↻ Làm mới", Size = new Size(110, 26) };
        btnRefresh.Click += async (s, e) => await OnRefreshClickedAsync();
        refreshBar.Controls.Add(btnRefresh);

        var left = BuildLeftColumn();
        BuildRightArea();

        // T14 mục 1: chỉ giữ StatusStrip của MainForm — ẩn strip riêng của trang.
        _statusStrip = new StatusStrip { Dock = DockStyle.Bottom, Visible = false };
        _lblStatus = new ToolStripStatusLabel
        {
            Text = "0 mục",
            Spring = true,
            TextAlign = ContentAlignment.MiddleLeft
        };
        _statusStrip.Items.Add(_lblStatus);

        // Thứ tự thêm quyết định docking: Fill (_rightScroll) thêm trước, các dock khác sau.
        Controls.Add(_rightScroll);
        Controls.Add(left);
        Controls.Add(refreshBar);
        Controls.Add(_statusStrip);

        FrostyTheme.ApplyAll(this);
        this.RegisterShortcut(Keys.Control | Keys.F, () => _txtSearch.Focus());
        this.RegisterShortcut(Keys.F5, async () => await OnRefreshClickedAsync());
    }

    // ===== Cột trái: tìm kiếm + nút Trang chủ + danh sách game =====
    private Panel BuildLeftColumn()
    {
        var left = new Panel
        {
            Dock = DockStyle.Left,
            Width = 250,
            BackColor = FrostyTheme.PanelSoft,
            Padding = new Padding(10)
        };

        _txtSearch = new TextBox
        {
            Dock = DockStyle.Top,
            PlaceholderText = "Tìm trong thư viện…",
            Height = 28
        };
        _txtSearch.TextChanged += (s, e) =>
            _searchDebounce.Debounce(() => { if (!IsDisposed) ApplyFilter(); });

        var btnHome = new FrostyButton { Text = "Trang chủ", Dock = DockStyle.Top, Height = 32, Margin = new Padding(0, 8, 0, 0) };
        btnHome.Click += (s, e) => ShowHome();

        var groupHeader = new Label
        {
            Dock = DockStyle.Top,
            Height = 26,
            Margin = new Padding(0, 8, 0, 0),
            Text = "GAME CỦA BẠN",
            Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
            ForeColor = FrostyTheme.TextMuted,
            BackColor = FrostyTheme.PanelSoft,
            TextAlign = ContentAlignment.MiddleLeft
        };

        _leftList = new DarkScrollPanel { Dock = DockStyle.Fill, BackColor = FrostyTheme.PanelSoft, Padding = new Padding(0, 6, 4, 0) };

        // Dock.Top xếp ngược thứ tự thêm: thêm từ dưới lên trên.
        left.Controls.Add(_leftList);
        left.Controls.Add(groupHeader);
        left.Controls.Add(btnHome);
        left.Controls.Add(_txtSearch);
        return left;
    }

    // ===== Vùng phải: cuộn chứa trang chủ / trang game / trạng thái trống =====
    private void BuildRightArea()
    {
        _rightScroll = new DarkScrollPanel { Dock = DockStyle.Fill, BackColor = FrostyTheme.Page };
        _rightScroll.Resize += (s, e) => LayoutRight();

        BuildHomePanel();
        BuildGamePanel();
        BuildEmptyPanel();

        // Chỉ một trong ba khối hiển thị tại một thời điểm (ẩn thì docking bỏ qua).
        _rightScroll.Content.Controls.Add(_gamePanel);
        _rightScroll.Content.Controls.Add(_homePanel);
        _rightScroll.Content.Controls.Add(_emptyPanel);
    }

    private void BuildHomePanel()
    {
        _homePanel = new Panel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowOnly,
            BackColor = Color.Transparent,
            Tag = "frosty-transparent",
            Padding = new Padding(16, 10, 16, 10)
        };

        _lblSuggHeader = SectionHeader("GỢI Ý CHO BẠN");
        _suggFlow = new FlowLayoutPanel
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

        _lblAllHeader = SectionHeader("TẤT CẢ GAME");
        _gridFlow = new FlowLayoutPanel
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

        _lblRecentHeader = SectionHeader("CHƠI GẦN ĐÂY");
        _recentFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowOnly,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent,
            Tag = "frosty-transparent",
            Margin = new Padding(0, 4, 0, 14)
        };

        var lblTitle = SectionHeader("Trang chủ thư viện");
        lblTitle.Font = new Font("Segoe UI", 14F, FontStyle.Bold);
        lblTitle.ForeColor = Color.White;
        lblTitle.Height = 32;

        // Dock.Top xếp ngược thứ tự thêm: thêm từ dưới lên trên.
        _homePanel.Controls.Add(_suggFlow);
        _homePanel.Controls.Add(_lblSuggHeader);
        _homePanel.Controls.Add(_gridFlow);
        _homePanel.Controls.Add(_lblAllHeader);
        _homePanel.Controls.Add(_recentFlow);
        _homePanel.Controls.Add(_lblRecentHeader);
        _homePanel.Controls.Add(lblTitle);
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

    private void BuildGamePanel()
    {
        _gamePanel = new Panel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowOnly,
            BackColor = Color.Transparent,
            Tag = "frosty-transparent",
            Padding = new Padding(16, 10, 16, 10),
            Visible = false
        };

        _lblInfo = new Label
        {
            Dock = DockStyle.Top,
            AutoEllipsis = false,
            ForeColor = FrostyTheme.TextMuted,
            BackColor = Color.Transparent,
            Tag = "frosty-transparent",
            Font = FrostyTheme.UiFont,
            Margin = new Padding(0, 0, 0, 8)
        };

        var infoHeader = SectionHeader("THÔNG TIN GAME");

        _achPanel = new Panel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowOnly,
            BackColor = Color.Transparent,
            Tag = "frosty-transparent"
        };
        var achHeader = SectionHeader("THÀNH TỰU");

        // Dải dưới banner: nút CHƠI lớn + các ô thống kê.
        var strip = new Panel { Dock = DockStyle.Top, Height = 86, BackColor = Color.Transparent, Tag = "frosty-transparent" };
        _btnPlay = new FrostyButton(primary: true, buy: true)
        {
            Text = "▶  CHƠI",
            Location = new Point(0, 16),
            Size = new Size(200, 54),
            Font = new Font("Segoe UI", 12F, FontStyle.Bold)
        };
        _btnPlay.Click += async (s, e) => await OnPlayToggleClickedAsync();
        strip.Controls.Add(_btnPlay);
        strip.Controls.Add(CreateStatBox("LẦN CHƠI CUỐI", 212, out _lblLastPlayed));
        strip.Controls.Add(CreateStatBox("THỜI GIAN CHƠI", 398, out _lblPlaytimeStat));
        strip.Controls.Add(CreateStatBox("THÀNH TỰU", 584, out _lblAchStat));

        _lblGameTitle = new Label
        {
            Dock = DockStyle.Top,
            Height = 40,
            Margin = new Padding(0, 10, 0, 2),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(0, 4, 0, 0),
            Text = "Chưa chọn game",
            Font = _fontGameTitle,
            ForeColor = Color.White,
            BackColor = Color.Transparent,
            Tag = "frosty-transparent",
            AutoEllipsis = true
        };

        _bannerBox = new PictureBox
        {
            Dock = DockStyle.Top,
            Height = 300,
            SizeMode = PictureBoxSizeMode.Normal,
            BackColor = FrostyTheme.PanelSoft
        };
        _bannerBox.Paint += CoverCrop_Paint;

        // Dock.Top xếp ngược thứ tự thêm: thêm từ dưới lên trên.
        _gamePanel.Controls.Add(_lblInfo);
        _gamePanel.Controls.Add(infoHeader);
        _gamePanel.Controls.Add(_achPanel);
        _gamePanel.Controls.Add(achHeader);
        _gamePanel.Controls.Add(strip);
        _gamePanel.Controls.Add(_lblGameTitle);
        _gamePanel.Controls.Add(_bannerBox);
    }

    private Panel CreateStatBox(string caption, int x, out Label valueLabel)
    {
        var box = new Panel
        {
            Location = new Point(x, 10),
            Size = new Size(174, 66),
            BackColor = FrostyTheme.Panel,
            Padding = new Padding(10, 8, 10, 8)
        };
        var cap = new Label
        {
            Dock = DockStyle.Top,
            Height = 16,
            Text = caption,
            Font = new Font("Segoe UI", 8F, FontStyle.Bold),
            ForeColor = FrostyTheme.TextMuted,
            BackColor = FrostyTheme.Panel
        };
        valueLabel = new Label
        {
            Dock = DockStyle.Top,
            Height = 30,
            Text = "—",
            Font = FrostyTheme.HeaderFont,
            ForeColor = FrostyTheme.Accent,
            BackColor = FrostyTheme.Panel,
            AutoEllipsis = false,
            TextAlign = ContentAlignment.MiddleLeft
        };
        box.Controls.Add(valueLabel);
        box.Controls.Add(cap);
        return box;
    }

    private void BuildEmptyPanel()
    {
        _emptyPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 420,
            BackColor = FrostyTheme.Page,
            Visible = false
        };
        var flow = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            BackColor = Color.Transparent
        };
        var lbl = new Label
        {
            Text = "Thư viện của bạn đang trống.\nHãy khám phá cửa hàng và mua game đầu tiên.",
            AutoSize = true,
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = FrostyTheme.TextMuted,
            Font = FrostyTheme.UiFont,
            Margin = new Padding(0, 0, 0, 12)
        };
        var btnStore = new FrostyButton(primary: true) { Text = "Về cửa hàng", Size = new Size(160, 34) };
        btnStore.Click += (s, e) => TryOpenStorefront();
        flow.Controls.Add(lbl);
        flow.Controls.Add(btnStore);
        _emptyPanel.Controls.Add(flow);
        _emptyPanel.Resize += (_, _) =>
        {
            flow.Location = new Point(
                Math.Max(0, (_emptyPanel.ClientSize.Width - flow.Width) / 2),
                Math.Max(0, (_emptyPanel.ClientSize.Height - flow.Height) / 2));
        };
    }

    private void TryOpenStorefront()
    {
        for (Control? c = this; c is not null; c = c.Parent)
        {
            if (c is Pipe_Hub.UI.Forms.Main.MainForm main)
            {
                main.OpenStorefrontPage();
                return;
            }
        }
        Close();
    }

    private void LayoutRight()
    {
        if (_rightScroll is null) return;
        var w = Math.Max(320, _rightScroll.ClientSize.Width);
        _homePanel.Width = w;
        _gamePanel.Width = w;
        _emptyPanel.Width = w;
        UpdateInfoHeight();
    }

    private void UpdateInfoHeight()
    {
        if (_lblInfo is null || _gamePanel is null) return;
        var width = Math.Max(120, _gamePanel.ClientSize.Width - _gamePanel.Padding.Horizontal);
        if (width <= 120 || string.IsNullOrEmpty(_infoText))
        {
            _lblInfo.Height = 20;
            return;
        }
        var measured = TextRenderer.MeasureText(_infoText, _lblInfo.Font, new Size(width, int.MaxValue),
            TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
        _lblInfo.Height = measured.Height + 4;
    }

    // ===== Tải dữ liệu + lọc + dựng danh sách trái / trang chủ =====
    private async Task OnRefreshClickedAsync()
    {
        await this.RunSafeAsync(async () =>
        {
            _allLibrary = (await _libraryService.GetMyLibraryAsync()).ToList();
            try { _allAchievements = (await _achievementService.GetMyAchievementsAsync()).ToList(); }
            catch { _allAchievements = new List<PlayerAchievementDto>(); }
            try { _allGames = (await _gameService.GetAllVisibleAsync()).ToList(); }
            catch { _allGames = new List<GameDto>(); }

            if (_selected is not null)
            {
                _selected = _allLibrary.FirstOrDefault(g => g.GameId == _selected.GameId);
            }

            ApplyFilter();
            UpdateStatus();
        });
    }

    private void ApplyFilter()
    {
        var term = _txtSearch.Text.Trim();
        _filteredLibrary = string.IsNullOrWhiteSpace(term)
            ? _allLibrary.ToList()
            : _allLibrary.Where(g => g.GameTitle.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();

        BuildLeftRows();
        BuildHome();

        if (_selected is null)
        {
            ShowHomeOrEmpty();
        }
        UpdateStatus();
    }

    private void BuildLeftRows()
    {
        foreach (var row in _leftRows)
        {
            DisposeImages(row);
            row.Dispose();
        }
        _leftRows.Clear();
        _leftList.Content.Controls.Clear();

        // Thêm ngược để dòng đầu tiên nằm trên cùng (Dock.Top).
        for (var i = _filteredLibrary.Count - 1; i >= 0; i--)
        {
            var item = _filteredLibrary[i];
            var row = new Panel
            {
                Dock = DockStyle.Top,
                Height = 38,
                Margin = new Padding(0, 0, 0, 2),
                BackColor = (_selected?.GameId == item.GameId) ? FrostyTheme.AccentDark : Color.Transparent,
                Tag = "frosty-transparent"
            };

            var btn = new Button
            {
                Dock = DockStyle.Fill,
                FlatStyle = FlatStyle.Flat,
                Text = item.GameTitle,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(40, 0, 8, 0),
                Font = (_selected?.GameId == item.GameId) ? _fontRowBold : FrostyTheme.UiFont,
                ForeColor = (_selected?.GameId == item.GameId) ? Color.White : FrostyTheme.Text,
                BackColor = Color.Transparent,
                Tag = item.GameId
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.FlatAppearance.MouseOverBackColor = FrostyTheme.Panel;
            btn.FlatAppearance.MouseDownBackColor = FrostyTheme.AccentDark;
            btn.UseMnemonic = false;
            var captured = item;
            btn.Click += async (s, e) => await SelectGameAsync(captured);

            var icon = new PictureBox
            {
                Location = new Point(8, 7),
                Size = new Size(24, 24),
                SizeMode = PictureBoxSizeMode.Normal,
                BackColor = FrostyTheme.PanelSoft,
                Tag = item.GameTitle
            };
            icon.Paint += CoverCrop_Paint;

            row.Controls.Add(btn);
            row.Controls.Add(icon);
            btn.BringToFront();

            _leftRows.Add(row);
            _leftList.Content.Controls.Add(row);
            _ = LoadCoverVariantAsync(icon, item.CoverImagePath, "cover.jpg");
        }
    }

    private static void DisposeImages(Control root)
    {
        foreach (Control c in root.Controls)
        {
            if (c is PictureBox pic) pic.Image?.Dispose();
            DisposeImages(c);
        }
    }

    private void BuildHome()
    {
        ClearFlow(_recentFlow);
        ClearFlow(_gridFlow);
        ClearFlow(_suggFlow);

        var recent = _filteredLibrary
            .Where(g => g.LastPlayedAt.HasValue || g.TotalPlayMinutes > 0)
            .OrderByDescending(g => g.LastPlayedAt ?? DateTime.MinValue)
            .ThenByDescending(g => g.TotalPlayMinutes)
            .Take(4)
            .ToList();

        _lblRecentHeader.Visible = recent.Count > 0;
        _recentFlow.Visible = recent.Count > 0;
        foreach (var item in recent)
            _recentFlow.Controls.Add(BuildPortraitCard(item));

        _lblAllHeader.Visible = _filteredLibrary.Count > 0;
        _gridFlow.Visible = _filteredLibrary.Count > 0;
        foreach (var item in _filteredLibrary)
            _gridFlow.Controls.Add(BuildPortraitCard(item));

        var suggestions = BuildSuggestions();
        _lblSuggHeader.Visible = suggestions.Count > 0;
        _suggFlow.Visible = suggestions.Count > 0;
        foreach (var game in suggestions)
        {
            var card = new SteamGameCard(game, OpenSuggestionDetail, null, _cache);
            card.Margin = new Padding(0, 0, 12, 12);
            _suggFlow.Controls.Add(card);
        }
    }

    private static void ClearFlow(FlowLayoutPanel flow)
    {
        foreach (Control c in flow.Controls)
            c.Dispose();
        flow.Controls.Clear();
    }

    private List<GameDto> BuildSuggestions()
    {
        if (_allLibrary.Count == 0 || _allGames.Count == 0) return new List<GameDto>();
        var ownedIds = _allLibrary.Select(g => g.GameId).ToHashSet();
        var ownedGenres = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var g in _allGames.Where(x => ownedIds.Contains(x.Id)))
            foreach (var genre in g.GenreNames)
                ownedGenres.Add(genre);
        if (ownedGenres.Count == 0) return new List<GameDto>();

        return _allGames
            .Where(g => !ownedIds.Contains(g.Id) && g.GenreNames.Any(ownedGenres.Contains))
            .OrderByDescending(g => g.SteamReviewCount)
            .Take(4)
            .ToList();
    }

    private Panel BuildPortraitCard(LibraryItemDto item)
    {
        var card = new Panel
        {
            Size = new Size(150, 272),
            Margin = new Padding(0, 0, 12, 12),
            BackColor = FrostyTheme.Panel
        };

        var pic = new PictureBox
        {
            Dock = DockStyle.Top,
            Height = 225,
            SizeMode = PictureBoxSizeMode.Normal,
            BackColor = FrostyTheme.PanelSoft,
            Tag = item.GameTitle
        };
        pic.Paint += CoverCrop_Paint;

        var title = new Label
        {
            Dock = DockStyle.Top,
            Height = 44,
            Padding = new Padding(8, 4, 8, 4),
            Font = FrostyTheme.UiFont,
            ForeColor = FrostyTheme.Text,
            BackColor = FrostyTheme.Panel,
            Text = item.GameTitle,
            AutoEllipsis = true
        };

        var overlay = new Button
        {
            Dock = DockStyle.Fill,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.Transparent,
            Tag = item.GameId,
            UseMnemonic = false
        };
        overlay.FlatAppearance.BorderSize = 0;
        overlay.FlatAppearance.MouseOverBackColor = Color.FromArgb(30, Color.White);
        var captured = item;
        overlay.Click += async (s, e) => await SelectGameAsync(captured);

        card.Controls.Add(overlay);
        card.Controls.Add(title);
        card.Controls.Add(pic);
        overlay.BringToFront();

        _ = LoadCoverVariantAsync(pic, item.CoverImagePath, "library_600x900.jpg");
        return card;
    }

    private void OpenSuggestionDetail(int gameId)
    {
        for (Control? c = this; c is not null; c = c.Parent)
        {
            if (c is Pipe_Hub.UI.Forms.Main.MainForm main)
            {
                main.OpenGameDetailPage(gameId);
                return;
            }
        }
    }

    // ===== Chọn game / trang chủ / trạng thái trống =====
    private void ShowHomeOrEmpty()
    {
        if (_allLibrary.Count == 0)
        {
            _homePanel.Visible = false;
            _gamePanel.Visible = false;
            _emptyPanel.Visible = true;
        }
        else
        {
            ShowHome();
        }
    }

    private void ShowHome()
    {
        _selected = null;
        BuildLeftRows();
        _gamePanel.Visible = false;
        _emptyPanel.Visible = false;
        _homePanel.Visible = _allLibrary.Count > 0;
        _emptyPanel.Visible = _allLibrary.Count == 0;
        _rightScroll.AutoScrollPosition = new Point(0, 0);
    }

    private async Task SelectGameAsync(LibraryItemDto item)
    {
        await this.RunSafeAsync(async () =>
        {
            if (_playingGameId.HasValue && _playingGameId.Value != item.GameId)
                await StopPlayingAsync();

            _selected = item;
            BuildLeftRows();
            _homePanel.Visible = false;
            _emptyPanel.Visible = false;
            _gamePanel.Visible = true;
            _rightScroll.AutoScrollPosition = new Point(0, 0);

            ShowGamePage(item);
            await LoadAchievementsAsync(item);
        });
    }

    private void ShowGamePage(LibraryItemDto item)
    {
        _lblGameTitle.Text = item.GameTitle;
        _bannerBox.Tag = item.GameTitle;
        _bannerBox.Image?.Dispose();
        _bannerBox.Image = null;
        _ = LoadCoverVariantAsync(_bannerBox, item.CoverImagePath, "library_hero.jpg");

        var game = _allGames.FirstOrDefault(g => g.Id == item.GameId);
        var lines = new List<string>();
        var publisher = FrostyTheme.DisplayPublisher(game?.PublisherName ?? item.PublisherName, null);
        if (!string.IsNullOrWhiteSpace(publisher)) lines.Add($"Nhà phát hành: {publisher}");
        if (game is not null && game.GenreNames.Count > 0) lines.Add($"Thể loại: {string.Join(", ", game.GenreNames)}");
        lines.Add($"Ngày mua: {item.PurchasedAt.ToLocalTime():dd/MM/yyyy} · Giá đã mua: {FrostyTheme.FormatPrice(item.PurchasePrice)}");
        if (!string.IsNullOrWhiteSpace(game?.Description))
            lines.Add(game.Description.Length > 400 ? game.Description[..400] + "…" : game.Description);
        _infoText = string.Join("\r\n", lines);
        _lblInfo.Text = _infoText;

        _btnPlay.Text = (_playingGameId == item.GameId) ? "■  DỪNG" : "▶  CHƠI";
        UpdateGameStats(item);
        UpdateInfoHeight();
    }

    private void UpdateGameStats(LibraryItemDto? item = null)
    {
        item ??= _selected;
        if (item is null) return;

        _lblLastPlayed.Text = item.LastPlayedAt.HasValue
            ? item.LastPlayedAt.Value.ToLocalTime().ToString("dd/MM/yyyy HH:mm")
            : "Chưa chơi";
        _lblPlaytimeStat.Text = FrostyTheme.FormatPlaytime(item.TotalPlayMinutes);
    }

    private async Task LoadAchievementsAsync(LibraryItemDto item)
    {
        List<AchievementDto> defs;
        try { defs = (await _achievementService.GetByGameAsync(item.GameId)).ToList(); }
        catch { defs = new List<AchievementDto>(); }

        var mine = _allAchievements
            .Where(a => string.Equals(a.GameTitle, item.GameTitle, StringComparison.OrdinalIgnoreCase))
            .ToList();

        foreach (Control c in _achPanel.Controls)
            c.Dispose();
        _achPanel.Controls.Clear();

        var unlockedCount = Math.Min(defs.Count > 0 ? defs.Count : mine.Count, mine.Count);
        var totalForStat = defs.Count > 0 ? defs.Count : mine.Count;
        _lblAchStat.Text = totalForStat > 0
            ? $"{mine.Count}/{totalForStat} ({100 * mine.Count / Math.Max(1, totalForStat)}%)"
            : $"{mine.Count} thành tựu";

        void AddRow(string name, string? desc, PlayerAchievementDto? unlocked)
        {
            // T8f: hàng tự vẽ (AchievementRow) — tên/mô tả trái, thanh 160px + % phải, không TableLayout/định vị tuyệt đối.
            var sub = unlocked is not null
                ? $"Đã mở khóa {unlocked.UnlockedAt.ToLocalTime():dd/MM/yyyy}" + (string.IsNullOrWhiteSpace(desc) ? string.Empty : $" · {desc}")
                : "Chưa mở khóa" + (string.IsNullOrWhiteSpace(desc) ? string.Empty : $" · {desc}");
            _achPanel.Controls.Add(new AchievementRow(name, sub, unlocked is not null));
        }

        if (defs.Count == 0 && mine.Count == 0)
        {
            var empty = new Label
            {
                Dock = DockStyle.Top,
                Height = 22,
                Text = "Chưa có thành tích nào cho game này.",
                ForeColor = FrostyTheme.TextMuted,
                BackColor = Color.Transparent,
                Tag = "frosty-transparent"
            };
            _achPanel.Controls.Add(empty);
            return;
        }

        if (defs.Count > 0)
        {
            // Dock.Top: thêm ngược để dòng đầu nằm trên cùng.
            for (var i = defs.Count - 1; i >= 0; i--)
            {
                var unlocked = mine.FirstOrDefault(m => string.Equals(m.Name, defs[i].Name, StringComparison.OrdinalIgnoreCase));
                AddRow(defs[i].Name, defs[i].Description, unlocked);
            }
        }
        else
        {
            for (var i = mine.Count - 1; i >= 0; i--)
                AddRow(mine[i].Name, mine[i].Description, mine[i]);
        }
    }

    // ===== Chơi / Dừng: ghi PlaySession thật =====
    private async Task OnPlayToggleClickedAsync()
    {
        var item = _selected;
        if (item is null) return;

        await this.RunSafeAsync(async () =>
        {
            if (_playingGameId == item.GameId)
            {
                await StopPlayingAsync();
            }
            else
            {
                if (_playingGameId.HasValue)
                    await StopPlayingAsync();
                _playingGameId = item.GameId;
                _playStartedAt = DateTime.Now;
                _btnPlay.Text = "■  DỪNG";
                _playTimer.Start();
                UpdatePlaytimeWhilePlaying();
            }
        });
    }

    private void UpdatePlaytimeWhilePlaying()
    {
        var item = _selected;
        if (item is null || _playingGameId != item.GameId) return;
        var elapsed = DateTime.Now - _playStartedAt;
        if (elapsed < TimeSpan.Zero) elapsed = TimeSpan.Zero;
        _lblPlaytimeStat.Text = $"{FrostyTheme.FormatPlaytime(item.TotalPlayMinutes + (int)elapsed.TotalMinutes)} · đang chơi {elapsed:mm\\:ss}";
    }

    private async Task StopPlayingAsync()
    {
        if (!_playingGameId.HasValue) return;
        var gameId = _playingGameId.Value;
        var started = _playStartedAt;
        var ended = DateTime.Now;
        _playTimer.Stop();
        _playingGameId = null;

        await _libraryService.RecordPlaySessionAsync(gameId, started, ended);

        var mins = Math.Max(0, (int)(ended - started).TotalMinutes);
        var idx = _allLibrary.FindIndex(g => g.GameId == gameId);
        if (idx >= 0)
        {
            _allLibrary[idx] = _allLibrary[idx] with
            {
                TotalPlayMinutes = _allLibrary[idx].TotalPlayMinutes + mins,
                LastPlayedAt = ended.ToUniversalTime()
            };
            var fIdx = _filteredLibrary.FindIndex(g => g.GameId == gameId);
            if (fIdx >= 0)
                _filteredLibrary[fIdx] = _allLibrary[idx];
            if (_selected?.GameId == gameId)
                _selected = _allLibrary[idx];
        }

        _btnPlay.Text = "▶  CHƠI";
        UpdateGameStats();
        UpdateStatus();
    }

    private void UpdateStatus()
    {
        var totalMinutes = _allLibrary.Sum(g => g.TotalPlayMinutes);
        _lblStatus.Text = $"{_allLibrary.Count} game · Đã chơi {FrostyTheme.FormatPlaytime(totalMinutes)}";
    }

    // ===== Ảnh bìa: biến thể library_600x900 / library_hero, fallback cover, cover-crop =====
    private async Task LoadCoverVariantAsync(PictureBox target, string? coverImagePath, string variantFile)
    {
        if (string.IsNullOrWhiteSpace(coverImagePath))
        {
            target.Image?.Dispose();
            target.Image = null;
            return;
        }

        var variant = VariantWebPath(coverImagePath, variantFile);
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

    private void CoverCrop_Paint(object? sender, PaintEventArgs e)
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
                e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                e.Graphics.DrawImage(img, x, y, w, h);
            }
            return;
        }

        // T9 Bước 7 + T9c Bước 3: bìa/banner/icon thiếu ảnh dùng bìa sinh; banner giả chỉ vẽ
        // gradient + chữ đầu lớn (không in tên — tên đã có ngay dưới banner). Nhận diện banner
        // theo chiều cao khổ vẽ (~300px) để bìa dọc/icon vẫn in tên.
        var isBanner = pic.Height >= 250;
        GeneratedCover.Draw(e.Graphics, pic.ClientRectangle, pic.Tag as string, showTitle: !isBanner);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _searchDebounce?.Dispose();
            _playTimer?.Dispose();
            _cache?.Dispose();
            _fontRowBold?.Dispose();
            _fontGameTitle?.Dispose();
            _bannerBox?.Image?.Dispose();
        }
        base.Dispose(disposing);
    }
}
