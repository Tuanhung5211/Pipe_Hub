using System.Drawing.Drawing2D;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

/// <summary>
/// Trang chủ cửa hàng đối chiếu trực tiếp với Steam Store + Pipe_Web:
/// hero ảnh lớn bên trái, panel thông tin bên phải (tên, mức đánh giá, 4 thumbnail,
/// xếp hạng, khối giá xếp chồng), lưới Ưu đãi 4x2, rail Gợi ý, rail Bạn đã chơi và cụm 3 tab + xem trước.
/// Bộ lọc + lưới thẻ đầy đủ nằm ở trang riêng ExploreForm (Đợt A).
/// Mở ở trạng thái Maximized như một trang chủ thật trong MDI.
/// </summary>
public class StorefrontForm : Form, IMessageFilter
{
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
    private FrostyButton _btnHero = null!;
    // FINAL mục B (Đợt A): bộ lọc + lưới thẻ cũ đã chuyển sang ExploreForm;
    // Trang chủ chỉ còn hero + lưới Ưu đãi. log chiều cao khi offersH thay đổi.
    private int _lastLoggedBodyHeight = -1;
    private FrostyButton _btnWishlistNav = null!;
    private FrostyButton _btnCartNav = null!;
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
    private const int HeroInfoWidth = 380;

    // Hộp thông tin game khi rê chuột lên ô Ưu đãi (kiểu popup Steam) — hiện sau 300ms,
    // theo dõi bằng _hoverWatch như cơ chế hover cũ; video preview chỉ còn ở ExploreForm.
    private readonly System.Windows.Forms.Timer _hoverWatch = new() { Interval = 100 };
    private Point _hoverOrigin;
    private readonly GameHoverInfo _hoverInfo = new();
    private readonly System.Windows.Forms.Timer _hoverInfoTimer = new() { Interval = 300 };
    private GameDto? _hoverCellGame;
    private Rectangle _hoverCellRectScreen;

    private ListBox _suggestions = null!;
    private List<GameDto> _suggestionGames = new();

    public StorefrontForm(IGameService gameService, IReviewService reviewService, IServiceProvider serviceProvider, IWishlistService wishlistService, ICartService cartService, ILibraryService libraryService)
    {
        _gameService = gameService;
        _reviewService = reviewService;
        _serviceProvider = serviceProvider;
        _wishlistService = wishlistService;
        _cartService = cartService;
        _libraryService = libraryService;
        _carouselTimer = new System.Windows.Forms.Timer { Interval = 6000 };
        _carouselTimer.Tick += (s, e) => StepFeatured(1);
        // PERF: double-buffer toàn form — cuộn trang dài không còn ghosting/vệt lặp hình.
        DoubleBuffered = true;
        InitializeComponents();
        // FINAL mục B2: bắt mọi WM_MOUSEWHEEL (kể cả trên thẻ/ListBox) để vẽ lại vùng cuộn.
        Application.AddMessageFilter(this);
        FormClosed += (s, e) => Application.RemoveMessageFilter(this);
        // T8c lần 1: layout lại theo chiều rộng nhìn thấy mỗi khi form đổi kích thước
        // (kể cả khi chỉ cửa sổ cha thu/phóng), không phó mặc cho Resize của heroPanel.
        SizeChanged += (s, e) => LayoutPageContent();
        Load += async (s, e) => await LoadGamesAsync();
        // Video nhấn mạnh: hướng người dùng tới tìm kiếm ngay khi vào trang chủ.
        Shown += (s, e) =>
        {
            try { _txtSearch.Focus(); } catch { /* ô tìm luôn tồn tại trên subnav */ }
            // Focus ban đầu có thể rơi vào control trong vùng cuộn khiến trang bị cuộn lệch khỏi đầu;
            // reset về đầu trang ngay khi hiển thị.
            _pageScroll.AutoScrollPosition = Point.Empty;
            _pageScroll.VerticalScroll.Value = 0;
        };
    }

