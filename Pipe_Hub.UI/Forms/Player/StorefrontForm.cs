using Microsoft.Extensions.DependencyInjection;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;
using static Pipe_Hub.UI.Controls.StorePromotion;

namespace Pipe_Hub.UI.Forms.Player;

internal sealed record HomeView(int FeaturedId, string Chart, bool IncludeFree, int Scroll, string Keyword);

/// <summary>Trang chủ cửa hàng. Mở InitializeComponents để xem thứ tự các khối.</summary>
public partial class StorefrontForm : Form
{
    private HomeView? _restore;
    private int _loadVersion;
    internal HomeView CaptureView() => _restore ?? new HomeView(_heroGame?.Id ?? 0, _tabsGames.ActiveGroup,
        _tabsGames.IncludeFree, -_pageScroll.AutoScrollPosition.Y, _txtSearch.Text);
    internal void Restore(HomeView view)
    {
        _restore = view;
        _txtSearch.Text = view.Keyword;
        _debounce.Cancel();
    }
    private readonly IGameService _gameService;
    private readonly IReviewService _reviewService;
    private readonly IWishlistService _wishlistService;
    private readonly ICartService _cartService;
    private readonly ILibraryService _libraryService;
    private readonly ImageCache _cache = new(ImageCacheCapacity);
    private const int ImageCacheCapacity = 200;
    private readonly IServiceProvider _serviceProvider;
    private readonly DebounceTimer _debounce = new(300);

    private TextBox _txtSearch = null!;
    private PictureBox _heroArt = null!;
    private HeroTitleLabel _lblHeroTitle = null!;
    private ReviewBadge _badgeHeroReviews = null!;
    private Label _lblHeroMeta = null!;
    private readonly PictureBox[] _thumbBoxes = new PictureBox[4];
    private Label _lblHeroRank = null!;
    private Label _lblHeroBadge = null!;
    private Label _lblHeroOldPrice = null!;
    private Label _lblHeroFinalPrice = null!;
    private Button _btnHero = null!;
    // FINAL mục B (Đợt A): bộ lọc + lưới thẻ cũ đã chuyển sang ExploreForm;
    private StoreCountButton _btnWishlistNav = null!;
    private StoreCountButton _btnCartNav = null!;
    private StatusStrip _statusStrip = null!;
    private ToolStripStatusLabel _lblCount = null!;

    private List<GameDto> _games = new();
    private GameDto? _heroGame;
    private readonly List<(string Mode, Button Button)> _storefrontTabs = new();
    private string _activeSubnav = "all";
    private List<GameDto> _featuredGames = new();
    private int _featuredIndex;
    private System.Windows.Forms.Timer? _carouselTimer;
    private Panel _heroPanel = null!;
    private Panel _heroInner = null!;
    private Panel _heroInfo = null!;
    private TableLayoutPanel _heroThumbs = null!;
    private Button _btnPrevHero = null!;
    private Button _btnNextHero = null!;
    private readonly List<string> _heroShots = new();
    private DealsGridControl _dealsGrid = null!;
    // Đợt B: rail Gợi ý + rail Bạn đã chơi + cụm 3 tab kèm xem trước (thứ tự dưới lưới Ưu đãi).
    private BufferedPanel _campaign = null!;
    private StoreCampaign _campaignArt = null!;
    private DealsGridControl _posters = null!;
    private readonly PosterDetails _posterDetails = new();
    private StoreLinks _storeLinks = null!;
    private bool _addingPoster;
    private BufferedPanel _deepShelf = null!;
    private DealsGridControl _deepGrid = null!;
    private Label _deepTitle = null!;
    private Label _deepSubtitle = null!;
    private Button _allDeepDeals = null!;
    private StoreGenreStrip _genres = null!;
    private CapsuleRailControl _budget = null!;
    private CapsuleRailControl _wishlistDeals = null!;
    private CapsuleRailControl _railRecommended = null!;
    private CapsuleRailControl _railBecause = null!;
    private GamesTabControl _tabsGames = null!;
    private BufferedPanel _pageScroll = null!;
    private BufferedPanel _pageContent = null!;
    private Panel _offersInner = null!;
    private Panel _offersPanel = null!;
    private Panel _priceBlock = null!;
    private Panel _heroBottomPanel = null!;
    private Panel _dotsPanel = null!;
    private readonly List<Label> _dotLabels = new();
    private Label _featuredHeading = null!;
    private Panel _offersHeader = null!;
    private Button _exploreDeals = null!;
    private Label _offersHeading = null!;
    private bool _layingOut;
    private readonly System.Windows.Forms.Timer _scrollPaint = new() { Interval = 32 };

