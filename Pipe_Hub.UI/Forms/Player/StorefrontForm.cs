using System.Drawing.Drawing2D;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;
using static Pipe_Hub.UI.Controls.StorePromotion;

namespace Pipe_Hub.UI.Forms.Player;

internal sealed record HomeView(int FeaturedId, string Chart, bool IncludeFree, int Scroll, string Keyword);

/// <summary>
/// Trang chủ cửa hàng đối chiếu trực tiếp với Steam Store + Pipe_Web:
/// hero ảnh lớn bên trái, panel thông tin bên phải (tên, mức đánh giá, 4 thumbnail,
/// xếp hạng, khối giá xếp chồng), lưới Ưu đãi 4x2, rail Gợi ý, rail Bạn đã chơi và cụm 3 tab + xem trước.
/// Bộ lọc + lưới thẻ đầy đủ nằm ở trang riêng ExploreForm (Đợt A).
/// Mở ở trạng thái Maximized như một trang chủ thật trong MDI.
/// </summary>
public class StorefrontForm : Form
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

    public StorefrontForm(IGameService gameService, IReviewService reviewService, IServiceProvider serviceProvider, IWishlistService wishlistService, ICartService cartService, ILibraryService libraryService)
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
        // T8c lần 1: layout lại theo chiều rộng nhìn thấy mỗi khi form đổi kích thước
        // (kể cả khi chỉ cửa sổ cha thu/phóng), không phó mặc cho Resize của heroPanel.
        SizeChanged += (s, e) => LayoutPageContent();
        DpiChangedAfterParent += (_, _) => LayoutPageContent();
        Load += async (s, e) => await LoadGamesAsync();
        // Video nhấn mạnh: hướng người dùng tới tìm kiếm ngay khi vào trang chủ.
        Shown += (s, e) =>
        {
            try { _txtSearch.Focus(); } catch { /* ô tìm luôn tồn tại trên subnav */ }
            if (_restore == null && _games.Count == 0) _pageScroll.AutoScrollPosition = Point.Empty;
        };
    }

    private Button StoreButton(string text, Color background, Color foreground)
    {
        var button = new Button
        {
            Text = text, UseMnemonic = false, FlatStyle = FlatStyle.Flat,
            BackColor = background, ForeColor = foreground, Font = FrostyTheme.StoreText(DeviceDpi).SmallBold,
            Cursor = Cursors.Hand, Margin = Padding.Empty
        };
        button.FlatAppearance.BorderSize = 0;
        return button;
    }

    private Panel BuildStoreBar()
    {
        var bar = new BufferedPanel
        {
            Dock = DockStyle.Top, Height = 36, Tag = FrostyTheme.StoreStyled,
            BackColor = FrostyTheme.StoreBar
        };
        bar.Paint += (_, e) =>
        {
            FrostyTheme.DrawVerticalGradient(e.Graphics, bar.ClientRectangle, FrostyTheme.StoreBar, FrostyTheme.StoreBarEnd);
            using var edge = new Pen(FrostyTheme.StoreDivider);
            e.Graphics.DrawLine(edge, 0, bar.Height - 1, bar.Width, bar.Height - 1);
        };
        var tabs = new FlowLayoutPanel
        {
            Dock = DockStyle.Left, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Color.Transparent, WrapContents = false
        };
        foreach (var (mode, label) in new[]
        {
            ("all", "Cửa hàng"), ("genres", "Danh mục"), ("sale", "Ưu đãi đặc biệt"),
            ("bestselling", "Bán chạy nhất"), ("topcharts", "Top Charts")
        })
        {
            var button = StoreButton(label, Color.Transparent, FrostyTheme.StoreNavText);
            button.Font = FrostyTheme.StoreText(DeviceDpi).Nav;
            button.Tag = mode;
            button.FlatAppearance.MouseOverBackColor = FrostyTheme.StoreWishlist;
            button.Click += (_, _) => ActivateSubnavTab(mode);
            tabs.Controls.Add(button);
            _storefrontTabs.Add((mode, button));
        }
        SetSubnavActive("all");

        var search = new BufferedPanel { Dock = DockStyle.Fill, BackColor = FrostyTheme.StoreSearch };
        _txtSearch = new TextBox
        {
            AccessibleName = "Tìm trong cửa hàng", BorderStyle = BorderStyle.None,
            BackColor = FrostyTheme.StoreSearch, ForeColor = FrostyTheme.StoreWhite,
            Font = FrostyTheme.BodyFont, Dock = DockStyle.Fill
        };
        var clear = StoreButton("×", FrostyTheme.StoreSearch, FrostyTheme.Text);
        clear.AccessibleName = "Xóa từ khóa";
        clear.Dock = DockStyle.Right;
        clear.Visible = false;
        clear.Click += (_, _) => { _txtSearch.Clear(); _txtSearch.Focus(); };
        var go = StoreButton("\uE721", FrostyTheme.StoreAction, FrostyTheme.StorePrice);
        go.Font = FrostyTheme.StoreText(DeviceDpi).Glyph;
        go.AccessibleName = "Tìm kiếm";
        go.Dock = DockStyle.Right;
        go.Click += (_, _) => OpenSearchWithKeyword(_txtSearch.Text.Trim());
        // Giữ gợi ý khi ô tìm đang có focus, chừa chỗ cho con trỏ nhập liệu.
        var hint = StoreLabel("Tìm trong cửa hàng", FrostyTheme.BodyFont, FrostyTheme.TextMuted);
        hint.BackColor = FrostyTheme.StoreSearch;
        hint.Cursor = Cursors.IBeam;
        hint.Click += (_, _) => _txtSearch.Focus();
        _txtSearch.TextChanged += (_, _) =>
        {
            clear.Visible = _txtSearch.TextLength > 0;
            hint.Visible = _txtSearch.TextLength == 0;
            _suggestions.Visible = false;
            _suggestionIndex = -1;
            _debounce.Debounce(() => { if (!IsDisposed && _txtSearch.Focused && !_suggestions.Visible) UpdateSuggestions(); });
        };
        var textHost = new Panel { Dock = DockStyle.Fill, BackColor = FrostyTheme.StoreSearch };
        textHost.Controls.AddRange([hint, _txtSearch]);
        search.Controls.AddRange([textHost, clear, go]);
        _btnWishlistNav = new StoreCountButton("Yêu thích", "\uE735", FrostyTheme.StoreWishlist);
        _btnCartNav = new StoreCountButton("Giỏ hàng", "\uE7BF", FrostyTheme.StoreCart);
        _btnWishlistNav.Click += (_, _) => OpenWishlistFromHome();
        _btnCartNav.Click += (_, _) => OpenCartFromHome();
        var counts = new FlowLayoutPanel
        {
            Dock = DockStyle.Right, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Color.Transparent, WrapContents = false
        };
        counts.Controls.AddRange([_btnWishlistNav, _btnCartNav]);
        bar.Controls.AddRange([search, tabs, counts]);

        void FitBar()
        {
            int Px(int value) => FrostyTheme.StorePixels(value, DeviceDpi);
            var fonts = FrostyTheme.StoreText(DeviceDpi);
            _btnWishlistNav.Font = _btnCartNav.Font = clear.Font = fonts.SmallBold;
            go.Font = fonts.Glyph;
            bar.Height = Px(36);
            var inset = FrostyTheme.StoreInset(bar.Width, DeviceDpi);
            bool compact = bar.Width - 2 * inset < Px(980);
            bar.Padding = new Padding(inset, Px(4), inset, Px(4));
            int height = Math.Max(Px(26), bar.Height - bar.Padding.Vertical);
            foreach (var (_, button) in _storefrontTabs)
            {
                if (button.Tag is "sale") button.Text = compact ? "Ưu đãi" : "Ưu đãi đặc biệt";
                if (button.Tag is "bestselling") button.Text = compact ? "Bán chạy" : "Bán chạy nhất";
                button.Font = compact ? fonts.SmallBold : fonts.Nav;
                button.Size = new Size(TextRenderer.MeasureText(button.Text, button.Font).Width + Px(compact ? 6 : 13), height);
                button.Margin = new Padding(0, 0, Px(compact ? 2 : 8), 0);
            }
            _btnWishlistNav.Size = _btnCartNav.Size = new Size(Px(compact ? 106 : 108), height);
            _btnWishlistNav.Margin = _btnCartNav.Margin = new Padding(Px(compact ? 5 : 10), 0, 0, 0);
            go.Width = Px(32);
            clear.Width = Px(24);
            search.Padding = new Padding(Px(6), 0, 0, 0);
        }
        void CenterSearch()
        {
            int offset = LogicalToDeviceUnits(5);
            textHost.Padding = new Padding(0, Math.Max(0, (textHost.Height - _txtSearch.Height) / 2), 0, 0);
            hint.SetBounds(offset, 0, Math.Max(0, textHost.Width - offset), textHost.Height);
        }
        textHost.SizeChanged += (_, _) => CenterSearch();
        _txtSearch.FontChanged += (_, _) => CenterSearch();
        CenterSearch();
        bar.SizeChanged += (_, _) => FitBar();
        bar.DpiChangedAfterParent += (_, _) => FitBar();
        FitBar();
        return bar;
    }

    private static void PaintStoreFrame(object? sender, PaintEventArgs e)
    {
        if (sender is not Panel panel || panel.Width < 2 || panel.Height < 2) return;
        FrostyTheme.DrawVerticalGradient(e.Graphics, panel.ClientRectangle, FrostyTheme.Panel, FrostyTheme.StorePanelEnd);
        using var pen = new Pen(FrostyTheme.StoreEdge);
        e.Graphics.DrawRectangle(pen, 0, 0, panel.Width - 1, panel.Height - 1);
    }

    private static Label StoreLabel(string text, Font font, Color color) => new()
    {
        Text = text, Font = font, ForeColor = color, BackColor = Color.Transparent,
        AutoSize = false, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false
    };

    private void BuildHero()
    {
        _heroPanel = new BufferedPanel { Dock = DockStyle.Top, BackColor = FrostyTheme.Panel, Tag = FrostyTheme.StoreStyled };
        _featuredHeading = StoreLabel("NỔI BẬT & ĐỀ XUẤT", FrostyTheme.HeaderFont, FrostyTheme.StoreWhite);
        _heroInner = new BufferedPanel { BackColor = FrostyTheme.Panel };
        _heroInfo = new BufferedPanel { BackColor = FrostyTheme.Panel };
        _heroInfo.Paint += PaintStoreFrame;
        _heroArt = new PictureBox { BackColor = FrostyTheme.StorePanelEnd, Cursor = Cursors.Hand };
        _heroArt.Paint += HeroArt_Paint;
        _heroArt.MouseMove += (_, _) =>
        {
            if (_heroGame is not null)
                TrackHover(_heroArt, _heroGame, _heroArt.RectangleToScreen(_heroArt.ClientRectangle));
        };
        _heroArt.MouseLeave += (_, _) => EndHover(_heroArt);
        _heroArt.Invalidated += (_, _) => _btnPrevHero?.Invalidate();
        _heroArt.Click += (_, _) => { if (_heroGame is not null) OpenDetail(_heroGame.Id); };
        _heroPanel.Paint += (_, e) =>
        {
            var shadow = _heroInner.Bounds;
            shadow.Offset(0, LogicalToDeviceUnits(3));
            using var brush = new SolidBrush(FrostyTheme.StoreShadow);
            e.Graphics.FillRectangle(brush, shadow);
        };
        _heroPanel.Controls.AddRange([_featuredHeading, _heroInner]);
        _heroInner.Controls.AddRange([_heroArt, _heroInfo]);
        _lblHeroTitle = new HeroTitleLabel { Text = "Đang tải…" };
        _badgeHeroReviews = new ReviewBadge
        {
            AutoSize = false, Font = FrostyTheme.CaptionFont, BackColor = Color.Transparent
        };
        _lblHeroMeta = StoreLabel("", FrostyTheme.CaptionFont, FrostyTheme.TextMuted);
        _heroThumbs = new TableLayoutPanel
        {
            ColumnCount = 2, RowCount = 2, BackColor = Color.Transparent, Margin = Padding.Empty
        };
        for (int i = 0; i < 2; i++)
        {
            _heroThumbs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            _heroThumbs.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        }
        for (int i = 0; i < _thumbBoxes.Length; i++)
        {
            var pic = new PictureBox
            {
                Dock = DockStyle.Fill, Margin = new Padding(3), BackColor = FrostyTheme.StorePanelEnd,
                Cursor = Cursors.Hand
            };
            pic.Paint += Thumb_Paint;
            var index = i;
            pic.MouseEnter += (_, _) => ShowHeroShot(index);
            pic.MouseLeave += (_, _) => ShowHeroCover();
            _thumbBoxes[i] = pic;
            _heroThumbs.Controls.Add(pic, i % 2, i / 2);
        }
        _lblHeroRank = StoreLabel("", FrostyTheme.CaptionFont, FrostyTheme.Text);
        _btnHero = StoreButton("Xem chi tiết", FrostyTheme.StoreWishlist, FrostyTheme.StoreWhite);
        _btnHero.Click += (_, _) => { if (_heroGame is not null) OpenDetail(_heroGame.Id); };
        _heroBottomPanel = new BufferedPanel { BackColor = Color.Transparent };
        _lblHeroRank.TextChanged += (_, _) => _heroBottomPanel.Invalidate();
        _heroBottomPanel.Paint += (_, e) =>
        {
            using var pen = new Pen(FrostyTheme.StoreDivider);
            e.Graphics.DrawLine(pen, 0, 0, _heroBottomPanel.Width, 0);
            if (_lblHeroRank.Text.Length == 0) return;
            int Px(int value) => FrostyTheme.StorePixels(value, DeviceDpi);
            int y = _heroBottomPanel.Height - Px(18);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var trend = new Pen(FrostyTheme.Lime, Px(2));
            e.Graphics.DrawLines(trend, new Point[] {
                new(Px(2), y + Px(5)), new(Px(9), y - Px(2)), new(Px(13), y + Px(2)), new(Px(22), y - Px(7))
            });
            e.Graphics.DrawLines(trend, new Point[] {
                new(Px(15), y - Px(7)), new(Px(22), y - Px(7)), new(Px(22), y)
            });
        };
        _lblHeroBadge = StoreLabel("", FrostyTheme.StoreText(DeviceDpi).SmallBold, FrostyTheme.Lime);
        _lblHeroBadge.TextAlign = ContentAlignment.MiddleCenter;
        _lblHeroBadge.BackColor = FrostyTheme.DiscountBg;
        _lblHeroOldPrice = StoreLabel("", FrostyTheme.StoreText(DeviceDpi).OldPrice, FrostyTheme.TextMuted);
        _lblHeroFinalPrice = StoreLabel("", FrostyTheme.StoreText(DeviceDpi).Price, FrostyTheme.StoreWhite);
        _lblHeroOldPrice.TextAlign = _lblHeroFinalPrice.TextAlign = ContentAlignment.MiddleRight;
        _priceBlock = new BufferedPanel { BackColor = FrostyTheme.StorePrice, Visible = false };
        _priceBlock.Controls.AddRange([_lblHeroBadge, _lblHeroOldPrice, _lblHeroFinalPrice]);
        _heroBottomPanel.Controls.AddRange([_lblHeroRank, _btnHero, _priceBlock]);
        _heroInfo.Controls.AddRange([_lblHeroTitle, _badgeHeroReviews, _heroThumbs, _lblHeroMeta, _heroBottomPanel]);

        _btnPrevHero = new StoreArrowButton(false);
        _btnNextHero = new StoreArrowButton(true);
        _btnPrevHero.Click += (_, _) => StepFeatured(-1);
        _btnNextHero.Click += (_, _) => StepFeatured(1);
        _heroArt.Controls.Add(_btnPrevHero);
        _heroInfo.Controls.Add(_btnNextHero);
        _btnNextHero.BringToFront();
        _dotsPanel = new BufferedPanel { Dock = DockStyle.Top, BackColor = FrostyTheme.Panel, Tag = FrostyTheme.StoreStyled };
    }

    private DealsGridControl CreateOfferGrid(bool posters = false)
    {
        var grid = new DealsGridControl(posters);
        grid.GameClicked += game => OpenDetail(game.Id);
        grid.CellHovered += (game, rect) => TrackHover(grid, game, rect);
        return grid;
    }

    private void BuildOffersPanel()
    {
        _offersPanel = new BufferedPanel { Dock = DockStyle.Top, BackColor = FrostyTheme.Panel, Tag = FrostyTheme.StoreStyled };
        _offersInner = new BufferedPanel { BackColor = FrostyTheme.Panel };
        _offersHeader = new BufferedPanel { BackColor = Color.Transparent };
        _offersHeader.Paint += (_, e) =>
        {
            using var pen = new Pen(FrostyTheme.StoreDivider);
            e.Graphics.DrawLine(pen, 0, _offersHeader.Height - 1, _offersHeader.Width, _offersHeader.Height - 1);
        };
        _offersHeading = StoreLabel("Ưu đãi đặc biệt", FrostyTheme.StoreText(DeviceDpi).Price, FrostyTheme.StoreWhite);
        _offersHeading.Dock = DockStyle.Fill;
        _exploreDeals = StoreButton("Khám phá thêm ưu đãi", FrostyTheme.StoreNavText, FrostyTheme.StorePrice);
        _exploreDeals.Dock = DockStyle.Right;
        _exploreDeals.Click += (_, _) => OpenExploreFromHome(null, null, "sale");
        _offersHeader.Controls.AddRange([_offersHeading, _exploreDeals]);
        _dealsGrid = CreateOfferGrid();
        _offersInner.Controls.AddRange([_offersHeader, _dealsGrid]);
        _offersPanel.Controls.Add(_offersInner);
    }

    private CapsuleRailControl CreateRail(string title)
    {
        var rail = new CapsuleRailControl { Dock = DockStyle.Top, RailTitle = title };
        rail.GameClicked += game => OpenDetail(game.Id);
        rail.CellHovered += (game, rect) => TrackHover(rail, game, rect);
        return rail;
    }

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

        _campaign = new BufferedPanel
        {
            Dock = DockStyle.Top, BackColor = FrostyTheme.CampaignBase, Tag = FrostyTheme.StoreStyled
        };
        _campaignArt = new StoreCampaign();
        _campaignArt.Click += (_, _) => OpenExploreFromHome(null, null, "sale");
        _posters = CreateOfferGrid(posters: true);
        _posters.Controls.Add(_posterDetails);
        _posterDetails.OpenRequested += game => OpenDetail(game.Id);
        _posterDetails.AddRequested += async game => await AddPosterAsync(game);
        _deepShelf = new BufferedPanel { BackColor = FrostyTheme.CampaignShelf };
        _deepGrid = CreateOfferGrid();
        _deepGrid.BackColor = _deepShelf.BackColor;
        var fonts = FrostyTheme.StoreText(DeviceDpi);
        _deepTitle = StoreLabel(StorePromotion.Heading, fonts.Price, FrostyTheme.StoreWhite);
        _deepSubtitle = StoreLabel("Những tựa game có mức giảm cao nhất trong cửa hàng.", fonts.Body, FrostyTheme.StoreNavText);
        _allDeepDeals = StoreButton("Xem tất cả", FrostyTheme.StoreNavText, FrostyTheme.StorePrice);
        _allDeepDeals.AccessibleName = $"Xem tất cả game giảm từ {MinimumDiscount}%";
        _allDeepDeals.Click += (_, _) => OpenExploreFromHome(null, null, DeepSale);
        _deepShelf.Controls.AddRange([_deepTitle, _deepSubtitle, _allDeepDeals, _deepGrid]);
        _campaign.Controls.AddRange([_posters, _deepShelf, _campaignArt]);

        _genres = new StoreGenreStrip(_cache) { Dock = DockStyle.Top };
        _genres.Selected += name =>
        {
            for (Control? c = Parent; c != null; c = c.Parent)
                if (c is Main.MainForm main) { main.OpenCategoryPage(new CategoryView(name)); break; }
        };
        _budget = CreateRail("Dưới 200.000đ");
        _wishlistDeals = CreateRail("Đang giảm giá trong danh sách yêu thích của bạn");

        BuildHero();
        var heroPanel = _heroPanel;
        BuildOffersPanel();
        var offersPanel = _offersPanel;
        _railRecommended = CreateRail("Gợi ý dựa trên các game bạn chơi");
        _railBecause = CreateRail("");
        _railBecause.ShowTags = true;
        _railBecause.Visible = false;

        _tabsGames = new GamesTabControl { Dock = DockStyle.Top };
        _tabsGames.GameClicked += game => OpenDetail(game.Id);
        _tabsGames.RowHovered += (game, rect) => TrackHover(_tabsGames, game, rect);
        _tabsGames.GroupChanged += () =>
        {
            HideHoverPreview();
            LayoutPageContent();
        };
        _tabsGames.SeeMoreClicked += key => OpenExploreFromHome(null, null,
            key is "hot" or "new" && !_tabsGames.IncludeFree ? $"paid-{key}" : key);


        // T14 mục 1: chỉ giữ StatusStrip của MainForm.
        _statusStrip = new StatusStrip { Dock = DockStyle.Bottom, Visible = false };
        _lblCount = new ToolStripStatusLabel { Text = "0 game", Spring = true, TextAlign = ContentAlignment.MiddleLeft };
        _statusStrip.Items.Add(_lblCount);

        // Toàn trang cuộn dọc một lần (T3): hero + dots + ưu đãi + các mục Đợt B xếp chồng
        // trong một vùng cuộn duy nhất, không còn các vùng cuộn lồng nhau.
        _pageScroll = new BufferedPanel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = FrostyTheme.Page };
        DarkScrollPanel.ApplyDarkScrollTheme(_pageScroll);
        // T8c lần 2: cột nội dung Dock=Top tự co theo viewport, không đặt Width thủ công.
        // FINAL mục B1: _pageContent về Panel nền đặc Page, bỏ gradient — vùng cuộn không còn
        // nền trong suốt/xuyên thấu gây vệt lặp khi cuộn trên màn hình thật.
        _pageContent = new BufferedPanel { Dock = DockStyle.Top, BackColor = FrostyTheme.Page };
        // Dock.Top xếp ngược thứ tự thêm: thêm từ mục dưới cùng (tab) lên mục trên cùng nằm cuối.
        _storeLinks = new StoreLinks(ScrollHomeTop, () => ActivateSubnavTab("genres")) { Dock = DockStyle.Top };
        _pageContent.Controls.Add(_storeLinks);
        _pageContent.Controls.Add(_budget);
        _pageContent.Controls.Add(_genres);
        _pageContent.Controls.Add(_tabsGames);
        _pageContent.Controls.Add(_railBecause);
        _pageContent.Controls.Add(_railRecommended);
        _pageContent.Controls.Add(offersPanel);
        _pageContent.Controls.Add(_wishlistDeals);
        _pageContent.Controls.Add(_dotsPanel);
        _pageContent.Controls.Add(heroPanel);
        _pageContent.Controls.Add(_campaign);
        _pageScroll.Controls.Add(_pageContent);
        _pageScroll.Resize += (s, e) => LayoutPageContent();
        // WinForms tự dịch nội dung. Gộp các nấc cuộn và chỉ vẽ lại phần đang thấy.
        _pageContent.LocationChanged += (_, _) => QueueScrollPaint();
        _pageScroll.Scroll += (_, _) => QueueScrollPaint();
        _pageScroll.MouseWheel += (_, _) => QueueScrollPaint();
        _scrollPaint.Tick += (_, _) =>
        {
            _scrollPaint.Stop();
            if (!Visible || _pageContent.IsDisposed) return;
            var view = new Rectangle(-_pageContent.Left, -_pageContent.Top,
                _pageScroll.ClientSize.Width, _pageScroll.ClientSize.Height);
            _pageContent.Invalidate(view, true);
        };

        Controls.Add(_pageScroll);
        Controls.Add(subnav);
        Controls.Add(_statusStrip);
        // T13 mục 5: nền form gradient #1b2838→#171a21 thay cho Page đặc — hai bên cột nội dung liền mạch.
        Paint += (s, e) => FrostyTheme.PaintPageGradient(this, e);
        LayoutPageContent();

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

        _txtSearch.PreviewKeyDown += (_, e) =>
        {
            if (e.KeyCode is Keys.Down or Keys.Up) e.IsInputKey = true;
        };
        _txtSearch.KeyDown += SearchKeyDown;
        _txtSearch.Leave += (_, _) =>
        {
            if (IsHandleCreated && !Disposing)
                BeginInvoke(() =>
                {
                    if (!IsDisposed && !_suggestions.ContainsFocus && !_txtSearch.Focused) _suggestions.Visible = false;
                });
        };
        _suggestions.Leave += (_, _) => _suggestions.Visible = false;
        _txtSearch.Click += (_, _) => UpdateSuggestions();
        SizeChanged += (_, _) => _suggestions.Visible = false;
        Controls.Add(_suggestions);

        FrostyTheme.ApplyAll(this);
        MakeScrollBackgroundsSolid();
        this.RegisterShortcut(Keys.Control | Keys.F, () => _txtSearch.Focus());
        this.RegisterShortcut(Keys.F5, async () => await LoadGamesAsync());
    }

    private void OpenSearchWithKeyword(string keyword)
    {
        _suggestions.Visible = false;
        for (Control? parent = Parent; parent != null; parent = parent.Parent)
            if (parent is Main.MainForm main) { main.OpenSearchPage(keyword); return; }
    }

    private void SearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode is not (Keys.Enter or Keys.Escape or Keys.Up or Keys.Down)) return;
        e.SuppressKeyPress = true;
        if (e.KeyCode == Keys.Escape)
        {
            _debounce.Cancel();
            _suggestions.Visible = false;
            _suggestionIndex = -1;
            return;
        }
        if (!_suggestions.Visible && e.KeyCode is Keys.Up or Keys.Down) UpdateSuggestions();
        var rows = _suggestions.Controls.OfType<SearchResultRow>().ToList();
        if (e.KeyCode == Keys.Enter)
        {
            if (_suggestions.Visible && _suggestionIndex >= 0 && _suggestionIndex < rows.Count)
                OpenSuggestion(rows[_suggestionIndex].Game.Id);
            else OpenSearchWithKeyword(_txtSearch.Text.Trim());
            return;
        }
        _suggestionIndex = Math.Clamp(_suggestionIndex + (e.KeyCode == Keys.Down ? 1 : -1), -1, rows.Count - 1);
        for (int i = 0; i < rows.Count; i++) rows[i].SetSelected(i == _suggestionIndex);
    }

    // FINAL mục B2: 4 tab thanh phụ đều có tác dụng thật —
    // Cửa hàng: cuộn về đầu trang; Ưu đãi đặc biệt: cuộn tới mục Ưu đãi;
    // Bán chạy nhất / Top Charts: mở trang Khám phá với chế độ sắp xếp tương ứng.
    private void ActivateSubnavTab(string mode)
    {
        SetSubnavActive(mode);
        switch (mode)
        {
            case "genres":
                _pageScroll.AutoScrollPosition = new Point(0, _genres.Top);
                QueueScrollPaint();
                break;
            case "sale":
                ScrollToOffers();
                break;
            case "bestselling":
                OpenExploreFromHome(null, null, "bestselling");
                break;
            case "topcharts":
                OpenExploreFromHome(null, null, "topcharts");
                break;
            default:
                ScrollHomeTop();
                break;
        }
    }

    private void SetSubnavActive(string mode)
    {
        _activeSubnav = mode;
        foreach (var (tabMode, btn) in _storefrontTabs)
        {
            var active = string.Equals(tabMode, mode, StringComparison.OrdinalIgnoreCase);
            btn.BackColor = active ? FrostyTheme.StoreTab : Color.Transparent;
            btn.ForeColor = active ? FrostyTheme.StoreWhite : FrostyTheme.StoreNavText;
            btn.FlatAppearance.BorderColor = active ? FrostyTheme.Accent : FrostyTheme.Border;
            // T13 mục 1/6: font giữ nguyên mọi tab — chỉ đổi màu nền/chữ tab đang chọn.
        }
    }

    private void ScrollHomeTop()
    {
        if (_pageScroll is null || _pageScroll.IsDisposed) return;
        _pageScroll.AutoScrollPosition = Point.Empty;
        QueueScrollPaint();
    }

    private void ScrollToOffers()
    {
        if (_pageScroll is null || _pageContent is null || _offersInner is null) return;
        var targetY = _dealsGrid.GameCount == 0 ? _campaign.Top : _offersPanel.Top + _offersInner.Top;
        var max = Math.Max(0, _pageContent.Height - _pageScroll.ClientSize.Height);
        _pageScroll.AutoScrollPosition = new Point(0, Math.Clamp(targetY, 0, max));
        QueueScrollPaint();
    }

    private void OpenExploreFromHome(string? keyword, string? genre, string? mode)
    {
        for (Control? c = this; c is not null; c = c.Parent)
        {
            if (c is Pipe_Hub.UI.Forms.Main.MainForm main)
            {
                main.OpenExplorePage(keyword, genre, mode);
                return;
            }
        }
    }

    private void OpenWishlistFromHome()
    {
        for (Control? c = this; c is not null; c = c.Parent)
        {
            if (c is Pipe_Hub.UI.Forms.Main.MainForm main)
            {
                main.OpenWishlistPage();
                return;
            }
        }
    }

    private void OpenCartFromHome()
    {
        for (Control? c = this; c is not null; c = c.Parent)
        {
            if (c is Pipe_Hub.UI.Forms.Main.MainForm main)
            {
                main.OpenCartPage();
                return;
            }
        }
    }

    private async Task LoadStoreCountsAsync()
    {
        try
        {
            var wishlist = await _wishlistService.GetMyWishlistAsync();
            var cart = await _cartService.GetAsync();
            if (IsDisposed) return;
            _btnWishlistNav.SetCount(wishlist.Count);
            _btnCartNav.SetCount(cart.Count);
        }
        catch { /* chưa đọc được số đếm thì giữ nguyên nhãn (0) */ }
    }

    private void SetFeatured(int index)
    {
        if (_featuredGames.Count == 0) return;
        EndHover(_heroArt);
        _featuredIndex = ((index % _featuredGames.Count) + _featuredGames.Count) % _featuredGames.Count;
        _heroGame = _featuredGames[_featuredIndex];
        _heroInfo.SuspendLayout();
        try { UpdateHero(); }
        finally { _heroInfo.ResumeLayout(true); }
        _heroInfo.Invalidate(true);
        UpdateDots();
    }

    private void StepFeatured(int direction) => SetFeatured(_featuredIndex + direction);

    private void BuildDots()
    {
        foreach (var old in _dotLabels) old.Dispose();
        _dotLabels.Clear();
        for (var i = 0; i < _featuredGames.Count; i++)
        {
            var dot = new Label
            {
                Cursor = Cursors.Hand, BackColor = FrostyTheme.Panel, AccessibleName = _featuredGames[i].Title
            };
            dot.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var brush = new SolidBrush(dot.ForeColor);
                int size = FrostyTheme.StorePixels(7, DeviceDpi);
                e.Graphics.FillEllipse(brush, (dot.Width - size) / 2, (dot.Height - size) / 2, size, size);
            };
            var captured = i;
            dot.Click += (s, e) => SetFeatured(captured);
            _dotsPanel.Controls.Add(dot);
            _dotLabels.Add(dot);
        }
        PositionDots();
        UpdateDots();
    }

    private void UpdateDots()
    {
        for (var i = 0; i < _dotLabels.Count; i++)
        {
            _dotLabels[i].ForeColor = i == _featuredIndex ? FrostyTheme.StoreDotSelected : FrostyTheme.StoreDot;
        }
    }

    private void PositionDots()
    {
        if (_dotsPanel is null || _dotLabels.Count == 0) return;
        int step = FrostyTheme.StorePixels(14, DeviceDpi);
        int left = _heroInner.Left + (_heroArt.Width - _dotLabels.Count * step) / 2;
        for (int i = 0; i < _dotLabels.Count; i++)
            _dotLabels[i].SetBounds(left + i * step, 0, step, FrostyTheme.StorePixels(20, DeviceDpi));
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

    private async Task AddPosterAsync(GameDto game)
    {
        if (_addingPoster) return;
        _addingPoster = true;
        HideHoverPreview();
        try
        {
            await this.RunSafeAsync(async () =>
            {
                var result = await _cartService.AddAsync(game.Id);
                if (IsDisposed) return;
                if (!result.IsSuccess)
                {
                    MessageBox.Show(this, result.ErrorMessage, "Giỏ hàng", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                await LoadStoreCountsAsync();
                if (!IsDisposed && Visible) OpenCartFromHome();
            });
        }
        finally { _addingPoster = false; }
    }

    private void OpenSuggestion(int id)
    {
        if (TopLevelControl is Main.MainForm main)
            main.OpenSuggestion(id, new SearchView(_txtSearch.Text.Trim(), SelectedId: id));
        else OpenDetail(id);
    }

    private void UpdateSuggestions()
    {
        _suggestionIndex = -1;
        _suggestions.Visible = false;
        string term = _txtSearch.Text.Trim();
        if (_searchIndex == null || term.Length == 0) return;
        var matches = _searchIndex.Find(new SearchView(term));
        int Px(int n) => FrostyTheme.StorePixels(n, DeviceDpi);
        var location = PointToClient(_txtSearch.PointToScreen(new Point(0, _txtSearch.Height)));
        int width = Math.Min(ClientSize.Width - Px(16), Math.Max(Px(410), _txtSearch.Width));
        int left = Math.Max(Px(8), Math.Min(location.X, ClientSize.Width - width - Px(8)));
        int top = location.Y + Px(6), rowH = Px(50);
        int limit = Math.Clamp((ClientSize.Height - top - Px(48)) / rowH, 0, 6);
        int y = Px(4);
        _suggestions.SuspendLayout();
        try
        {
            while (_suggestions.Controls.Count > 0) _suggestions.Controls[0].Dispose();
            foreach (var game in matches.Take(limit))
            {
                var row = new SearchResultRow(game, _cache, compact: true);
                row.SetBounds(Px(4), y, width - Px(8), rowH - Px(2));
                row.Click += (_, _) => OpenSuggestion(game.Id);
                _suggestions.Controls.Add(row);
                y += rowH;
            }
            var all = StoreButton(matches.Count == 0 ? "Không có kết quả  ·  Tìm kiếm nâng cao  ›"
                : $"Xem tất cả {matches.Count} kết quả  ›", FrostyTheme.StoreTab, FrostyTheme.StoreWhite);
            all.SetBounds(Px(4), y, width - Px(8), Px(34));
            all.Click += (_, _) => OpenSearchWithKeyword(term);
            _suggestions.Controls.Add(all);
            _suggestions.SetBounds(left, top, width, all.Bottom + Px(4));
        }
        finally { _suggestions.ResumeLayout(); }
        HideHoverPreview();
        _suggestions.BringToFront();
        _suggestions.Visible = true;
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

            // FINAL mục B3 (theo PipeWeb): thứ tự tuyển hero = spotlight → special → discount → tên.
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
            _carouselTimer?.Start();
            BuildOffers();
            if (_restore is { } saved) _tabsGames.RestoreGroup(saved.Chart, saved.IncludeFree);
            BuildTabs();

            _lblCount.Text = $"{_games.Count} game";
            _ = LoadStoreCountsAsync();
            await BuildPersonalRailsAsync(version);
            if (IsDisposed || version != _loadVersion || _restore == null) return;
            LayoutPageContent();
            _pageScroll.AutoScrollPosition = new Point(0, _restore.Scroll);
            _restore = null;
        });
    }

    private void UpdateHero()
    {
        if (_heroGame is null)
        {
            _lblHeroTitle.Text = "Chưa có game nào";
            _badgeHeroReviews.Text = string.Empty;
            _lblHeroMeta.Text = string.Empty;
            _priceBlock.Visible = false;
            _lblHeroBadge.Visible = false;
            _lblHeroOldPrice.Visible = false;
            _lblHeroFinalPrice.Text = string.Empty;
            _lblHeroRank.Text = string.Empty;
            return;
        }

        _priceBlock.Visible = true;
        _lblHeroTitle.Text = _heroGame.Title;
        _badgeHeroReviews.Visible = false;
        _ = LoadHeroBadgeAsync(_heroGame);
        var heroGenres = string.Join(", ", GetAllGenres(_heroGame).Take(3));
        var heroPublisher = FrostyTheme.DisplayPublisher(_heroGame.PublisherName, null);
        _lblHeroMeta.Text = string.IsNullOrEmpty(heroPublisher)
            ? heroGenres
            : heroGenres.Length == 0 ? heroPublisher : $"{heroPublisher} · {heroGenres}";

        var rank = _games.OrderByDescending(g => g.SteamReviewCount).ToList().FindIndex(g => g.Id == _heroGame.Id) + 1;
        _lblHeroRank.Text = rank > 0 ? $"Xếp hạng #{rank}\ntheo lượt đánh giá" : string.Empty;

        var now = DateTime.UtcNow;
        var hasSale = IsSaleActive(_heroGame, now);
        // FINAL mục B3: khối giá xếp chồng — chip % trên, giá gốc gạch ngang giữa, giá cuối dưới.
        var pct = hasSale && _heroGame.Price > 0
            ? (int)Math.Round((1 - (double)_heroGame.SalePrice!.Value / (double)_heroGame.Price) * 100)
            : 0;
        _lblHeroBadge.Visible = pct > 0;
        _lblHeroBadge.Text = $"-{pct}%";
        _lblHeroOldPrice.Visible = pct > 0;
        _lblHeroOldPrice.Text = FrostyTheme.FormatPrice(_heroGame.Price);
        var effective = hasSale ? _heroGame.SalePrice!.Value : _heroGame.Price;
        _lblHeroFinalPrice.Text = effective <= 0 ? "Miễn phí" : FrostyTheme.FormatPrice(effective);

        LayoutHeroPrice();
        var shots = ParseStringArray(_heroGame.ScreenshotsJson);
        _heroShots.Clear();
        _heroShots.AddRange(shots);
        ShowHeroCover();
        for (var i = 0; i < _thumbBoxes.Length; i++)
        {
            SetImage(_thumbBoxes[i], i < shots.Count ? shots[i] : _heroGame.CoverImagePath);
        }
    }

    private async Task LoadHeroBadgeAsync(GameDto game)
    {
        try
        {
            var reviews = await _reviewService.GetByGameAsync(game.Id);
            if (IsDisposed || _heroGame?.Id != game.Id) return;
            _badgeHeroReviews.SetReviews(
                reviews.Count(r => r.IsRecommended == true),
                reviews.Count,
                game.SteamReviewCount > 0 ? game.SteamReviewCount : null,
                SteamMeta.TryGetPositiveRatio(game.FrostyKey, out var ratio) ? ratio : null);
        }
        catch
        {
            // Giữ nguyên badge hiện tại khi không tải được số review.
        }
    }

    private void BuildOffers()
    {
        HideHoverPreview();
        var now = DateTime.UtcNow;
        var offers = _games.Where(g => IsSaleActive(g, now))
            .OrderByDescending(g => g.SalePrice.HasValue && g.Price > 0
                ? (1 - (double)g.SalePrice.Value / (double)g.Price)
                : 0)
            .ThenByDescending(g => g.SteamReviewCount)
            .ToList();

        var posters = offers.Where(g => DealsGridControl.PosterPath(g) != null)
            .OrderByDescending(g => g.IsSpotlight)
            .ThenByDescending(g => g.SteamReviewCount)
            .Take(3).ToList();
        if (posters.Count < 3 || offers.Count is 4 or 5) posters.Clear();
        _posters.Bind(posters, _cache);
        // Không lặp bìa sự kiện ở các hàng dưới. Giữ ít nhất một hàng cho lưới chính.
        var remaining = offers.ExceptBy(posters.Select(g => g.Id), g => g.Id).ToList();
        var deep = remaining.Where(g => IsDeepSale(g, now)).Take(3).ToList();
        if (deep.Count < 3 || remaining.Count < 7) deep.Clear();
        _deepGrid.Bind(deep, _cache, threeColumns: true);
        var regular = remaining.ExceptBy(deep.Select(g => g.Id), g => g.Id).Take(16).ToList();
        _dealsGrid.Bind(regular, _cache, threeColumns: regular.Count is 3 or 6 or 9);
        _genres.Bind(_games);
        var budget = _games.Where(g => EffectivePrice(g) is > 0 and < 200_000m)
            .OrderByDescending(g => g.SteamReviewCount).Take(16).ToList();
        _budget.Bind(budget, _cache);
        LayoutPageContent();
    }

    private void BuildTabs()
    {
        var now = DateTime.UtcNow;
        var groups = StoreCharts.Tabs.ToDictionary(tab => tab.Key,
            tab => (IReadOnlyList<GameDto>)StoreCharts.SelectGames(_games, tab.Key, now).ToList());
        _tabsGames.Bind(groups, _cache);
    }

    // Đợt B: rail Gợi ý (chấm điểm theo thể loại/thẻ của game đã sở hữu + yêu thích, như
    // GetRecommendedGamesAsync của PipeWeb) và rail Bạn đã chơi (cùng thể loại với game chơi
    // nhiều nhất — không có game sở hữu thì ẩn rail này, không bịa quan hệ).
    private async Task BuildPersonalRailsAsync(int version)
    {
        try
        {
            var library = await _libraryService.GetMyLibraryAsync();
            if (IsDisposed || version != _loadVersion) return;
            var wishlist = await _wishlistService.GetMyWishlistAsync();
            if (IsDisposed || version != _loadVersion) return;

            var wished = wishlist.Select(w => w.GameId).ToHashSet();
            var now = DateTime.UtcNow;
            _wishlistDeals.Bind(_games.Where(game => wished.Contains(game.Id) && IsSaleActive(game, now))
                .OrderByDescending(DiscountOf).ToList(), _cache);
            var interactedIds = new HashSet<int>(library.Select(l => l.GameId).Concat(wished));

            var preference = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var game in _games.Where(g => interactedIds.Contains(g.Id)))
            {
                var tags = game.GenreNames
                    .Concat(ParseStringArray(game.CapsuleTagsJson))
                    .Where(t => !string.IsNullOrWhiteSpace(t))
                    .Distinct(StringComparer.OrdinalIgnoreCase);
                foreach (var tag in tags)
                    preference[tag] = preference.GetValueOrDefault(tag) + 1;
            }

            static int DiscountOf(GameDto g) =>
                g.Price > 0 && g.SalePrice.HasValue && g.SalePrice.Value < g.Price
                    ? (int)Math.Round((1 - (double)g.SalePrice.Value / (double)g.Price) * 100)
                    : 0;

            var recommended = _games
                .Where(g => !interactedIds.Contains(g.Id))
                .Select(g => (Game: g, Score: g.GenreNames
                    .Concat(ParseStringArray(g.CapsuleTagsJson))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Sum(t => preference.GetValueOrDefault(t))))
                .OrderByDescending(x => x.Score)
                .ThenByDescending(x => DiscountOf(x.Game))
                .ThenByDescending(x => x.Game.IsSpotlight)
                .ThenByDescending(x => x.Game.SteamReviewCount)
                .ThenBy(x => x.Game.Title)
                .Take(6)
                .Select(x => x.Game)
                .ToList();
            _railRecommended.Bind(recommended, _cache);

            var seed = library
                .OrderByDescending(l => l.TotalPlayMinutes)
                .ThenByDescending(l => l.LastPlayedAt ?? DateTime.MinValue)
                .Select(l => _games.FirstOrDefault(g => g.Id == l.GameId))
                .FirstOrDefault(g => g is not null);

            if (seed is not null && seed.GenreNames.Count > 0)
            {
                var because = _games
                    .Where(g => g.Id != seed.Id
                        && g.GenreNames.Any(n => seed.GenreNames.Contains(n, StringComparer.OrdinalIgnoreCase)))
                    .OrderByDescending(g => g.SteamReviewCount)
                    .Take(5)
                    .ToList();
                if (because.Count > 0)
                {
                    _railBecause.RailTitle = $"Bạn đã chơi {seed.Title}";
                    _railBecause.Visible = true;
                    _railBecause.Bind(because, _cache);
                }
                else
                {
                    _railBecause.Visible = false;
                }
            }
            else
            {
                _railBecause.Visible = false;
            }

            LayoutPageContent();
        }
        catch
        {
            // Không tải được thư viện/yêu thích thì giữ rail trống — không làm hỏng Trang chủ.
        }
    }

    private void ShowHeroShot(int index)
    {
        if (index < 0 || index >= _heroShots.Count) return;
        SetImage(_heroArt, _heroShots[index]);
    }

    private static bool NeedsLargeImage(int width, int height) => width > 616 * 1.2 || height > 353 * 1.2;

    private void ShowHeroCover()
    {
        if (_heroGame is null) return;
        var cover = _heroGame.CoverImagePath;
        var path = SteamGameCard.ResolveImagePath(cover);
        string? asset = null;
        if (path is not null && Path.GetFileName(path).Equals("cover.jpg", StringComparison.OrdinalIgnoreCase))
        {
            string folder = Path.GetDirectoryName(path) ?? "";
            // Bìa 2× giữ tên game in trên ảnh, ảnh thư viện dành cho game chưa có bìa lớn.
            if (NeedsLargeImage(_heroArt.Width, _heroArt.Height))
            {
                asset = SteamGameCard.ResolveImagePath(Path.Combine(folder, "capsule_616x353_2x.jpg"))
                    ?? SteamGameCard.ResolveImagePath(Path.Combine(folder, "library_hero.jpg"));
            }
            asset ??= SteamGameCard.ResolveImagePath(Path.Combine(folder, "capsule_616x353.jpg"));
        }
        SetImage(_heroArt, asset ?? path ?? _heroShots.FirstOrDefault());
    }

    private static void Thumb_Paint(object? sender, PaintEventArgs e)
    {
        if (sender is not PictureBox pic || pic.Image is null) return;
        FrostyTheme.DrawStoreImage(e.Graphics, pic.Image, pic.ClientRectangle);
    }

    private void LayoutHeroPrice()
    {
        int Px(int value) => FrostyTheme.StorePixels(value, DeviceDpi);
        bool sale = _heroGame is not null && IsSaleActive(_heroGame, DateTime.UtcNow);
        int width = Math.Max(Px(92), TextRenderer.MeasureText(_lblHeroFinalPrice.Text, _lblHeroFinalPrice.Font).Width + Px(16));
        int h = Px(sale ? 66 : 34);
        var row = _heroBottomPanel.ClientSize;
        width = Math.Min(width, Math.Max(Px(92), row.Width - Px(112)));
        _priceBlock.SetBounds(row.Width - width, row.Height - h, width, h);
        _lblHeroBadge.SetBounds(width - Px(57), Px(5), Px(49), Px(19));
        _lblHeroOldPrice.SetBounds(Px(5), Px(24), width - Px(11), Px(15));
        _lblHeroFinalPrice.SetBounds(Px(5), h - Px(27), width - Px(11), Px(24));
        _lblHeroRank.SetBounds(Px(28), row.Height - Px(36), Math.Max(1, row.Width - width - Px(30)), Px(36));
        _btnHero.SetBounds(0, Px(8), Px(94), Px(25));
    }

    private void LayoutHero(int left, int width)
    {
        int Px(int value) => FrostyTheme.StorePixels(value, DeviceDpi);
        var fonts = FrostyTheme.StoreText(DeviceDpi);
        _featuredHeading.Font = fonts.Nav;
        _lblHeroMeta.Font = _badgeHeroReviews.Font = _lblHeroRank.Font = fonts.Caption;
        _lblHeroBadge.Font = _btnHero.Font = fonts.SmallBold;
        _lblHeroOldPrice.Font = fonts.OldPrice;
        _lblHeroFinalPrice.Font = fonts.Price;
        int gap = Px(8);
        bool compact = width < Px(1100);
        int pad = Px(compact ? 16 : 20);
        int infoW = Math.Max(Px(304), (width - gap) * 30 / 100);
        int artW = Math.Max(1, width - infoW - gap);
        int contentW = infoW - 2 * pad;
        int halfGap = Px(3);
        int thumbsH = (contentW - 2 * halfGap) * 9 / 16 + 4 * halfGap;
        int footerH = Px(76);
        int thumbsY = pad + Px(compact ? 52 : 62);
        int height = Math.Max((int)Math.Round(artW * 353d / 616), thumbsY + thumbsH + Px(24) + footerH + pad);
        int top = Px(compact ? 40 : 52);
        _heroPanel.Height = top + height + Px(4);
        _featuredHeading.SetBounds(left, top - Px(31), width, Px(26));
        _heroInner.SetBounds(left, top, width, height);
        bool useLargeImage = NeedsLargeImage(_heroArt.Width, _heroArt.Height);
        _heroArt.SetBounds(0, 0, artW, height);
        _heroInfo.SetBounds(artW + gap, 0, infoW, height);
        _lblHeroTitle.SetBounds(pad, pad, contentW, Px(34));
        _badgeHeroReviews.SetBounds(pad, pad + Px(35), contentW, Px(17));
        foreach (var thumb in _thumbBoxes) thumb.Margin = new Padding(halfGap);
        _heroThumbs.SetBounds(pad - halfGap, thumbsY, contentW + 2 * halfGap, thumbsH);
        _lblHeroMeta.SetBounds(pad, thumbsY + thumbsH, contentW, Px(22));
        _heroBottomPanel.SetBounds(pad, height - pad - footerH, contentW, footerH);
        LayoutHeroPrice();
        int arrowW = pad, arrowH = Px(52);
        _btnPrevHero.SetBounds(Px(8), (height - arrowH) / 2, arrowW, arrowH);
        _btnNextHero.SetBounds(infoW - arrowW, (height - arrowH) / 2, arrowW, arrowH);
        _dotsPanel.Height = Px(44);
        PositionDots();
        if (useLargeImage != NeedsLargeImage(artW, height)) ShowHeroCover();
    }

    private int LayoutCampaign(int scrollWidth, int left, int width)
    {
        int Px(int value) => FrostyTheme.StorePixels(value, DeviceDpi);
        int y = 0;
        _posters.Visible = _campaignArt.Visible = _posters.GameCount == 3;
        if (_posters.GameCount == 3)
        {
            int posterWidth = _posters.PosterRowWidth(width);
            int bannerHeight = Math.Clamp(scrollWidth / 4, Px(300), Px(416));
            _campaignArt.SetBounds(0, 0, scrollWidth, bannerHeight);
            _posters.SetBounds(left + (width - posterWidth) / 2, bannerHeight - bannerHeight / 5,
                posterWidth, _posters.PreferredHeightForWidth(posterWidth));
            y = _posters.Bottom + Px(32);
        }

        _deepShelf.Visible = _deepGrid.GameCount == 3;
        if (_deepGrid.GameCount == 3)
        {
            var fonts = FrostyTheme.StoreText(DeviceDpi);
            int pad = Px(16), inner = width - 2 * pad;
            _deepTitle.Font = fonts.Price;
            _deepSubtitle.Font = fonts.Body;
            _allDeepDeals.Font = fonts.SmallBold;
            _allDeepDeals.SetBounds(width - pad - Px(100), pad, Px(100), Px(26));
            _deepTitle.SetBounds(pad, pad, inner - _allDeepDeals.Width - pad, Px(26));
            _deepSubtitle.SetBounds(pad, _deepTitle.Bottom, inner, Px(24));
            _deepGrid.SetBounds(pad, _deepSubtitle.Bottom + Px(14), inner, _deepGrid.PreferredHeightForWidth(inner));
            _deepShelf.SetBounds(left, Math.Max(pad, y), width, _deepGrid.Bottom + Px(24));
            y = _deepShelf.Bottom + Px(28);
        }
        return y;
    }

    private int LayoutOffers(int left, int width)
    {
        if (_dealsGrid.GameCount == 0) return _offersPanel.Height = 0;
        int Px(int value) => FrostyTheme.StorePixels(value, DeviceDpi);
        var fonts = FrostyTheme.StoreText(DeviceDpi);
        _offersHeading.Font = fonts.Price;
        _exploreDeals.Font = fonts.SmallBold;
        int gridW = width;
        int gridH = _dealsGrid.PreferredHeightForWidth(gridW);
        int gridY = Px(60);
        int height = gridY + gridH + Px(16);
        _offersPanel.Height = height;
        _offersInner.SetBounds(left, 0, width, height);
        _offersHeader.Padding = new Padding(0, 0, 0, Px(9));
        _exploreDeals.Width = Math.Max(Px(156),
            TextRenderer.MeasureText(_exploreDeals.Text, _exploreDeals.Font, Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width + Px(16));
        _offersHeader.SetBounds(0, Px(15), gridW, Px(35));
        _dealsGrid.SetBounds(0, gridY, gridW, gridH);
        return height;
    }

    /// <summary>Chiều rộng vùng cuộn = chiều rộng nhìn thấy; chiều cao = hero + dots + ưu đãi (động theo bề rộng cột).</summary>
    private void LayoutPageContent()
    {
        if (_pageScroll is null || _pageContent is null || _offersPanel is null) return;
        if (_layingOut || _pageScroll.ClientSize.Width <= 0) return;
        _layingOut = true;
        _pageContent.SuspendLayout();
        int offersH;
        try
        {
            var scrollW = _pageScroll.ClientSize.Width;
            int left = FrostyTheme.StoreInset(ClientSize.Width, DeviceDpi);
            int width = Math.Max(LogicalToDeviceUnits(600), ClientSize.Width - 2 * left);
            int campaignHeight = LayoutCampaign(scrollW, left, width);
            _campaign.Height = campaignHeight;
            int genreHeight = _genres.Fit(left, width);
            int linkHeight = _storeLinks.Fit(left, width);
            _budget.Height = _budget.GameCount == 0 ? 0 : _budget.PreferredHeightForWidth(scrollW);
            _wishlistDeals.Height = _wishlistDeals.GameCount == 0 ? 0 : _wishlistDeals.PreferredHeightForWidth(scrollW);
            LayoutHero(left, width);
            offersH = LayoutOffers(left, width);

            // Đợt B: chiều cao rail Gợi ý / Bạn đã chơi / cụm tab theo bề rộng cột hiện tại.
            var recoH = _railRecommended is not null && _railRecommended.GameCount > 0
                ? _railRecommended.PreferredHeightForWidth(scrollW) : 0;
            var becauseH = _railBecause is not null && _railBecause.GameCount > 0 && _railBecause.Visible
                ? _railBecause.PreferredHeightForWidth(scrollW) : 0;
            var tabsH = _tabsGames?.ContentHeight ?? 0;
            if (_railRecommended is not null) _railRecommended.Height = recoH;
            if (_railBecause is not null) _railBecause.Height = becauseH;
            if (_tabsGames is not null) _tabsGames.Height = tabsH;

            _pageContent.Height = campaignHeight + _heroPanel.Height + _dotsPanel.Height + offersH
                + recoH + becauseH + tabsH + genreHeight + _budget.Height + _wishlistDeals.Height + linkHeight;
        }
        finally
        {
            _pageContent.ResumeLayout(true);
            _layingOut = false;
        }

    }

    private void MakeScrollBackgroundsSolid()
    {
        if (_pageScroll is null) return;
        var stack = new Stack<Control>();
        stack.Push(_pageScroll);
        while (stack.Count > 0)
        {
            var c = stack.Pop();
            if (c.Tag is FrostyTheme.StoreStyled) continue;
            if (c.BackColor == Color.Transparent)
                c.BackColor = FrostyTheme.Page;
            foreach (Control child in c.Controls) stack.Push(child);
        }
    }

    private void QueueScrollPaint()
    {
        if (Disposing || IsDisposed || !_pageScroll.IsHandleCreated) return;
        if (_hoverCellGame is not null || _hoverInfo.Visible) HideHoverPreview();
        if (!_scrollPaint.Enabled) _scrollPaint.Start();
    }

    private static decimal EffectivePrice(GameDto game)
    {
        var now = DateTime.UtcNow;
        return IsSaleActive(game, now) ? game.SalePrice!.Value : game.Price;
    }

    // FINAL mục B: thể loại chỉ từ GenreNames (quan hệ N-N đã backfill chuẩn) —
    // không còn hợp nhất thẻ CapsuleTagsJson.
    private static List<string> GetAllGenres(GameDto game) => game.GenreNames.ToList();

    private static List<string> ParseStringArray(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new List<string>();
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return new List<string>();
            return doc.RootElement.EnumerateArray()
                .Where(e => e.ValueKind == JsonValueKind.String)
                .Select(e => e.GetString() ?? string.Empty)
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .ToList();
        }
        catch
        {
            return new List<string>();
        }
    }

    private void OpenDetail(int gameId)
    {
        HideHoverPreview();
        if (TryOpenDetailPage(gameId)) return;
        using var detail = ActivatorUtilities.CreateInstance<GameDetailForm>(_serviceProvider, gameId);
        detail.ShowDialog(this);
    }

    private bool TryOpenDetailPage(int gameId)
    {
        for (Control? c = this; c is not null; c = c.Parent)
        {
            if (c is Pipe_Hub.UI.Forms.Main.MainForm main)
            {
                main.OpenGameDetailPage(gameId);
                return true;
            }
        }
        return false;
    }

    private static async void SetImage(PictureBox target, string? path)
    {
        target.Image?.Dispose();
        target.Image = null;
        var request = new object();
        target.Tag = request;

        var resolved = SteamGameCard.ResolveImagePath(path);
        if (resolved is null || target.IsDisposed) return;

        try
        {
            var img = await Task.Run(() =>
            {
                using var src = Image.FromFile(resolved);
                return new Bitmap(src);
            });
            if (target.IsDisposed || !ReferenceEquals(target.Tag, request))
            {
                img.Dispose();
                return;
            }
            target.Image?.Dispose();
            target.Image = img;
        }
        catch
        {
            // Không đọc được ảnh → Paint vẽ placeholder.
        }
    }

    private void HeroArt_Paint(object? sender, PaintEventArgs e)
    {
        var bounds = _heroArt.ClientRectangle;
        FrostyTheme.DrawVerticalGradient(e.Graphics, bounds, FrostyTheme.AccentDark, FrostyTheme.StorePanelEnd);
        if (_heroArt.Image is { } image)
            FrostyTheme.DrawStoreImage(e.Graphics, image, bounds);
        else
            TextRenderer.DrawText(e.Graphics, _heroGame?.Title ?? "PIPE HUB", FrostyTheme.PageTitleFont,
                bounds, FrostyTheme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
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
