using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

internal sealed record LibraryView(string Keyword = "", int Filter = 0, int Sort = 0,
    int SelectedId = 0, int Scroll = 0, int ListScroll = 0)
{
    internal bool Narrowed => Filter != 0 || !string.IsNullOrWhiteSpace(Keyword);

    internal List<LibraryItemDto> Results(IEnumerable<LibraryItemDto> games)
    {
        string term = StoreSearch.Normalize(Keyword);
        var items = games.Where(game =>
        {
            bool played = game.LastPlayedAt.HasValue || game.TotalPlayMinutes > 0;
            if ((Filter == 1 && !played) || (Filter == 2 && played)) return false;
            return term.Length == 0 || StoreSearch.Normalize(game.GameTitle).Contains(term);
        });
        var sorted = Sort switch
        {
            1 => items.OrderByDescending(game => game.LastPlayedAt),
            2 => items.OrderByDescending(game => game.TotalPlayMinutes),
            3 => items.OrderByDescending(game => game.PurchasedAt),
            _ => null
        };
        var byTitle = sorted == null
            ? items.OrderBy(game => game.GameTitle, StringComparer.CurrentCultureIgnoreCase)
            : sorted.ThenBy(game => game.GameTitle, StringComparer.CurrentCultureIgnoreCase);
        return byTitle.ThenBy(game => game.GameId).ToList();
    }
}

public partial class LibraryForm : Form
{
    private readonly ILibraryService _libraryService;
    private readonly IAchievementService _achievementService;
    private readonly IGameService _gameService;
    private readonly DebounceTimer _searchDebounce = new(300);
    private readonly ImageCache _cache = new(120);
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