    private readonly HoverTrailerPlayer _trailer = new();
    private readonly System.Windows.Forms.Timer _hoverWatch = new() { Interval = 100 };
    private readonly GameHoverInfo _hoverInfo = new();
    private readonly System.Windows.Forms.Timer _hoverInfoTimer = new() { Interval = 300 };
    private GameDto? _hoverCellGame;
    private Control? _hoverSource;
    private Rectangle _hoverCellRectScreen;

    private readonly BufferedPanel _suggestions = new()
    {
        Visible = false, BackColor = FrostyTheme.SearchToolbar, Tag = FrostyTheme.StoreStyled
    };
    private StoreSearch? _searchIndex;
    private int _suggestionIndex = -1;

    public StorefrontForm(IGameService gameService, IReviewService reviewService,
        IServiceProvider serviceProvider, IWishlistService wishlistService,
        ICartService cartService, ILibraryService libraryService)
    {
        _gameService = gameService;
        _reviewService = reviewService;
        _serviceProvider = serviceProvider;
        _wishlistService = wishlistService;
        _cartService = cartService;
        _libraryService = libraryService;
        _carouselTimer = new System.Windows.Forms.Timer { Interval = 6000 };
        _carouselTimer.Tick += (_, _) =>
        {
            if (Visible && _pageContent.Top + _heroPanel.Bottom > 0 &&
                _pageContent.Top + _heroPanel.Top < _pageScroll.ClientSize.Height &&
                !_heroPanel.ClientRectangle.Contains(_heroPanel.PointToClient(Cursor.Position)))
                StepFeatured(1);
        };
        DoubleBuffered = true;
        InitializeComponents();
        SizeChanged += (s, e) => LayoutPageContent();
        DpiChangedAfterParent += (_, _) => LayoutPageContent();
        Load += async (s, e) => await LoadGamesAsync();
        Shown += (s, e) =>
        {
            try { _txtSearch.Focus(); } catch { /* ô tìm luôn tồn tại trên subnav */ }
            if (_restore == null && _games.Count == 0) _pageScroll.AutoScrollPosition = Point.Empty;
        };
    }

    private static Label StoreLabel(string text, Font font, Color color) => new()
    {
        Text = text, Font = font, ForeColor = color, BackColor = Color.Transparent,
        AutoSize = false, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false
    };

    private void InitializeComponents()
    {
        Text = "Trang chủ cửa hàng";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(1280, 800);
        MinimumSize = new Size(760, 380);
        WindowState = FormWindowState.Maximized;
        Font = FrostyTheme.UiFont;
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;

        var subnav = BuildStoreBar();
        BuildCampaign();
        BuildShelves();
        BuildGameTabs();
        BuildScrollArea();

        Controls.Add(_pageScroll);
        Controls.Add(subnav);
        Controls.Add(_statusStrip);
        Paint += (s, e) => FrostyTheme.PaintPageGradient(this, e);
        LayoutPageContent();

        ConfigurePreviews();
        ConfigureSuggestions();
        FrostyTheme.ApplyAll(this);
        MakeScrollBackgroundsSolid();
        this.RegisterShortcut(Keys.Control | Keys.F, () => _txtSearch.Focus());
        this.RegisterShortcut(Keys.F5, async () => await LoadGamesAsync());
    }

    private void ConfigurePreviews()
    {
        _hoverWatch.Tick += (_, _) =>
        {
            if (!StillHovering()) HideHoverPreview();
        };
        _hoverInfoTimer.Tick += (_, _) =>
        {
            _hoverInfoTimer.Stop();
            if (!StillHovering() || _hoverCellGame is not { } game || _hoverSource is not { } source)
            {
                HideHoverPreview();
                return;
            }

            var bounds = source.RectangleToClient(_hoverCellRectScreen);
            if (source == _tabsGames)
                bounds = _tabsGames.TrailerBounds(bounds, _pageScroll.RectangleToScreen(_pageScroll.ClientRectangle));
            else if (source == _posters)
            {
                int height = bounds.Width * 9 / 16;
                _posterDetails.ShowFor(game, bounds, height);
                bounds.Height = height;
            }
            else if (source != _heroArt)
            {
                _hoverInfo.ShowBeside(game, _hoverCellRectScreen);
                bounds.Height -= DealsGridControl.PriceHeight(source.DeviceDpi);
            }
            _ = _trailer.PlayAsync(source, bounds, game);
        };
        VisibleChanged += (_, _) => { if (!Visible) HideHoverPreview(); };
        SizeChanged += (_, _) => HideHoverPreview();
        Controls.Add(_hoverInfo);
        _hoverInfo.Visible = false;
    }