    private void InitializeComponents()
    {
        Text = "Trang chủ cửa hàng";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(1280, 800);
        MinimumSize = new Size(880, 560);
        WindowState = FormWindowState.Maximized;
        Font = FrostyTheme.UiFont;
        AutoScaleMode = AutoScaleMode.Dpi;

        // Thanh điều hướng phụ kiểu Steam/Pipe_Web: tab bên trái + ô tìm kiếm lớn bên phải.
        var subnav = new Panel { Dock = DockStyle.Top, Height = 46, BackColor = FrostyTheme.AccentDark };
        subnav.Paint += (s, e) => FrostyTheme.DrawVerticalGradient(e.Graphics, subnav.ClientRectangle,
            Color.FromArgb(42, 71, 94), Color.FromArgb(27, 40, 56));

        // T9c Bước 5: vẽ placeholder bằng OnPaint khi Text rỗng và chưa focus (kiểm ở 1920).
        _txtSearch = new PlaceholderTextBox
        {
            // T13 mục 1: nền #316282 pha mờ trên nền tối (SearchBoxBg), chữ #c7d5e0, placeholder "tìm kiếm".
            Placeholder = "tìm kiếm",
            PlaceholderText = "tìm kiếm",
            Height = 26,
            BorderStyle = BorderStyle.None,
            BackColor = FrostyTheme.SearchBoxBg,
            ForeColor = FrostyTheme.Text,
            Font = FrostyTheme.UiFont,
            Tag = "frosty-searchbox"
        };
        _txtSearch.TextChanged += (s, e) =>
            _debounce.Debounce(() =>
            {
                if (IsDisposed) return;
                UpdateSuggestions();
            });
        var searchHost = new Panel
        {
            Dock = DockStyle.Right,
            Width = 384,
            // T13 mục 1: chừa 26px trái trong vùng đệm cho kính lúp — ô tìm bắt đầu sau icon, không đè chữ gõ.
            Padding = new Padding(38, 10, 20, 0),
            BackColor = Color.Transparent
        };
        _txtSearch.Dock = DockStyle.Fill;
        searchHost.Controls.Add(_txtSearch);
        var lblSearchIcon = new Label
        {
            Text = "🔍",
            Location = new Point(12, 10),
            Size = new Size(26, 26),
            BackColor = FrostyTheme.SearchBoxBg,
            ForeColor = FrostyTheme.Text,
            TextAlign = ContentAlignment.MiddleCenter,
            Tag = "frosty-searchbox-icon"
        };
        searchHost.Controls.Add(lblSearchIcon);
        lblSearchIcon.BringToFront();

        // FINAL mục B2 (theo PipeWeb): nút xóa (×) khi có chữ + nút kính lúp mở trang Khám phá.
        var btnSearchClear = new Button
        {
            Text = "×",
            Dock = DockStyle.Right,
            Width = 24,
            Height = 26,
            FlatStyle = FlatStyle.Flat,
            BackColor = FrostyTheme.SearchBoxBg,
            ForeColor = FrostyTheme.Text,
            Visible = false,
            Cursor = Cursors.Hand,
            Tag = "frosty-searchbox"
        };
        btnSearchClear.FlatAppearance.BorderSize = 0;
        btnSearchClear.Click += (s, e) => { _txtSearch.Clear(); _txtSearch.Focus(); };
        var btnSearchGo = new FrostyButton(primary: true)
        {
            Text = "🔍",
            Dock = DockStyle.Right,
            Width = 34,
            Height = 26
        };
        btnSearchGo.Click += (s, e) => OpenExploreFromHome(_txtSearch.Text.Trim(), null, null);
        searchHost.Controls.Add(btnSearchClear);
        searchHost.Controls.Add(btnSearchGo);
        _txtSearch.TextChanged += (s, e) => btnSearchClear.Visible = _txtSearch.TextLength > 0;

        // FINAL mục B2: nút Yêu thích (n) + Giỏ hàng (n) bên phải thanh phụ (theo PipeWeb).
        var pillsPanel = new Panel
        {
            Dock = DockStyle.Right,
            Width = 236,
            Padding = new Padding(0, 10, 12, 10),
            BackColor = Color.Transparent
        };
        _btnWishlistNav = new FrostyButton(secondary: true)
        {
            Text = "★ Yêu thích (0)",
            Location = new Point(0, 10),
            Size = new Size(112, 26)
        };
        _btnWishlistNav.Click += (s, e) => OpenWishlistFromHome();
        _btnCartNav = new FrostyButton(primary: true, buy: true)
        {
            Text = "Giỏ hàng (0)",
            Location = new Point(118, 10),
            Size = new Size(112, 26)
        };
        _btnCartNav.Click += (s, e) => OpenCartFromHome();
        pillsPanel.Controls.Add(_btnWishlistNav);
        pillsPanel.Controls.Add(_btnCartNav);

        var tabsFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent,
            Padding = new Padding(8, 6, 0, 0),
            WrapContents = false
        };
        foreach (var (mode, label) in new[]
        {
            ("all", "Cửa hàng"),
            ("sale", "Ưu đãi đặc biệt"),
            ("bestselling", "Bán chạy nhất"),
            ("topcharts", "Top Charts")
        })
        {
            var btn = new Button
            {
                Text = label,
                Tag = mode,
                AutoSize = true,
                Height = 32,
                Padding = new Padding(10, 0, 10, 0),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Font = FrostyTheme.HeaderFont
            };
            btn.FlatAppearance.BorderSize = 0;
            var capturedMode = mode;
            btn.Click += (s, e) => ActivateSubnavTab(capturedMode);
            tabsFlow.Controls.Add(btn);
            _storefrontTabs.Add((mode, btn));
        }

        subnav.Controls.Add(tabsFlow);
        subnav.Controls.Add(searchHost);
        subnav.Controls.Add(pillsPanel);
        SetSubnavActive("all");

        // ===== Hero: ảnh lớn bên trái + panel thông tin bên phải (như Steam/Pipe_Web) =====
        _heroPanel = new Panel { Dock = DockStyle.Top, Height = 344, BackColor = Color.Transparent };
        var heroPanel = _heroPanel;
        heroPanel.MouseEnter += (s, e) => _carouselTimer?.Stop();
        heroPanel.MouseLeave += (s, e) => _carouselTimer?.Start();

        // Khối hero căn giữa, rộng tối đa 1200px như Steam (ngoài khối này là nền panel).
        _heroInner = new Panel { BackColor = FrostyTheme.Panel };

        _heroInfo = new Panel
        {
            // Định vị tuyệt đối trong _heroInner do heroPanel.Resize căn chỉnh (tránh lệch Top khi docking).
            Width = HeroInfoWidth,
            // T13 mục 2: một nền Panel duy nhất — bỏ ô tối thừa quanh tên/khu vực giá.
            BackColor = FrostyTheme.Panel,
            Padding = new Padding(14)
        };
        var heroInfo = _heroInfo;

        // T8f: control tự vẽ (WordBreak|EndEllipsis trong ClientRectangle) — tên dài
        // xuống tối đa 2 dòng, vẫn dài thì … ở dòng cuối; thay Label thường ở T8d/T8e.
        _lblHeroTitle = new HeroTitleLabel { Text = "Đang tải…" };
        _badgeHeroReviews = new ReviewBadge
        {
            Dock = DockStyle.Top,
            Height = 20,
            Font = FrostyTheme.HeaderFont,
            BackColor = FrostyTheme.Panel
        };
        _lblHeroMeta = new Label
        {
            Dock = DockStyle.Top,
            AutoSize = false,
            Height = 20,
            ForeColor = FrostyTheme.TextMuted,
            BackColor = FrostyTheme.Panel,
            AutoEllipsis = true
        };

