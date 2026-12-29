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
    private readonly Dictionary<int, IReadOnlyList<AchievementDto>> _achievementDefinitions = [];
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
        // F5 không được chọn lại game và hủy bước cài đặt đang chạy.
        if (_session.Saving || _transfer != null) return;
        int version = ++_loadVersion;
        bool Stale() => IsDisposed || Disposing || version != _loadVersion || _transfer != null;
        await this.RunSafeAsync(async () =>
        {
            var items = await _libraryService.GetMyLibraryAsync();
            if (Stale()) return;
            IReadOnlyList<PlayerAchievementDto> achievements;
            try { achievements = await _achievementService.GetMyAchievementsAsync(); }
            catch (Exception ex)
            {
                Serilog.Log.Warning(ex, "Không đọc được thành tựu trong thư viện");
                achievements = [];
            }
            if (Stale()) return;
            IReadOnlyList<GameDto> games;
            try { games = await _gameService.GetAllVisibleAsync(); }
            catch (Exception ex)
            {
                Serilog.Log.Warning(ex, "Không đọc được danh sách game để gợi ý");
                games = [];
            }
            if (Stale()) return;

            var view = CaptureView();
            _restore = null;
            InitialGameId = null;
            _allLibrary = items;
            _allAchievements = achievements;
            _achievementDefinitions.Clear();
            _allGames = games;
            _selected = _allLibrary.FirstOrDefault(item => item.GameId == view.SelectedId);
            ApplyFilter();
            if (_selected is { } game)
                await LoadGamePageAsync(game);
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
        try
        {
            BuildLeftRows();
        }
        finally
        {
            _leftList.ResumeLayout(true);
        }
        if (_selected == null) ShowHome();
        UpdateStatus();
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