    private void TrackHover(Control source, GameDto? game, Rectangle screenRect)
    {
        if (game is null) { EndHover(source); return; }
        if (_hoverSource == source && ReferenceEquals(_hoverCellGame, game) && _hoverCellRectScreen == screenRect) return;
        HideHoverPreview();
        _hoverSource = source;
        _hoverCellGame = game;
        _hoverCellRectScreen = screenRect;
        _hoverWatch.Start();
        _hoverInfoTimer.Start();
    }

    private bool StillHovering() =>
        Visible && _hoverSource is { Visible: true, IsDisposed: false } && _hoverCellGame is not null &&
        TopLevelControl is Form { ContainsFocus: true } &&
        _hoverCellRectScreen.Contains(Cursor.Position) &&
        _pageScroll.RectangleToScreen(_pageScroll.ClientRectangle).Contains(Cursor.Position);

    private void EndHover(Control source)
    {
        // MouseLeave cũng xảy ra khi WebView2 hiện ngay dưới con trỏ.
        if (_hoverSource == source && !StillHovering()) HideHoverPreview();
    }

    private void HideHoverPreview()
    {
        if (_hoverSource is null || Disposing || IsDisposed) return;
        _hoverSource = null;
        _trailer.Stop();
        _hoverWatch.Stop();
        _hoverInfoTimer.Stop();
        _hoverInfo.Visible = false;
        _posterDetails.Visible = false;
        _hoverCellGame = null;
    }

    private async Task LoadGamesAsync()
    {
        int version = ++_loadVersion;
        HideHoverPreview();
        await this.RunSafeAsync(async () =>
        {
            var games = await _gameService.GetAllVisibleAsync();
            if (IsDisposed || version != _loadVersion) return;
            _games = games.ToList();
            _searchIndex = new StoreSearch(_games);
            if (_restore == null && _txtSearch.Focused) UpdateSuggestions();

            // Thứ hạng chỉ thay đổi khi tải lại danh sách, không tính lại mỗi lần đổi ảnh.
            _reviewRanks = _games.OrderByDescending(g => g.SteamReviewCount)
                .Select((game, index) => (game.Id, Rank: index + 1))
                .ToDictionary(item => item.Id, item => item.Rank);
            _heroReviews.Clear();
            var featuredAt = DateTime.UtcNow;
            _featuredGames = _games
                .Where(g => !string.IsNullOrWhiteSpace(g.CoverImagePath))
                .OrderByDescending(g => g.IsSpotlight)
                .ThenByDescending(g => g.IsSpecialOffer)
                .ThenByDescending(g => IsSaleActive(g, featuredAt)
                    ? (1 - (double)g.SalePrice!.Value / (double)g.Price)
                    : 0)
                .ThenBy(g => g.Title)
                .Take(10)
                .ToList();
            if (_featuredGames.Count == 0) _featuredGames = _games.Take(10).ToList();
            BuildDots();
            SetFeatured(Math.Max(0, _featuredGames.FindIndex(g => g.Id == _restore?.FeaturedId)));
            if (_carouselTimer != null) _carouselTimer.Enabled = _featuredGames.Count > 1;
            BuildOffers();
            if (_restore is { } saved) _tabsGames.RestoreGroup(saved.Chart, saved.IncludeFree);
            BuildTabs();

            _lblCount.Text = $"{_games.Count} game";
            _ = LoadCartCountAsync();
            await BuildPersonalRailsAsync(version);
            if (IsDisposed || version != _loadVersion || _restore == null) return;
            LayoutPageContent();
            _pageScroll.AutoScrollPosition = new Point(0, _restore.Scroll);
            _restore = null;
        });
    }

    private void OpenDetail(int gameId)
    {
        HideHoverPreview();
        if (Shell is { } main)
        {
            main.OpenGameDetailPage(gameId);
            return;
        }
        using var detail = ActivatorUtilities.CreateInstance<GameDetailForm>(_serviceProvider, gameId);
        detail.ShowDialog(this);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _cache?.Dispose();
            _debounce?.Dispose();
            _carouselTimer?.Dispose();
            _scrollPaint.Dispose();
            _trailer.Dispose();
            _hoverWatch.Dispose();
            _hoverInfoTimer.Dispose();
            _heroArt?.Image?.Dispose();
            foreach (var pic in _thumbBoxes) pic?.Image?.Dispose();
        }
        base.Dispose(disposing);
    }
}