        _heroThumbs = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            // FINAL: cao 146px (trước 110px) bù từ nhãn tên hero thu 80->48px — ô thumbnail bớt dài-dẹt.
            Height = 146,
            Margin = new Padding(0, 4, 0, 4),
            ColumnCount = 2,
            RowCount = 2,
            BackColor = FrostyTheme.Panel
        };
        var thumbs = _heroThumbs;
        thumbs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        thumbs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        thumbs.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        thumbs.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        for (var i = 0; i < _thumbBoxes.Length; i++)
        {
            var pic = new PictureBox
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(3),
                SizeMode = PictureBoxSizeMode.Normal,
                BackColor = FrostyTheme.Panel,
                Cursor = Cursors.Hand
            };
            pic.Paint += Thumb_Paint;
            // Rê chuột vào thumbnail thì ảnh lớn đổi theo (như Steam).
            var capturedThumb = i;
            pic.MouseEnter += (s, e) => ShowHeroShot(capturedThumb);
            _thumbBoxes[i] = pic;
            thumbs.Controls.Add(pic, i % 2, i / 2);
        }

        _lblHeroRank = new Label
        {
            Dock = DockStyle.Top,
            AutoSize = false,
            Height = 20,
            Font = FrostyTheme.HeaderFont,
            ForeColor = FrostyTheme.Lime,
            BackColor = FrostyTheme.Panel,
            // T9 Bước 3: không cắt cụt chữ khi nhãn hẹp ở 1920.
            AutoEllipsis = true
        };
        _btnHero = new FrostyButton(secondary: true)
        {
            Text = "Xem chi tiết",
            Anchor = AnchorStyles.Left | AnchorStyles.Bottom,
            // T14 mục 5: nút nằm giữa hàng đáy 52px (tâm 26) — cùng hàng với khối giá bên phải.
            Location = new Point(0, 9),
            Size = new Size(120, 34)
        };
        _btnHero.Click += (s, e) => { if (_heroGame is not null) OpenDetail(_heroGame.Id); };

        // FINAL mục B3 (theo PipeWeb): khối giá hero xếp chồng bên phải —
        // chip % trên cùng, giá gốc gạch ngang ở giữa, giá cuối lớn ở dưới.
        _lblHeroBadge = new Label
        {
            Text = "-0%",
            AutoSize = false,
            Size = new Size(64, 17),
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            ForeColor = FrostyTheme.Lime,
            BackColor = FrostyTheme.DiscountBg,
            TextAlign = ContentAlignment.MiddleCenter,
            Visible = false
        };
        _lblHeroOldPrice = new Label
        {
            AutoSize = false,
            Size = new Size(130, 15),
            Font = new Font("Segoe UI", 9F, FontStyle.Strikeout),
            ForeColor = FrostyTheme.TextMuted,
            TextAlign = ContentAlignment.MiddleRight,
            Visible = false
        };
        _lblHeroFinalPrice = new Label
        {
            AutoSize = false,
            Size = new Size(140, 22),
            Font = new Font("Segoe UI", 13F, FontStyle.Bold),
            ForeColor = Color.White,
            TextAlign = ContentAlignment.MiddleRight
        };
        _priceBlock = new Panel
        {
            Dock = DockStyle.Right,
            Width = 216,
            BackColor = FrostyTheme.Panel,
            Padding = new Padding(6, 2, 6, 2)
        };
        _priceBlock.Controls.Add(_lblHeroBadge);
        _priceBlock.Controls.Add(_lblHeroOldPrice);
        _priceBlock.Controls.Add(_lblHeroFinalPrice);

        // Hàng đáy panel hero: nút bên trái, khối giá Dock phải bám mép phải (thẳng với mép thumbnail).
        _heroBottomPanel = new Panel { Dock = DockStyle.Bottom, Height = 52, BackColor = Color.Transparent, Tag = "frosty-transparent" };
        _heroBottomPanel.Controls.Add(_btnHero);
        _heroBottomPanel.Controls.Add(_priceBlock);

        // Dock.Top xếp từ dưới lên trên theo thứ tự thêm vào.
        heroInfo.Controls.Add(_lblHeroRank);
        heroInfo.Controls.Add(thumbs);
        heroInfo.Controls.Add(_lblHeroMeta);
        heroInfo.Controls.Add(_badgeHeroReviews);
        heroInfo.Controls.Add(_lblHeroTitle);
        heroInfo.Controls.Add(_heroBottomPanel);

        _heroArt = new PictureBox
        {
            Width = 599,
            SizeMode = PictureBoxSizeMode.Normal,
            BackColor = FrostyTheme.Panel
        };
        _heroArt.Paint += HeroArt_Paint;

        _heroInner.Controls.Add(_heroArt);
        _heroInner.Controls.Add(heroInfo);
        heroPanel.Controls.Add(_heroInner);

        // Mũi tên carousel hai bên hero như Steam.
        _btnPrevHero = new Button
        {
            Text = "‹",
            Size = new Size(42, 64),
            Location = new Point(8, 138),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(120, 27, 40, 56),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 20F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        _btnPrevHero.FlatAppearance.BorderSize = 0;
        _btnPrevHero.Click += (s, e) => StepFeatured(-1);

        _btnNextHero = new Button
        {
            Text = "›",
            Size = new Size(42, 64),
            Location = new Point(600, 138),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(120, 27, 40, 56),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 20F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        _btnNextHero.FlatAppearance.BorderSize = 0;
        _btnNextHero.Click += (s, e) => StepFeatured(1);

        heroPanel.Controls.Add(_btnPrevHero);
        heroPanel.Controls.Add(_btnNextHero);
        _btnPrevHero.BringToFront();
        _btnNextHero.BringToFront();
        heroPanel.Resize += (s, e) => LayoutHero();

        // Hàng dots điều hướng carousel ngay dưới hero.
        _dotsPanel = new Panel { Dock = DockStyle.Top, Height = 20, BackColor = Color.Transparent };
        _dotsPanel.Resize += (s, e) => PositionDots();

        // ===== Ưu đãi đặc biệt kiểu PipeWeb: tiêu đề + nút khám phá, lưới 4x2 capsule tự vẽ =====
        var offersPanel = new Panel { Dock = DockStyle.Top, Height = 274, BackColor = FrostyTheme.Page };
        _offersPanel = offersPanel;
        // Hàng Ưu đãi nằm trong cùng cột giữa với hero (mép trái/phải trùng nhau).
        _offersInner = new Panel { BackColor = FrostyTheme.Page };
        var offersInner = _offersInner;
        var offersHeader = new Panel { Dock = DockStyle.Top, Height = 36, BackColor = FrostyTheme.Page };
        var lblOffers = new Label
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(12, 8, 0, 0),
            Text = "Ưu đãi đặc biệt",
            Font = new Font("Segoe UI", 13F, FontStyle.Bold),
            ForeColor = Color.White,
            BackColor = FrostyTheme.Page
        };
        var btnDealsExplore = new FrostyButton(secondary: true)
        {
            Dock = DockStyle.Right,
            Width = 230,
            Height = 28,
            Margin = new Padding(0, 4, 0, 4),
            Text = "Khám phá trang Ưu đãi & Sự kiện"
        };
        btnDealsExplore.Click += (s, e) => OpenExploreFromHome(null, null, "sale");
        offersHeader.Controls.Add(lblOffers);
        offersHeader.Controls.Add(btnDealsExplore);

        _dealsGrid = new DealsGridControl { Dock = DockStyle.Top };
        _dealsGrid.GameClicked += game => OpenDetail(game.Id);
        _dealsGrid.CellHovered += DealsCellHovered;

        offersInner.Controls.Add(_dealsGrid);
        offersInner.Controls.Add(offersHeader);
        offersPanel.Controls.Add(offersInner);
        offersPanel.Resize += (s, e) =>
        {
            CenterInColumn(offersInner, offersPanel.Width);
            offersInner.Location = new Point(offersInner.Left, 0);
            offersInner.Size = new Size(offersInner.Width, offersPanel.Height);
        };

        // FINAL mục B (Đợt A): bộ lọc + lưới thẻ đã chuyển sang ExploreForm (trang riêng).
        // Đợt B: thêm rail Gợi ý cá nhân hóa, rail Bạn đã chơi và cụm 3 tab + xem trước (dưới Ưu đãi).
        _railRecommended = new CapsuleRailControl
        {
            Dock = DockStyle.Top,
            RailTitle = "Gợi ý dựa trên các game bạn chơi"
        };
        _railRecommended.GameClicked += game => OpenDetail(game.Id);
        _railRecommended.CellHovered += DealsCellHovered;

        _railBecause = new CapsuleRailControl
        {
            Dock = DockStyle.Top,
            ShowTags = true,
            Visible = false
        };
        _railBecause.GameClicked += game => OpenDetail(game.Id);
        _railBecause.CellHovered += DealsCellHovered;

        _tabsGames = new GamesTabControl { Dock = DockStyle.Top };
        _tabsGames.GameClicked += game => OpenDetail(game.Id);
        _tabsGames.SeeMoreClicked += key => OpenExploreFromHome(null, null, key switch
        {
            "hot" => "bestselling",
            "sale" => "sale",
            _ => null
        });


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
        _pageContent.Controls.Add(_tabsGames);
        _pageContent.Controls.Add(_railBecause);
        _pageContent.Controls.Add(_railRecommended);
        _pageContent.Controls.Add(offersPanel);
        _pageContent.Controls.Add(_dotsPanel);
        _pageContent.Controls.Add(heroPanel);
        _pageScroll.Controls.Add(_pageContent);
        _pageScroll.Resize += (s, e) => LayoutPageContent();
        // FINAL mục B2: cuộn bằng thanh cuộn/chuột phải vẽ lại toàn bộ vùng cuộn.
        _pageScroll.Scroll += (s, e) => _pageScroll.Invalidate(true);
        _pageScroll.MouseWheel += (s, e) => _pageScroll.Invalidate(true);

        Controls.Add(_pageScroll);
        Controls.Add(subnav);
        Controls.Add(_statusStrip);
        // T13 mục 5: nền form gradient #1b2838→#171a21 thay cho Page đặc — hai bên cột nội dung liền mạch.
        Paint += (s, e) => FrostyTheme.PaintPageGradient(this, e);
        LayoutPageContent();

        // FINAL mục B (Đợt A): hộp thông tin khi hover ô Ưu đãi (video preview đã chuyển sang ExploreForm).
        _hoverWatch.Tick += (_, _) =>
        {
            if (_hoverCellGame is null || !Visible) { HideHoverPreview(); return; }
            if (_hoverCellRectScreen.Location != _hoverOrigin || !_hoverCellRectScreen.Contains(Cursor.Position)) HideHoverPreview();
        };
        _hoverInfoTimer.Tick += (_, _) =>
        {
            _hoverInfoTimer.Stop();
            if (_hoverCellGame is not null && Visible) ShowHoverInfoAt(_hoverCellGame, _hoverCellRectScreen);
        };
        Controls.Add(_hoverInfo);
        _hoverInfo.Visible = false;

        _suggestions = new ListBox
        {
            Visible = false,
            BackColor = FrostyTheme.Panel,
            ForeColor = FrostyTheme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            IntegralHeight = false
        };
        _suggestions.Click += (s, e) =>
        {
            var i = _suggestions.SelectedIndex;
            _suggestions.Visible = false;
            if (i >= 0 && i < _suggestionGames.Count) OpenDetail(_suggestionGames[i].Id);
        };
        _txtSearch.KeyDown += (s, e) =>
        {
            // T9 Bước 4: Enter chuyển sang trang Tìm kiếm với từ khóa hiện tại.
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                OpenSearchWithKeyword(_txtSearch.Text.Trim());
            }
            else if (e.KeyCode == Keys.Escape) _suggestions.Visible = false;
        };
        Controls.Add(_suggestions);

        // Đánh dấu panel trong suốt để ApplyAll không ghi đè nền (lộ gradient của _pageContent).
        heroPanel.Tag = "frosty-transparent";
        offersPanel.Tag = "frosty-transparent";
        offersInner.Tag = "frosty-transparent";
        offersHeader.Tag = "frosty-transparent";
        _dotsPanel.Tag = "frosty-transparent";
        // heroInfo giữ nền Panel (T13 mục 2) — không gắn frosty-panelsoft để ApplyAll không đổi về PanelSoft.

        FrostyTheme.ApplyAll(this);
        // FINAL mục B1: trong vùng cuộn không còn nền trong suốt — chuyển mọi BackColor trong suốt
        // về màu đặc (Page; riêng cây sidebar là PanelSoft) để khi cuộn không để lại vệt lặp.
        MakeScrollBackgroundsSolid();
        // FINAL mục B6: nền quanh nút "Xem chi tiết" và khối giá hero cùng màu với panel hero.
        _btnHero.BackColor = heroInfo.BackColor;
        _priceBlock.BackColor = heroInfo.BackColor;
        _heroBottomPanel.BackColor = heroInfo.BackColor;
        this.RegisterShortcut(Keys.Control | Keys.F, () => _txtSearch.Focus());
        this.RegisterShortcut(Keys.F5, async () => await LoadGamesAsync());
    }

    private void OpenSearchWithKeyword(string keyword)
    {
        _suggestions.Visible = false;
        // FINAL mục B: Enter ở ô tìm mở trang Khám phá với từ khóa (trang riêng có bộ lọc + lưới).
        OpenExploreFromHome(keyword, null, null);
    }

    // FINAL mục B2: 4 tab thanh phụ đều có tác dụng thật —
    // Cửa hàng: cuộn về đầu trang; Ưu đãi đặc biệt: cuộn tới mục Ưu đãi;
    // Bán chạy nhất / Top Charts: mở trang Khám phá với chế độ sắp xếp tương ứng.
    private void ActivateSubnavTab(string mode)
    {
        SetSubnavActive(mode);
        switch (mode)
        {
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
            btn.BackColor = active ? FrostyTheme.AccentDark : Color.Transparent;
            btn.ForeColor = active ? Color.White : FrostyTheme.Text;
            btn.FlatAppearance.BorderColor = active ? FrostyTheme.Accent : FrostyTheme.Border;
            // T13 mục 1/6: font giữ nguyên mọi tab — chỉ đổi màu nền/chữ tab đang chọn.
        }
    }

    private void ScrollHomeTop()
    {
        if (_pageScroll is null || _pageScroll.IsDisposed) return;
        _pageScroll.AutoScrollPosition = Point.Empty;
        _pageScroll.Invalidate(true);
    }

    private void ScrollToOffers()
    {
        if (_pageScroll is null || _pageContent is null || _offersInner is null) return;
        var targetY = (_offersInner.Parent?.Top ?? 0) + _offersInner.Top;
        var max = Math.Max(0, _pageContent.Height - _pageScroll.ClientSize.Height);
        _pageScroll.VerticalScroll.Value = Math.Clamp(targetY, 0, max);
        _pageScroll.Invalidate(true);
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
            _btnWishlistNav.Text = $"★ Yêu thích ({wishlist.Count})";
            _btnCartNav.Text = $"Giỏ hàng ({cart.Count})";
        }
        catch { /* chưa đọc được số đếm thì giữ nguyên nhãn (0) */ }
    }

    private void SetFeatured(int index)
    {
        if (_featuredGames.Count == 0) return;
        _featuredIndex = ((index % _featuredGames.Count) + _featuredGames.Count) % _featuredGames.Count;
        _heroGame = _featuredGames[_featuredIndex];
        UpdateHero();
        UpdateDots();
    }

    private void StepFeatured(int direction) => SetFeatured(_featuredIndex + direction);

    private void BuildDots()
    {
        _dotsPanel.Controls.Clear();
        _dotLabels.Clear();
        for (var i = 0; i < _featuredGames.Count; i++)
        {
            var dot = new Label
            {
                Text = "●",
                Size = new Size(22, 20),
                TextAlign = ContentAlignment.MiddleCenter,
                Cursor = Cursors.Hand,
                ForeColor = FrostyTheme.TextMuted,
                BackColor = FrostyTheme.Page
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
            _dotLabels[i].ForeColor = i == _featuredIndex ? FrostyTheme.Accent : FrostyTheme.TextMuted;
        }
    }

    private void PositionDots()
    {
        if (_dotsPanel is null || _dotLabels.Count == 0) return;
        var total = _dotLabels.Count * 22;
        var startX = Math.Max(0, (_dotsPanel.Width - total) / 2);
        for (var i = 0; i < _dotLabels.Count; i++)
        {
            _dotLabels[i].Location = new Point(startX + i * 22, 0);
        }
    }

    // FINAL mục B (Đợt A): hover lên ô lưới Ưu đãi -> hộp thông tin sau 300ms (kiểu popup Steam).
    private void DealsCellHovered(GameDto? game, Rectangle screenRect)
    {
        if (game is null)
        {
            HideHoverPreview();
            return;
        }
        if (ReferenceEquals(_hoverCellGame, game) && _hoverCellRectScreen == screenRect) return;
        _hoverCellGame = game;
        _hoverCellRectScreen = screenRect;
        _hoverOrigin = screenRect.Location;
        _hoverWatch.Start();
        _hoverInfoTimer.Stop();
        _hoverInfoTimer.Start();
    }

    private void ShowHoverInfoAt(GameDto game, Rectangle screenRect)
    {
        if (IsDisposed) return;
        _hoverInfo.Bind(game);
        var boxW = _hoverInfo.Width;
        var boxH = _hoverInfo.Height;
        var cardClient = PointToClient(screenRect.Location);

        var x = cardClient.X + screenRect.Width + 8;
        var arrowRight = false;
        if (x + boxW > ClientSize.Width - 8)
        {
            x = cardClient.X - 8 - boxW;
            arrowRight = true;
        }
        x = Math.Clamp(x, 8, Math.Max(8, ClientSize.Width - boxW - 8));
        var y = Math.Clamp(cardClient.Y, 8, Math.Max(8, ClientSize.Height - boxH - 8));

        _hoverInfo.ArrowOnRight = arrowRight;
        _hoverInfo.ArrowOffsetY = Math.Clamp(cardClient.Y + screenRect.Height / 2 - y, 16, Math.Max(16, boxH - 16));
        _hoverInfo.Location = new Point(x, y);
        _hoverInfo.Visible = true;
        _hoverInfo.BringToFront();
    }

    private void HideHoverPreview()
    {
        _hoverWatch.Stop();
        _hoverInfoTimer.Stop();
        _hoverInfo.Visible = false;
        _hoverCellGame = null;
    }

    private void UpdateSuggestions()
    {
        if (_suggestions is null || _games.Count == 0 || string.IsNullOrWhiteSpace(_txtSearch.Text))
        {
            if (_suggestions is not null) _suggestions.Visible = false;
            return;
        }

        var term = _txtSearch.Text.Trim();
        _suggestionGames = _games
            .Where(g => g.Title.Contains(term, StringComparison.OrdinalIgnoreCase))
            .Take(8)
            .ToList();
        _suggestions.Items.Clear();
        foreach (var g in _suggestionGames)
        {
            var price = EffectivePrice(g);
            _suggestions.Items.Add($"{g.Title} — {(price <= 0 ? "Miễn phí" : $"{price:N0}đ")}");
        }

        if (_suggestionGames.Count == 0)
        {
            _suggestions.Visible = false;
            return;
        }

        var loc = PointToClient(_txtSearch.PointToScreen(Point.Empty));
        _suggestions.Location = new Point(loc.X, loc.Y + _txtSearch.Height + 2);
        _suggestions.Size = new Size(Math.Max(320, _txtSearch.Width), Math.Min(180, _suggestionGames.Count * 22 + 4));
        _suggestions.Visible = true;
        _suggestions.BringToFront();
    }

    private async Task LoadGamesAsync()
    {
        await this.RunSafeAsync(async () =>
        {
            _games = (await _gameService.GetAllVisibleAsync()).ToList();
            if (IsDisposed) return; // Đã chuyển trang trong lúc đang tải — hủy phần còn lại.

            // FINAL mục B3 (theo PipeWeb): thứ tự tuyển hero = spotlight → special → discount → tên.
            _featuredGames = _games
                .Where(g => !string.IsNullOrWhiteSpace(g.CoverImagePath))
                .OrderByDescending(g => g.IsSpotlight)
                .ThenByDescending(g => g.IsSpecialOffer)
                .ThenByDescending(g => g.SalePrice.HasValue && g.Price > 0
                    ? (1 - (double)g.SalePrice.Value / (double)g.Price)
                    : 0)
                .ThenBy(g => g.Title)
                .Take(5)
                .ToList();
            if (_featuredGames.Count == 0) _featuredGames = _games.Take(5).ToList();
            BuildDots();
            SetFeatured(0);
            _carouselTimer?.Start();
            BuildOffers();
            BuildTabs();
            _ = BuildPersonalRailsAsync();

            _lblCount.Text = $"{_games.Count} game";
            _ = LoadStoreCountsAsync();
        });
    }

    private void UpdateHero()
    {
        if (_heroGame is null)
        {
            _lblHeroTitle.Text = "Chưa có game nào";
            _badgeHeroReviews.Text = string.Empty;
            _lblHeroMeta.Text = string.Empty;
            _lblHeroBadge.Visible = false;
            _lblHeroOldPrice.Visible = false;
            _lblHeroFinalPrice.Text = string.Empty;
            _lblHeroRank.Text = string.Empty;
            return;
        }

        _lblHeroTitle.Text = _heroGame.Title;
        _ = LoadHeroBadgeAsync(_heroGame);
        var heroGenres = string.Join(", ", GetAllGenres(_heroGame).Take(3));
        var heroPublisher = FrostyTheme.DisplayPublisher(_heroGame.PublisherName, null);
        _lblHeroMeta.Text = string.IsNullOrEmpty(heroPublisher)
            ? heroGenres
            : heroGenres.Length == 0 ? heroPublisher : $"{heroPublisher} · {heroGenres}";

        var rank = _games.OrderByDescending(g => g.SteamReviewCount).ToList().FindIndex(g => g.Id == _heroGame.Id) + 1;
        _lblHeroRank.Text = rank > 0 ? $"↗ Xếp hạng #{rank} theo lượt đánh giá" : string.Empty;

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

        var shots = ParseStringArray(_heroGame.ScreenshotsJson);
        _heroShots.Clear();
        _heroShots.AddRange(shots);
        SetImage(_heroArt, CapsulePath(_heroGame) ?? shots.FirstOrDefault());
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
        var now = DateTime.UtcNow;
        var offers = _games.Where(g => IsSaleActive(g, now))
            .OrderByDescending(g => g.SalePrice.HasValue && g.Price > 0
                ? (1 - (double)g.SalePrice.Value / (double)g.Price)
                : 0)
            .ThenByDescending(g => g.SteamReviewCount)
            .Take(8)
            .ToList();

        _dealsGrid.Bind(offers, _cache);
        LayoutPageContent();
    }

    // Đợt B: cụm 3 tab theo ListGroup như PipeWeb (new/hot/sale, tối đa 10 mỗi tab,
    // ưu tiên game mẫu Steam theo FrostyKey rồi Id).
    private void BuildTabs()
    {
        Dictionary<string, IReadOnlyList<GameDto>> Group(string key) => new()
        {
            [key] = _games
                .Where(g => string.Equals(g.ListGroup, key, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(g => g.FrostyKey?.StartsWith("steam-", StringComparison.OrdinalIgnoreCase) == true)
                .ThenBy(g => g.Id)
                .Take(10)
                .ToList()
        };

        var groups = new Dictionary<string, IReadOnlyList<GameDto>>(Group("new"));
        foreach (var kv in Group("hot")) groups[kv.Key] = kv.Value;
        foreach (var kv in Group("sale")) groups[kv.Key] = kv.Value;

        _tabsGames.Bind(groups, _cache);
        LayoutPageContent();
    }

    // Đợt B: rail Gợi ý (chấm điểm theo thể loại/thẻ của game đã sở hữu + yêu thích, như
    // GetRecommendedGamesAsync của PipeWeb) và rail Bạn đã chơi (cùng thể loại với game chơi
    // nhiều nhất — không có game sở hữu thì ẩn rail này, không bịa quan hệ).
    private async Task BuildPersonalRailsAsync()
    {
        try
        {
            var library = await _libraryService.GetMyLibraryAsync();
            var wishlist = await _wishlistService.GetMyWishlistAsync();
            if (IsDisposed) return;

            var interactedIds = new HashSet<int>(
                library.Select(l => l.GameId).Concat(wishlist.Select(w => w.GameId)));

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

    /// <summary>Đường dẫn capsule 616x353 nếu đã tải (T1), không có thì giữ cover.jpg.</summary>
    private static string? CapsulePath(GameDto game)
    {
        var cover = game.CoverImagePath;
        if (string.IsNullOrWhiteSpace(cover)) return null;
        var capsule = cover.Replace("cover.jpg", "capsule_616x353.jpg");
        return SteamGameCard.ResolveImagePath(capsule) is not null ? capsule : cover;
    }

    /// <summary>Thumbnail phủ kín ô như ảnh chụp Steam (cắt giữa, không méo, không letterbox).</summary>
    private static void Thumb_Paint(object? sender, PaintEventArgs e)
    {
        if (sender is not PictureBox pic || pic.Image is null) return;
        var img = pic.Image;
        var bounds = pic.ClientRectangle;
        if (img.Width <= 0 || img.Height <= 0 || bounds.Width <= 0 || bounds.Height <= 0) return;
        var scale = Math.Max((double)bounds.Width / img.Width, (double)bounds.Height / img.Height);
        var w = (int)(img.Width * scale);
        var h = (int)(img.Height * scale);
        var x = (bounds.Width - w) / 2;
        var y = (bounds.Height - h) / 2;
        e.Graphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
        e.Graphics.DrawImage(img, x, y, w, h);
    }

    /// <summary>Chiều rộng cột nội dung theo PipeWeb: tối đa 1400px ở màn rộng, co lại theo viewport ở màn hẹp.</summary>
    private static int ContentColumnWidth(int availableWidth)
    {
        if (availableWidth >= 1500) return 1400;
        return Math.Min(1400, Math.Max(280, availableWidth - 32));
    }

    private static int ContentColumnX(int availableWidth) =>
        Math.Max(0, (availableWidth - ContentColumnWidth(availableWidth)) / 2);

    private static void CenterInColumn(Control inner, int availableWidth)
    {
        inner.Left = ContentColumnX(availableWidth);
        inner.Width = ContentColumnWidth(availableWidth);
    }

    /// <summary>
    /// Layout khối hero từ bề rộng viewport hiện tại (T8c): căn giữa khối hero rộng tối đa
    /// 1200px; ảnh trái giữ tỉ lệ capsule 616x353 (rộng tối đa 616px = kích thước gốc).
    /// Được gọi từ LayoutPageContent sau khi đặt bề rộng cột nội dung — không chỉ từ
    /// Resize của heroPanel (bề rộng heroPanel có thể trễ một nhịp khi thu/phóng cửa sổ).
    /// </summary>
    private void LayoutHero()
    {
        if (_heroPanel is null || _heroInner is null) return;
        var heroPanel = _heroPanel;
        var viewportW = _pageScroll is not null && _pageScroll.ClientRectangle.Width > 100
            ? _pageScroll.ClientRectangle.Width
            : heroPanel.ClientSize.Width;
        var availW = Math.Max(320, viewportW - 32);
        var innerW = Math.Min(ContentColumnWidth(availW), availW);
        var innerX = Math.Max(0, (viewportW - innerW) / 2);
        _heroInner.Location = new Point(innerX, 0);
        _heroInner.Size = new Size(innerW, heroPanel.Height);

        var artW = Math.Min(616, Math.Max(300, innerW - 380));
        _heroArt.Location = new Point(0, 0);
        _heroArt.Size = new Size(artW, heroPanel.Height);
        _heroInfo.Width = Math.Max(320, innerW - artW);
        _heroInfo.Height = heroPanel.Height;
        _heroInfo.Location = new Point(innerW - _heroInfo.Width, 0);
        // Label Dock.Top cần bề rộng tường minh (AutoSize=false): trừ Padding 14 hai bên của heroInfo.
        _lblHeroTitle.Width = Math.Max(80, _heroInfo.Width - 28);
        _lblHeroMeta.Width = Math.Max(80, _heroInfo.Width - 28);
        _lblHeroRank.Width = Math.Max(80, _heroInfo.Width - 28);
        _heroThumbs.Width = Math.Max(200, _heroInfo.Width - 28);
        // Khối giá Dock phải trong hàng đáy: luôn bám mép phải panel (thẳng với mép phải thumbnail).
        _priceBlock.Width = Math.Max(120, _heroBottomPanel.Width - 150);
        _lblHeroBadge.Location = new Point(_priceBlock.Width - 70, 0);
        _lblHeroOldPrice.Location = new Point(_priceBlock.Width - 136, 17);
        _lblHeroFinalPrice.Location = new Point(_priceBlock.Width - 146, 30);

        _btnPrevHero.Location = new Point(innerX + 8, (heroPanel.Height - 64) / 2);
        _btnNextHero.Location = new Point(Math.Max(innerX + 58, innerX + artW - 50), (heroPanel.Height - 64) / 2);
    }

    /// <summary>Chiều rộng vùng cuộn = chiều rộng nhìn thấy; chiều cao = hero + dots + ưu đãi (động theo bề rộng cột).</summary>
    private void LayoutPageContent()
    {
        if (_pageScroll is null || _pageContent is null || _offersPanel is null) return;
        var w = _pageScroll.ClientRectangle.Width > 100 ? _pageScroll.ClientRectangle.Width : ClientSize.Width;
        if (w <= 0) return;

        _pageContent.SuspendLayout();
        int offersH;
        try
        {
            var scrollW = _pageScroll.ClientSize.Width;
            var availW = Math.Max(320, scrollW - 32);
            var innerW = Math.Min(ContentColumnWidth(availW), availW);
            var innerX = Math.Max(0, (scrollW - innerW) / 2);
            _heroInner.Location = new Point(innerX, 0);
            _heroInner.Size = new Size(innerW, _heroPanel.Height);
            LayoutHero();

            var gridH = _dealsGrid is not null ? _dealsGrid.PreferredHeightForWidth(innerW) : 0;
            offersH = 36 + gridH;
            _offersPanel.Height = offersH;
            if (_offersInner is not null)
            {
                _offersInner.Location = new Point(innerX, 0);
                _offersInner.Size = new Size(innerW, offersH);
            }
            if (_dealsGrid is not null) _dealsGrid.Size = new Size(innerW, gridH);

            // Đợt B: chiều cao rail Gợi ý / Bạn đã chơi / cụm tab theo bề rộng cột hiện tại.
            var recoH = _railRecommended is not null && _railRecommended.Visible
                ? _railRecommended.PreferredHeightForWidth(scrollW) : 0;
            var becauseH = _railBecause is not null && _railBecause.Visible
                ? _railBecause.PreferredHeightForWidth(scrollW) : 0;
            var tabsH = _tabsGames is not null ? _tabsGames.PreferredHeightForWidth(scrollW) : 0;
            if (_railRecommended is not null) _railRecommended.Height = recoH;
            if (_railBecause is not null) _railBecause.Height = becauseH;
            if (_tabsGames is not null) _tabsGames.Height = tabsH;

            _pageContent.Height = _heroPanel.Height + _dotsPanel.Height + offersH + recoH + becauseH + tabsH;
        }
        finally
        {
            _pageContent.PerformLayout();
            _pageContent.ResumeLayout(true);
        }

        if (_pageContent.Height != _lastLoggedBodyHeight)
        {
            _lastLoggedBodyHeight = _pageContent.Height;
            try
            {
                System.IO.File.AppendAllText(
                    Path.Combine(AppContext.BaseDirectory, "storefront-layout.log"),
                    $"pageContentH={_pageContent.Height} offersH={offersH} reco={_railRecommended?.GameCount ?? -1} because={_railBecause?.GameCount ?? -1} tabRows={_tabsGames?.CurrentRowCount ?? -1} deals={_dealsGrid?.GameCount ?? -1} games={_games.Count}\n");
            }
            catch { }
        }
    }

    // FINAL mục B1/B2: chuyển mọi nền trong suốt trong vùng cuộn về màu đặc; bắt WM_MOUSEWHEEL
    // ở message filter (kể cả khi con lăn đặt trên thẻ/ListBox) để vùng cuộn vẽ lại toàn bộ.
    private void MakeScrollBackgroundsSolid()
    {
        if (_pageScroll is null) return;
        var stack = new Stack<Control>();
        stack.Push(_pageScroll);
        while (stack.Count > 0)
        {
            var c = stack.Pop();
            if (c.BackColor == Color.Transparent)
                c.BackColor = FrostyTheme.Page;
            foreach (Control child in c.Controls) stack.Push(child);
        }
    }

    public bool PreFilterMessage(ref Message m)
    {
        // WM_MOUSEWHEEL = 0x020A — vẽ lại toàn bộ vùng cuộn sau mỗi nấc lăn (kể cả trên thẻ/ListBox).
        if (m.Msg == 0x020A && _pageScroll is not null && !_pageScroll.IsDisposed)
        {
            _pageScroll.Invalidate(true);
            HideHoverPreview();
        }
        return false;
    }

    private static bool IsSaleActive(GameDto game, DateTime now) =>
        game.SalePrice.HasValue
        && game.Price > 0
        && game.SalePrice.Value < game.Price
        && (game.SaleStartAt is null || game.SaleStartAt.Value <= now)
        && (game.SaleEndAt is null || game.SaleEndAt.Value >= now);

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

        var resolved = SteamGameCard.ResolveImagePath(path);
        if (resolved is null || target.IsDisposed) return;

        try
        {
            var img = await Task.Run(() =>
            {
                using var src = Image.FromFile(resolved);
                return new Bitmap(src);
            });
            if (target.IsDisposed)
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
        if (_heroArt.Image is not null)
        {
            // Phủ kín khung hero như capsule Steam (cắt giữa ảnh, không méo, không viền đen).
            var img = _heroArt.Image;
            var bounds = _heroArt.ClientRectangle;
            if (img.Width > 0 && img.Height > 0 && bounds.Width > 0 && bounds.Height > 0)
            {
                var scale = Math.Max((double)bounds.Width / img.Width, (double)bounds.Height / img.Height);
                var w = (int)(img.Width * scale);
                var h = (int)(img.Height * scale);
                var x = (bounds.Width - w) / 2;
                var y = (bounds.Height - h) / 2;
                e.Graphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
                e.Graphics.DrawImage(img, x, y, w, h);
            }
            return;
        }

        FrostyTheme.DrawVerticalGradient(e.Graphics, _heroArt.ClientRectangle,
            FrostyTheme.AccentDark, FrostyTheme.Panel);

        var letter = string.IsNullOrWhiteSpace(_heroGame?.Title) ? "P" : _heroGame!.Title[..1].ToUpperInvariant();
        using var letterFont = new Font("Segoe UI", 72F, FontStyle.Bold);
        using var letterBrush = new SolidBrush(Color.FromArgb(140, 190, 230));
        e.Graphics.DrawString(letter, letterFont, letterBrush, new PointF(24, 24));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _cache?.Dispose();
            _debounce?.Dispose();
            _carouselTimer?.Dispose();
            _hoverWatch.Dispose();
            _hoverInfoTimer.Dispose();
            _heroArt?.Image?.Dispose();
            foreach (var pic in _thumbBoxes) pic?.Image?.Dispose();
        }
        base.Dispose(disposing);
    }
}