    private readonly Label _lblStatus = new() { Dock = DockStyle.Fill, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
    private readonly FrostyButton _resume = new(secondary: true) { Dock = DockStyle.Fill, Text = "Đang chơi", Visible = false };
    private readonly FrostyButton _store = new(secondary: true) { Dock = DockStyle.Right, Width = 152, Text = "Trang cửa hàng" };
    private StorePicker _filter = null!, _sort = null!;
    private Label _groupHeader = null!;
    private FrostyButton _homeButton = null!;
    private FrostyButton? _quickPlay;
    private int Px(int n) => FrostyTheme.StorePixels(n, DeviceDpi);
    private LibrarySession _session = new();
    private LibraryView? _restore;
    private int _loadVersion;
    private int _selectionVersion;
    private bool _updating;

    private IReadOnlyList<LibraryItemDto> _allLibrary = [];
    private List<LibraryItemDto> _filteredLibrary = [];
    private IReadOnlyList<PlayerAchievementDto> _allAchievements = [];
    private IReadOnlyList<GameDto> _allGames = [];
    private LibraryItemDto? _selected;

    private readonly List<Panel> _leftRows = new();

    private readonly IInGameItemService _items;

    public LibraryForm(
        ILibraryService libraryService,
        IAchievementService achievementService,
        IGameService gameService,
        IGamePackageService packages, IInGameItemService items)
    {
        _items = items;
        _packages = packages;
        _libraryService = libraryService;
        _achievementService = achievementService;
        _gameService = gameService;
        _playTimer.Tick += (_, _) => UpdateElapsedTime();

        InitializeComponents();
        Load += async (s, e) =>
        {
            _session.Finished += GameFinished;
            _session.Downloads.Changed += DownloadChanged;
            await OnRefreshClickedAsync();
        };
    }

    private Panel BuildToolbar()
    {
        var bar = new TableLayoutPanel
        {
            Dock = DockStyle.Top, Height = 48, Padding = new Padding(8, 5, 8, 5),
            RowCount = 1, ColumnCount = 5, BackColor = FrostyTheme.PanelSoft
        };
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 148));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 174));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 138));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 114));

        StorePicker Picker(string label, params string[] choices)
        {
            var picker = new StorePicker(label)
            {
                Dock = DockStyle.Fill, Tag = FrostyTheme.StoreStyled, Font = FrostyTheme.BodyFont
            };
            picker.SetItems(choices);
            picker.Changed += () => { _selected = null; ApplyFilter(); };
            return picker;
        }

        _filter = Picker("Lọc thư viện", "Tất cả game", "Đã chơi", "Chưa chơi");
        _sort = Picker("Sắp xếp theo", "Tên A – Z", "Chơi gần đây", "Thời gian chơi", "Mới mua");
        var refresh = new FrostyButton { Text = "Làm mới", Dock = DockStyle.Fill };
        refresh.Click += async (_, _) => await OnRefreshClickedAsync();
        _resume.Click += async (_, _) =>
        {
            if (_allLibrary.FirstOrDefault(g => g.GameId == _session.GameId) is not { } current) return;
            _txtSearch.Clear();
            _filter.SelectIndex(0);
            ApplyFilter();
            await SelectGameAsync(current);
        };
        bar.Controls.Add(_filter, 0, 0);
        bar.Controls.Add(_sort, 1, 0);
        bar.Controls.Add(_lblStatus, 2, 0);
        bar.Controls.Add(_resume, 3, 0);
        bar.Controls.Add(refresh, 4, 0);
        return bar;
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

        var refreshBar = BuildToolbar();
        var left = BuildLeftColumn();
        BuildRightArea();

        Controls.Add(_rightScroll);
        Controls.Add(left);
        Controls.Add(refreshBar);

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
            Width = 250, Tag = FrostyTheme.StoreStyled,
            BackColor = FrostyTheme.DetailBackdrop,
            Padding = new Padding(10)
        };

        _txtSearch = new TextBox
        {
            Dock = DockStyle.Top,
            PlaceholderText = "Tìm trong thư viện…",
            BackColor = FrostyTheme.StoreSearch, ForeColor = FrostyTheme.Text,
            BorderStyle = BorderStyle.None, Font = FrostyTheme.BodyFont,
            Height = 28
        };
        _txtSearch.TextChanged += (s, e) =>
            _searchDebounce.Debounce(() =>
            {
                if (IsDisposed) return;
                _selected = null;
                ApplyFilter();
            });

        _homeButton = new FrostyButton { Text = "Trang chủ", Dock = DockStyle.Top, Height = 32, Margin = new Padding(0, 8, 0, 0) };
        _homeButton.Click += (_, _) =>
        {
            _txtSearch.Clear();
            _filter.SelectIndex(0);
            ShowHome();
            ApplyFilter();
        };
        var searchBox = new Panel { Dock = DockStyle.Top, Height = 46, Padding = new Padding(10, 10, 10, 6),
            BackColor = FrostyTheme.StoreSearch };
        searchBox.Controls.Add(_txtSearch);

        _groupHeader = new Label
        {
            Dock = DockStyle.Top,
            Height = 40,
            Margin = new Padding(0, 8, 0, 0),
            Text = "GAME CỦA BẠN",
            Font = FrostyTheme.StoreText(DeviceDpi).SmallBold,
            ForeColor = FrostyTheme.TextMuted,
            BackColor = FrostyTheme.PanelSoft,
            TextAlign = ContentAlignment.MiddleLeft
        };

        _leftList = new DarkScrollPanel { Dock = DockStyle.Fill, BackColor = FrostyTheme.PanelSoft, Padding = new Padding(0, 6, 4, 0) };

        // Dock.Top xếp ngược thứ tự thêm: thêm từ dưới lên trên.
        left.Controls.Add(_leftList);
        left.Controls.Add(_groupHeader);
        left.Controls.Add(searchBox);
        left.Controls.Add(_homeButton);
        return left;
    }

    // ===== Vùng phải: cuộn chứa trang chủ / trang game / trạng thái trống =====
    private void BuildRightArea()
    {
        _rightScroll = new DarkScrollPanel { Dock = DockStyle.Fill, BackColor = FrostyTheme.Page };
        _rightScroll.Resize += (s, e) => LayoutRight();
        _rightScroll.Tag = FrostyTheme.StoreStyled;
        _rightScroll.BackColor = FrostyTheme.Panel;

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
        _homePanel = new BufferedPanel
        {
            Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = FrostyTheme.Panel, Padding = new Padding(20, 4, 20, 18)
        };
        _suggFlow = new BufferedFlowLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = FrostyTheme.Panel
        };
        _recentFlow = new BufferedFlowLayoutPanel { Dock = DockStyle.Top, WrapContents = false };
        _gridFlow = new BufferedFlowLayoutPanel { Dock = DockStyle.Top };
        _gridFlow.BackColor = _recentFlow.BackColor = FrostyTheme.Panel;
        _gridFlow.SizeChanged += (_, _) => ArrangeShelves();
        _recentFlow.SizeChanged += (_, _) => ArrangeShelves();
        _lblRecentHeader = SectionHeader("Chơi gần đây");
        _lblAllHeader = SectionHeader("Tất cả trò chơi");
        _lblSuggHeader = SectionHeader("Gợi ý cho bạn");
        _homePanel.Controls.AddRange([_suggFlow, _lblSuggHeader, _gridFlow, _lblAllHeader, _recentFlow, _lblRecentHeader]);
    }

    private bool _sizingShelves;
    private void ArrangeShelves()
    {
        if (_sizingShelves || _gridFlow == null || _recentFlow == null) return;
        _sizingShelves = true;
        try
        {
            int gap = Px(14);
            foreach (var flow in new[] { _recentFlow, _gridFlow })
            {
                int n = flow.Controls.Count, width = flow.ClientSize.Width;
                if (width < Px(300) || n == 0) continue;
                bool recent = flow == _recentFlow;
                int columns = recent ? n : Math.Clamp((width + gap) / (Px(140) + gap), 1, 8);
                if (!recent && n < columns && n >= 4) columns = n;
                int space = width - (columns - 1) * gap;
                int cardWidth = recent ? Math.Min(Px(196), space / (n + 2)) : Math.Min(Px(212), space / columns);
                int height = recent ? Math.Max(Px(220), cardWidth * 3 / 2 + Px(55)) : cardWidth * 3 / 2 + Px(34);
                flow.SuspendLayout();
                for (int i = 0; i < n; i++)
                {
                    var card = flow.Controls[i];
                    int w = recent && i == 0 ? Math.Min(Px(980), space - cardWidth * (n - 1)) : cardWidth;
                    card.Margin = new Padding(0, 0, i % columns == columns - 1 ? 0 : gap, gap);
                    card.Size = new Size(w, height);
                }
                flow.Height = ((n + columns - 1) / columns) * (height + gap);
                flow.ResumeLayout(true);
            }
        }
        finally { _sizingShelves = false; }
    }

    private Label SectionHeader(string text) => new()
    {
        Dock = DockStyle.Top,
        Height = Px(48),
        Margin = new Padding(0, 10, 0, 2),
        Text = text,
        Font = FrostyTheme.StoreText(DeviceDpi).Price,
        ForeColor = FrostyTheme.StoreWhite,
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
        var strip = new TableLayoutPanel
        {
            Dock = DockStyle.Top, Height = 86, RowCount = 1, ColumnCount = 4,
            BackColor = FrostyTheme.PanelSoft, Padding = new Padding(4, 7, 4, 7)
        };
        foreach (float width in new[] { 21f, 27f, 27f, 25f })
            strip.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, width));
        _btnPlay = new FrostyButton(primary: true, buy: true)
        {
            Text = "▶  CHƠI", Dock = DockStyle.Fill, Margin = new Padding(4, 8, 4, 8),
            Font = FrostyTheme.SectionTitleFont
        };
        _btnPlay.Click += async (_, _) => await OnPlayToggleClickedAsync();
        strip.Controls.Add(_btnPlay, 0, 0);
        strip.Controls.Add(CreateStatBox("LẦN CHƠI CUỐI", out _lblLastPlayed), 1, 0);
        strip.Controls.Add(CreateStatBox("THỜI GIAN CHƠI", out _lblPlaytimeStat), 2, 0);
        strip.Controls.Add(CreateStatBox("THÀNH TỰU", out _lblAchStat), 3, 0);

        _lblGameTitle = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(0, 4, 0, 0),
            Text = "Chưa chọn game",
            Font = FrostyTheme.StoreText(DeviceDpi).LongTitle,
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
        _bannerBox.Disposed += (_, _) => _bannerBox.Image?.Dispose();

        // Dock.Top xếp ngược thứ tự thêm: thêm từ dưới lên trên.
        _gamePanel.Controls.Add(_lblInfo);
        _gamePanel.Controls.Add(infoHeader);
        _gamePanel.Controls.Add(_achPanel);
        _gamePanel.Controls.Add(achHeader);
        _gamePanel.Controls.Add(BuildPackageBar());
        _gamePanel.Controls.Add(strip);
        var heading = new Panel { BackColor = FrostyTheme.DetailSide, Dock = DockStyle.Top, Height = 58, Padding = new Padding(14, 10, 10, 10) };
        _store.Click += (_, _) => { if (_selected != null) OpenSuggestionDetail(_selected.GameId); };
        heading.Controls.Add(_lblGameTitle);
        var items = new FrostyButton(secondary: true) { Text = "Vật phẩm", Dock = DockStyle.Right, Width = 112 };
        items.Click += async (_, _) =>
        {
            if (_selected is not { } game) return;
            using var dialog = new Shared.GameItemsForm(_items, game.GameId, game.GameTitle, manage: false);
            dialog.ShowDialog(this);
            if (!IsDisposed && TopLevelControl is Main.MainForm main) await main.LoadWalletBalanceAsync();
        };
        heading.Controls.Add(items);
        heading.Controls.Add(_manage);
        heading.Controls.Add(_store);
        _manage.Click += async (_, _) =>
        {
            if (_selected is not { } game || _transfer != null || _session.GameId == game.GameId) return;
            using var dialog = new GameStorageForm(game.GameId, game.GameTitle, _packages);
            _session.ManagingGame = game.GameId;
            try
            {
                dialog.ShowDialog(this);
                if (!IsDisposed) await this.RunSafeAsync(() => LoadPackageAsync(game.GameId, _selectionVersion));
            }
            finally { _session.ManagingGame = null; }
        };
        _gamePanel.Controls.Add(heading);
        _gamePanel.Controls.Add(_bannerBox);
    }

    private Panel CreateStatBox(string caption, out Label valueLabel)
    {
        var box = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = FrostyTheme.Panel,
            Padding = new Padding(6, 5, 6, 5)
        };
        var cap = new Label
        {
            Dock = DockStyle.Top,
            Height = 20,
            AutoEllipsis = true,
            Text = caption,
            Font = FrostyTheme.StoreText(DeviceDpi).SmallBold,
            ForeColor = FrostyTheme.TextMuted,
            BackColor = FrostyTheme.Panel
        };
        valueLabel = new Label
        {
            Dock = DockStyle.Fill,
            Text = "—",
            Font = FrostyTheme.HeaderFont,
            ForeColor = FrostyTheme.Accent,
            BackColor = FrostyTheme.Panel,
            AutoEllipsis = true,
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
        if (_rightScroll is null || _bannerBox is null) return;
        var w = Math.Max(320, _rightScroll.ClientSize.Width);
        _bannerBox.Height = Math.Clamp(w * 3 / 10, Px(185), Px(380));
        _homePanel.Width = w;
        _gamePanel.Width = w;
        _emptyPanel.Width = w;
        UpdateInfoHeight();
    }

    private void UpdateInfoHeight()
    {
        if (_lblInfo is null || _gamePanel is null) return;
        var width = Math.Max(120, _gamePanel.ClientSize.Width - _gamePanel.Padding.Horizontal);
        if (width <= 120 || string.IsNullOrEmpty(_lblInfo.Text))
        {
            _lblInfo.Height = 20;
            return;
        }
        var measured = TextRenderer.MeasureText(_lblInfo.Text, _lblInfo.Font, new Size(width, int.MaxValue),
            TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
        _lblInfo.Height = measured.Height + 4;
    }

    // ===== Tải dữ liệu + lọc + dựng danh sách trái / trang chủ =====
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal int? InitialGameId { get; set; }
    internal LibraryView CaptureView() => _restore ?? new LibraryView(
        _txtSearch.Text, _filter.Index, _sort.Index, _selected?.GameId ?? InitialGameId ?? 0,
        -_rightScroll.AutoScrollPosition.Y, -_leftList.AutoScrollPosition.Y);

    internal void Restore(LibrarySession session, LibraryView view)
    {
        _session = session;
        _restore = view;
        _txtSearch.Text = view.Keyword;
        _searchDebounce.Cancel();
        _filter.SelectIndex(view.Filter);
        _sort.SelectIndex(view.Sort);
    }

    private async Task OnRefreshClickedAsync()
    {
        if (_session.Saving) return;
        int version = ++_loadVersion;
        bool Stale() => IsDisposed || Disposing || version != _loadVersion;
        await this.RunSafeAsync(async () =>
        {
            var items = await _libraryService.GetMyLibraryAsync();
            if (Stale()) return;
            IReadOnlyList<PlayerAchievementDto> achievements;
            try { achievements = await _achievementService.GetMyAchievementsAsync(); }
            catch { achievements = []; }
            if (Stale()) return;
            IReadOnlyList<GameDto> games;
            try { games = await _gameService.GetAllVisibleAsync(); }
            catch { games = []; }
            if (Stale()) return;

            var view = CaptureView();
            _restore = null;
            InitialGameId = null;
            _allLibrary = items;
            _allAchievements = achievements;
            _allGames = games;
            _selected = _allLibrary.FirstOrDefault(item => item.GameId == view.SelectedId);
            ApplyFilter();
            if (_selected is { } game)
                await SelectGameAsync(game);
            if (Stale() || (_selected?.GameId ?? 0) != view.SelectedId) return;
            _rightScroll.AutoScrollPosition = new Point(0, view.Scroll);
            _leftList.AutoScrollPosition = new Point(0, view.ListScroll);
        });
    }

    private void ApplyFilter()
    {
        _searchDebounce.Cancel();
        _restore = null;
        var view = CaptureView();
        _filteredLibrary = view.Results(_allLibrary);
        if (_selected != null && !_filteredLibrary.Any(g => g.GameId == _selected.GameId))
            _selected = null;

        _groupHeader.Text = $"TRÒ CHƠI  ({_filteredLibrary.Count})";
        _leftList.SuspendLayout();
        _homePanel.SuspendLayout();
        try
        {
            BuildLeftRows();
            BuildHome(view.Narrowed);
        }
        finally
        {
            _leftList.ResumeLayout(true);
            _homePanel.ResumeLayout(true);
            ArrangeShelves();
        }
        if (_selected == null) ShowHome();
        UpdateStatus();
    }

    private void BuildLeftRows()
    {
        foreach (var row in _leftRows) row.Dispose();
        _leftRows.Clear();

        // Thêm ngược để dòng đầu tiên nằm trên cùng (Dock.Top).
        for (var i = _filteredLibrary.Count - 1; i >= 0; i--)
        {
            var item = _filteredLibrary[i];
            var row = new Panel
            {
                Dock = DockStyle.Top,
                Height = Px(36),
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
                Font = (_selected?.GameId == item.GameId) ? FrostyTheme.HeaderFont : FrostyTheme.UiFont,
                ForeColor = (_selected?.GameId == item.GameId) ? Color.White : FrostyTheme.Text,
                BackColor = Color.Transparent,
                AutoEllipsis = true,
                Tag = item.GameId
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.FlatAppearance.MouseOverBackColor = FrostyTheme.Panel;
            btn.FlatAppearance.MouseDownBackColor = FrostyTheme.AccentDark;
            btn.UseMnemonic = false;
            btn.Click += async (_, _) => await SelectGameAsync(item);

            var icon = new PictureBox
            {
                Location = new Point(8, 7),
                Size = new Size(24, 24),
                SizeMode = PictureBoxSizeMode.Normal,
                BackColor = FrostyTheme.PanelSoft,
                Tag = item.GameTitle
            };
            icon.Paint += CoverCrop_Paint;
            icon.Disposed += (_, _) => icon.Image?.Dispose();

            row.Controls.Add(btn);
            row.Controls.Add(icon);
            icon.BringToFront();
            icon.Cursor = Cursors.Hand;
            icon.Click += (_, _) => btn.PerformClick();

            _leftRows.Add(row);
            _leftList.Content.Controls.Add(row);
            _ = LoadCoverVariantAsync(icon, item.CoverImagePath, "cover.jpg");
        }
    }

    private void BuildHome(bool narrowed)
    {
        _quickPlay = null;
        ClearFlow(_recentFlow);
        ClearFlow(_gridFlow);
        ClearFlow(_suggFlow);

        List<LibraryItemDto> recent = narrowed ? [] : _filteredLibrary
            .Where(g => _session.GameId == g.GameId || g.LastPlayedAt.HasValue || g.TotalPlayMinutes > 0)
            .OrderByDescending(g => _session.GameId == g.GameId)
            .ThenByDescending(g => g.LastPlayedAt ?? DateTime.MinValue)
            .ThenByDescending(g => g.TotalPlayMinutes)
            .Take(4)
            .ToList();

        _lblRecentHeader.Visible = recent.Count > 0;
        _recentFlow.Visible = recent.Count > 0;
        foreach (var item in recent)
            _recentFlow.Controls.Add(BuildTile(item, true, item == recent[0]));

        _lblAllHeader.Visible = true;
        _lblAllHeader.Text = _filteredLibrary.Count == 0
            ? "Không có game phù hợp. Hãy đổi bộ lọc hoặc từ khóa."
            : $"{(narrowed ? "Kết quả" : "Tất cả trò chơi")}  ({_filteredLibrary.Count})";
        _gridFlow.Visible = _filteredLibrary.Count > 0;
        foreach (var item in _filteredLibrary)
            _gridFlow.Controls.Add(BuildTile(item));

        var suggestions = narrowed ? [] : BuildSuggestions();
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
        while (flow.Controls.Count > 0)
            flow.Controls[^1].Dispose();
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

    private Control BuildTile(LibraryItemDto item, bool recent = false, bool featured = false)
    {
        var tile = new LibraryTile(item, _cache, recent, featured);
        tile.Click += async (_, _) => await SelectGameAsync(item);
        if (!featured) return tile;

        var host = new BufferedPanel { BackColor = FrostyTheme.DetailSide };
        tile.Dock = DockStyle.Fill;
        var play = new FrostyButton(primary: true, buy: true)
        {
            Text = _session.GameId == item.GameId ? "Đang chơi" : "▶  CHƠI",
            Size = new Size(Px(148), Px(40)), AccessibleName = $"Chơi {item.GameTitle}"
        };
        _quickPlay = play;
        play.Tag = item.GameId;
        host.Controls.AddRange([play, tile]);
        host.Resize += (_, _) => play.Location = new Point(Px(20), host.Height - play.Height - Px(16));
        play.Click += async (_, _) =>
        {
            await SelectGameAsync(item);
            if (!IsDisposed && _selected?.GameId == item.GameId && !_session.GameId.HasValue && !play.IsDisposed)
                await OnPlayToggleClickedAsync();
        };
        return host;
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
    private void HighlightSelection()
    {
        _homeButton.ForeColor = _selected == null ? FrostyTheme.Accent : FrostyTheme.Text;
        foreach (var row in _leftRows)
        {
            var button = row.Controls.OfType<Button>().First();
            bool active = Equals(button.Tag, _selected?.GameId);
            row.BackColor = active ? FrostyTheme.AccentDark : Color.Transparent;
            button.Font = active ? FrostyTheme.HeaderFont : FrostyTheme.UiFont;
            button.ForeColor = active ? Color.White : FrostyTheme.Text;
        }
    }

    private void ShowHome()
    {
        ++_selectionVersion;
        _transfer?.Cancel();
        _selected = null;
        if (_quickPlay is { } play)
            play.Text = !_session.GameId.HasValue ? "▶  CHƠI" :
                Equals(play.Tag, _session.GameId) ? "Đang chơi" : "Mở trò chơi";
        HighlightSelection();
        _gamePanel.Visible = false;
        _homePanel.Visible = _allLibrary.Count > 0;
        ArrangeShelves();
        _emptyPanel.Visible = _allLibrary.Count == 0;
        _rightScroll.AutoScrollPosition = Point.Empty;
    }

    private async Task SelectGameAsync(LibraryItemDto item)
    {
        await this.RunSafeAsync(async () =>
        {
            int version = ++_selectionVersion;
            _transfer?.Cancel();
            _packageState = null;
            _selected = item;
            HighlightSelection();
            _homePanel.Visible = false;
            _emptyPanel.Visible = false;
            _gamePanel.Visible = true;
            _rightScroll.AutoScrollPosition = Point.Empty;
            ShowGamePage(item);
            await Task.WhenAll(LoadPackageAsync(item.GameId, version), LoadAchievementsAsync(item, version));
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
        _store.Enabled = game != null;
        var lines = new List<string>();
        var publisher = FrostyTheme.DisplayPublisher(game?.PublisherName ?? item.PublisherName, null);
        if (!string.IsNullOrWhiteSpace(publisher)) lines.Add($"Nhà phát hành: {publisher}");
        if (game is not null && game.GenreNames.Count > 0) lines.Add($"Thể loại: {string.Join(", ", game.GenreNames)}");
        lines.Add($"Ngày mua: {item.PurchasedAt.ToLocalTime():dd/MM/yyyy} · Giá đã mua: {FrostyTheme.FormatPrice(item.PurchasePrice)}");
        if (!string.IsNullOrWhiteSpace(game?.Description))
            lines.Add(game.Description.Length > 400 ? game.Description[..400] + "…" : game.Description);
        _lblInfo.Text = string.Join("\r\n", lines);

        UpdateGameStats(item);
        RefreshGameActions();
        UpdateInfoHeight();
    }

    private void UpdateGameStats(LibraryItemDto? item = null)
    {
        item ??= _selected;
        if (item is null) return;

        _lblLastPlayed.Text = item.LastPlayedAt.HasValue
            ? item.LastPlayedAt.Value.ToLocalTime().ToString("dd/MM/yyyy")
            : "Chưa chơi";
        _lblPlaytimeStat.Text = FrostyTheme.FormatPlaytime(item.TotalPlayMinutes);
    }

    private async Task LoadAchievementsAsync(LibraryItemDto item, int version)
    {
        _lblAchStat.Text = "…";
        while (_achPanel.Controls.Count > 0) _achPanel.Controls[^1].Dispose();
        IReadOnlyList<AchievementDto> defs;
        try { defs = await _achievementService.GetByGameAsync(item.GameId); }
        catch { defs = []; }

        if (IsDisposed || version != _selectionVersion) return;
        var mine = _allAchievements
            .Where(a => string.Equals(a.GameTitle, item.GameTitle, StringComparison.OrdinalIgnoreCase))
            .ToList();

        var byId = new Dictionary<int, PlayerAchievementDto>();
        foreach (var achievement in mine) byId.TryAdd(achievement.AchievementId, achievement);
        int unlockedCount = defs.Count > 0 ? defs.Count(d => byId.ContainsKey(d.Id)) : mine.Count;
        var totalForStat = defs.Count > 0 ? defs.Count : mine.Count;
        _lblAchStat.Text = totalForStat > 0
            ? $"{unlockedCount}/{totalForStat} ({100 * unlockedCount / totalForStat}%)"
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
                AddRow(defs[i].Name, defs[i].Description, byId.GetValueOrDefault(defs[i].Id));
            }
        }
        else
        {
            for (var i = mine.Count - 1; i >= 0; i--)
                AddRow(mine[i].Name, mine[i].Description, mine[i]);
        }
    }

    // ===== Chơi / Dừng: ghi PlaySession thật =====
    private async Task OnPlayToggleClickedAsync(bool useInstalled = false)
    {
        if (_selected is not { } item || _updating || _session.Saving || _transfer != null ||
            _session.Downloads.Find(item.GameId)?.Busy == true) return;
        if (_session.Running)
        {
            if (_session.GameId != item.GameId || !_session.RequestClose())
                MessageBox.Show(this, "Hãy đóng trò chơi đang chạy trước.", "Thư viện");
            return;
        }
        if (_session.GameId != item.GameId)
        {
            if (_packageState == null) return;
            if (useInstalled && _packageState.Installed == null) return;
            if (!useInstalled && _packageState is { Available: not null, Current: false })
            {
                await TransferAsync(install: true);
                return;
            }
        }
        _updating = true;
        _btnPlay.Enabled = false;
        try
        {
            await this.RunSafeAsync(async () =>
            {
                bool stopping = _session.GameId == item.GameId;
                if (_session.GameId != null)
                {
                    await _session.StopAsync(_libraryService);
                    if (IsDisposed || !Enabled) return;
                    _playTimer.Stop();
                    UpdateStatus();
                    await OnRefreshClickedAsync();
                }
                if (!stopping && !IsDisposed && Enabled && _selected?.GameId == item.GameId)
                {
                    System.Diagnostics.Process? process = null;
                    if (_packageState == null || (useInstalled && _packageState.Installed == null)) return;
                    if (_packageState.Installed != null)
                    {
                        var executable = await _packages.GetLaunchPathAsync(item.GameId);
                        if (IsDisposed || _selected?.GameId != item.GameId) return;
                        process = StartProgram(executable);
                    }
                    _session.Start(item.GameId);
                    if (process != null) _ = _session.TrackAsync(process, _libraryService);
                    UpdateStatus();
                }
            });
        }
        finally
        {
            _updating = false;
            if (!IsDisposed)
            {
                _btnPlay.Enabled = true;
                UpdateGameStats();
                RefreshGameActions();
            }
        }
    }

    private void RefreshGameActions()
    {
        if (_selected == null) return;
        RenderPackage(_session.GameId == _selected.GameId);
        UpdateElapsedTime();
    }

    private void UpdateElapsedTime()
    {
        if (_selected is not { } item || _session.GameId != item.GameId) return;
        var elapsed = DateTime.UtcNow - _session.StartedUtc;
        if (elapsed < TimeSpan.Zero) elapsed = TimeSpan.Zero;
        _lblLastPlayed.Text = $"{(int)elapsed.TotalHours:00}:{elapsed:mm\\:ss}";
        _lblPlaytimeStat.Text = FrostyTheme.FormatPlaytime(item.TotalPlayMinutes + (int)elapsed.TotalMinutes);
    }

    private void UpdateStatus()
    {
        var totalMinutes = _allLibrary.Sum(g => g.TotalPlayMinutes);
        _lblStatus.Text = $"{_filteredLibrary.Count}/{_allLibrary.Count} game  ·  Tổng thời gian chơi {FrostyTheme.FormatPlaytime(totalMinutes)}";
        _playTimer.Enabled = _session.GameId.HasValue;
        _resume.Visible = _session.GameId.HasValue;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (TopLevel) _session.FinishBeforeClose(this, e, () => _session.StopAsync(_libraryService));
    }

    // ===== Ảnh bìa: biến thể library_600x900 / library_hero, fallback cover, cover-crop =====
    private async Task LoadCoverVariantAsync(PictureBox target, string? coverImagePath, string variantFile)
    {
        if (string.IsNullOrWhiteSpace(coverImagePath))
        {
            await _cache.LoadIntoAsync(target, null);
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
            e.Graphics.Clear(pic.BackColor);
            FrostyTheme.DrawStoreImage(e.Graphics, pic.Image, pic.ClientRectangle);
            return;
        }

        // Banner đã có tiêu đề riêng.
        var isBanner = pic == _bannerBox;
        GeneratedCover.Draw(e.Graphics, pic.ClientRectangle, pic.Tag as string, showTitle: !isBanner);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _session.Finished -= GameFinished;
            _session.Downloads.Changed -= DownloadChanged;
            if (TopLevel) _session.Downloads.Dispose();
            _transfer?.Cancel();
            _searchDebounce?.Dispose();
            _playTimer?.Dispose();
            _cache?.Dispose();
            ++_loadVersion;
            ++_selectionVersion;
        }
        base.Dispose(disposing);
    }
}
