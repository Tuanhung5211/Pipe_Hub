using System.Drawing.Drawing2D;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Forms.Main;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

/// <summary>
/// Trang chi tiết game theo STEAM_REF.md mục 08 (T5): breadcrumb + tên lớn; hàng hai cột
/// (media 16:9 có mũi tên + dải thumbnail bên trái, capsule/mô tả ngắn/badge/tag bên phải);
/// khung "Mua {game}" dùng PriceBlock; mô tả Label tự giãn; cấu hình hai cột; đánh giá
/// người dùng với badge tổng + ReviewPanel. Toàn trang cuộn dọc một lần trong cột giữa.
/// Mở bằng MainForm.OpenGameDetailPage (nhúng toàn trang) hoặc ShowDialog khi dùng độc lập.
/// </summary>
public partial class GameDetailForm : Form
{
    private readonly IGameService _gameService;
    private readonly IOrderService _orderService;
    private readonly IWalletService _walletService;
    private readonly IReviewService _reviewService;
    private readonly IWishlistService _wishlistService;
    private readonly IServiceProvider _serviceProvider;
    private readonly ImageCache _cache = new(ImageCacheCapacity);
    private const int ImageCacheCapacity = 200;
    private readonly int _gameId;

    private DarkScrollPanel _scroller = null!;
    private Panel _page = null!;
    private BufferedPanel _canvas = null!;
    private Image? _backdrop;

    private Label _lblBreadcrumb = null!;
    private string? _returnLabel;
    internal void SetCategoryReturn(string name, Action goBack) => SetReturn($"danh mục {name}", goBack);
    internal void SetSearchReturn(Action goBack, bool bestSellers = false) =>
        SetReturn(bestSellers ? "Bán chạy nhất" : "kết quả tìm kiếm", goBack);
    private int? _restoreScroll;
    internal int ScrollOffset => _restoreScroll ?? -_scroller.AutoScrollPosition.Y;
    internal bool AboutExpanded => _expanded;
    internal void RestoreScroll(int scroll, bool expanded)
    {
        _restoreScroll = scroll > 0 ? scroll : null;
        _expanded = expanded;
    }
    internal void SetReturn(string label, Action goBack)
    {
        _returnLabel = label;
        _returnButton.Text = $"‹  Quay lại {label}";
        _returnButton.Visible = true;
        _returnButton.Click += (_, _) => goBack();
        LayoutPage();
    }
    private Label _lblTitle = null!;
    private Label _lblRelease = null!, _lblPlatform = null!;
    private Label _reviewKey = null!, _publisherKey = null!, _releaseKey = null!;
    private FlowLayoutPanel _tags = null!;
    private Panel _actions = null!, _facts = null!, _checkout = null!;

    private PictureBox _mediaBox = null!;
    private Button _btnPrevMedia = null!;
    private Button _btnNextMedia = null!;
    private FlowLayoutPanel _thumbFlow = null!;
    private readonly List<string> _shots = new();
    private int _mediaIndex;

    private Panel _rightPanel = null!;
    private PictureBox _coverBox = null!;
    private Label _lblShortDesc = null!;
    private ReviewBadge _badgeSummary = null!;
    private Label _lblPublisher = null!;
    private Label _lblTags = null!;

    private Panel _buyPanel = null!;
    private Label _lblBuyTitle = null!;
    private Label _lblSaleNote = null!;
    private Label _lblBalance = null!;
    private Label _lblOwned = null!;
    private PriceBlock _priceBlock = null!;
    private Button _btnBuy = null!;
    private Button _btnAddCart = null!;

    private Button _btnWishlist = null!;
    private Button _btnAiCheck = null!;
    private Button _btnTrailer = null!;

    private Label _lblDescTitle = null!;
    private readonly ProductDescription _description = new();
    private Label _lblGenres = null!;
    private Label _lblLanguages = null!;
    private Label _lblReqTitle = null!;
    private Panel _reqPanel = null!;
    private Label _lblReqMin = null!;
    private Label _lblReqRec = null!;
    private Label _commentReqMin = null!;
    private Label _commentReqRec = null!;

    private Label _lblReviewsTitle = null!;
    private Label _badgeTotal = null!, _ratingSource = null!, _ratingCount = null!;
    private ReviewPanel _reviewPanel = null!;

    private bool _isWishlisted, _changingWishlist;
    private HashSet<int> _wishedIds = [];
    private readonly TableLayoutPanel _ratings = new()
    {
        ColumnCount = 2, RowCount = 2, Tag = FrostyTheme.StoreStyled, BackColor = FrostyTheme.Panel
    };
    private Label _totalLabel = null!, _sampleLabel = null!;
    private bool _hasPurchased;
    private Label _sampleKey = null!, _sampleValue = null!, _factsHeading = null!, _factsDetail = null!;
    private decimal _displayedPrice;
    private GameDto? _currentGame;
    private MainForm? Shell => TopLevelControl as MainForm;
    private Label _developerKey = null!, _lblDeveloper = null!;
    private Button _expandDescription = null!, _btnLibrary = null!;
    private bool _expanded, _inCart;
    private readonly CapsuleRailControl _related = new()
    {
        FitParent = true, Showcase = true, RailTitle = "Sản phẩm tương tự", Visible = false
    };

    public GameDetailForm(
        IGameService gameService,
        IOrderService orderService,
        IWalletService walletService,
        IReviewService reviewService,
        IWishlistService wishlistService,
        IServiceProvider serviceProvider,
        int gameId)
    {
        _gameService = gameService;
        _orderService = orderService;
        _walletService = walletService;
        _reviewService = reviewService;
        _wishlistService = wishlistService;
        _serviceProvider = serviceProvider;
        _gameId = gameId;

        InitializeComponents();

        Load += async (s, e) => await LoadDataAsync();
    }

    private int Px(int value) => FrostyTheme.StorePixels(value, DeviceDpi);
    private FrostyTheme.StoreFonts Fonts => FrostyTheme.StoreText(DeviceDpi);

    private Label PageLabel(string text = "", Font? font = null, Color? color = null) => new()
    {
        Text = text, Font = font ?? Fonts.Body, ForeColor = color ?? FrostyTheme.Text,
        BackColor = Color.Transparent, UseMnemonic = false
    };

    private Label SectionLabel(string text)
    {
        var label = PageLabel(text, Fonts.Nav, FrostyTheme.StoreWhite);
        label.Paint += (_, e) =>
        {
            using var rule = new Pen(FrostyTheme.AccentDark);
            e.Graphics.DrawLine(rule, 0, label.Height - 1, label.Width, label.Height - 1);
        };
        return label;
    }

    private void InitializeComponents()
    {
        AutoScaleMode = AutoScaleMode.None;
        Text = "Chi tiết game";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(1280, 800);
        MinimumSize = new Size(900, 600);
        Font = Fonts.Body;

        _scroller = new DarkScrollPanel
        {
            Dock = DockStyle.Fill, BackColor = FrostyTheme.Panel, Tag = FrostyTheme.StoreStyled
        };
        _page = new BufferedPanel { BackColor = FrostyTheme.Panel };
        // Một nền duy nhất cho hai lề và phần đầu cột nội dung. Nền cuộn cùng ảnh.
        _canvas = new BufferedPanel { Dock = DockStyle.Top, BackColor = FrostyTheme.Panel };
        _canvas.Paint += PaintBackdrop;
        _page.Paint += PaintBackdrop;
        _canvas.Controls.Add(_page);
        _scroller.Content.Controls.Add(_canvas);

        _lblBreadcrumb = PageLabel("Cửa hàng", Fonts.ProductCaption, FrostyTheme.TextMuted);
        _lblBreadcrumb.AutoEllipsis = true;
        _lblBreadcrumb.Click += (_, _) =>
        {
            if (_currentGame?.GenreNames.FirstOrDefault() is { } genre)
                Shell?.OpenCategoryPage(new CategoryView(StoreCategory.DisplayName(genre)));
            else Shell?.OpenStorefrontPage();
        };
        _returnButton = DetailButton("", FrostyTheme.StoreWishlist, FrostyTheme.Accent);
        _returnButton.Visible = false;
        _lblTitle = PageLabel("Đang tải…", Fonts.ProductTitle, FrostyTheme.StoreWhite);
        _lblTitle.AutoEllipsis = true;
        _mediaBox = MediaBox();
        _mediaBox.AccessibleName = "Xem ảnh lớn";
        _mediaBox.Click += (_, _) =>
        {
            if (_mediaIndex == -1 && _currentGame is { } game) PlayTrailerHere(game);
            else OpenGallery();
        };
        _btnPrevMedia = new StoreArrowButton(false, large: true) { Name = "MediaPrevButton", AccessibleName = "Ảnh trước" };
        _btnNextMedia = new StoreArrowButton(true, large: true) { Name = "MediaNextButton", AccessibleName = "Ảnh tiếp theo" };
        _btnPrevMedia.Click += (_, _) => StepMedia(-1);
        _btnNextMedia.Click += (_, _) => StepMedia(1);
        _mediaBox.Controls.AddRange([_btnPrevMedia, _btnNextMedia]);
        CreateMediaStrip();
        _thumbFlow = new BufferedFlowLayoutPanel { WrapContents = false, BackColor = FrostyTheme.DetailBackdrop };

        _rightPanel = new BufferedPanel { BackColor = FrostyTheme.DetailBackdrop };
        _coverBox = MediaBox();
        _coverBox.Cursor = Cursors.Default;
        _lblShortDesc = PageLabel("", Fonts.ProductBody);
        _badgeSummary = new ReviewBadge { AutoSize = false, Font = Fonts.ProductMenu, BackColor = Color.Transparent };
        _lblPublisher = PageLabel("", Fonts.ProductMenu, FrostyTheme.Accent);
        _developerKey = PageLabel("NHÀ PHÁT TRIỂN", Fonts.ProductCaption, FrostyTheme.TextMuted);
        _lblDeveloper = PageLabel("", Fonts.ProductMenu, FrostyTheme.Accent);
        _lblPublisher.Cursor = _lblDeveloper.Cursor = _badgeSummary.Cursor = Cursors.Hand;
        _lblPublisher.Click += (_, _) => FindMore(_lblPublisher.Text);
        _lblDeveloper.Click += (_, _) => FindMore(_lblDeveloper.Text);
        _badgeSummary.Click += (_, _) => _scroller.AutoScrollPosition = new Point(0, _lblReviewsTitle.Top);
        _lblRelease = PageLabel("", Fonts.ProductCaption, FrostyTheme.TextMuted);
        _lblTags = PageLabel("Nhãn phổ biến của trò chơi", Fonts.ProductCaption, FrostyTheme.TextMuted);
        _tags = new BufferedFlowLayoutPanel { BackColor = FrostyTheme.DetailBackdrop };
        _sampleKey = PageLabel("TRÊN PIPE HUB", Fonts.ProductCaption, FrostyTheme.TextMuted);
        _sampleValue = PageLabel("", Fonts.ProductCaption, FrostyTheme.Accent);
        _sampleValue.Cursor = Cursors.Hand;
        _sampleValue.Click += (_, _) => _scroller.AutoScrollPosition = new Point(0, _lblReviewsTitle.Top);
        _reviewKey = PageLabel("TỔNG ĐÁNH GIÁ", Fonts.ProductCaption, FrostyTheme.TextMuted);
        _releaseKey = PageLabel("NGÀY PHÁT HÀNH", Fonts.ProductCaption, FrostyTheme.TextMuted);
        _publisherKey = PageLabel("NHÀ PHÁT HÀNH", Fonts.ProductCaption, FrostyTheme.TextMuted);
        _rightPanel.Controls.AddRange([_coverBox, _lblShortDesc, _reviewKey, _badgeSummary, _sampleKey, _sampleValue, _releaseKey,
            _lblRelease, _developerKey, _lblDeveloper, _publisherKey, _lblPublisher, _lblTags, _tags]);

        _actions = new BufferedPanel { BackColor = FrostyTheme.PanelSoft };
        _btnWishlist = new FrostyButton(secondary: true) { Text = "♡ Yêu thích", Font = Fonts.Body };
        _btnAiCheck = new FrostyButton(secondary: true) { Text = "Kiểm tra cấu hình AI", Font = Fonts.Body };
        _btnTrailer = new FrostyButton(secondary: true) { Text = "▶ Xem trailer", Font = Fonts.Body };
        _btnWishlist.Click += BtnWishlist_Click;
        _btnAiCheck.Click += BtnAiCheck_Click;
        _btnTrailer.Click += BtnTrailer_Click;
        _actions.Controls.AddRange([_btnWishlist, _btnAiCheck, _btnTrailer]);
        BuildBuyPanel();

        _lblDescTitle = SectionLabel("VỀ TRÒ CHƠI NÀY");
        _expandDescription = DetailButton("ĐỌC THÊM  ▾", FrostyTheme.DetailBackdrop, FrostyTheme.Accent, () =>
        {
            int offset = -_scroller.AutoScrollPosition.Y;
            _expanded = !_expanded;
            LayoutPage();
            _scroller.AutoScrollPosition = new Point(0, _expanded ? offset : _lblDescTitle.Top);
        });
        _expandDescription.Visible = false;
        _facts = new BufferedPanel { BackColor = FrostyTheme.DetailBackdrop };
        _lblGenres = PageLabel("", Fonts.ProductMenu, FrostyTheme.Accent);
        _lblLanguages = PageLabel("", Fonts.Body, FrostyTheme.Text);
        _lblPlatform = PageLabel("", Fonts.Body, FrostyTheme.Text);
        _factsHeading = PageLabel("THÔNG TIN SẢN PHẨM", Fonts.Nav, FrostyTheme.StoreWhite);
        _factsDetail = PageLabel("", Fonts.ProductCaption, FrostyTheme.Text);
        _facts.Controls.AddRange([_factsHeading, _lblGenres, _lblLanguages, _lblPlatform, _factsDetail]);
        _description.IllustrationClicked += async index =>
        {
            if (index >= _shots.Count) return;
            await LoadMediaAsync(index);
            if (!IsDisposed) OpenGallery();
        };

        _lblReqTitle = SectionLabel("YÊU CẦU HỆ THỐNG");
        _reqPanel = new BufferedPanel { BackColor = FrostyTheme.Panel };
        _commentReqMin = PageLabel("TỐI THIỂU", Fonts.SmallBold);
        _commentReqRec = PageLabel("KHUYẾN NGHỊ", Fonts.SmallBold);
        _lblReqMin = PageLabel("", Fonts.Body, FrostyTheme.BuyBoxText);
        _lblReqRec = PageLabel("", Fonts.Body, FrostyTheme.BuyBoxText);
        _reqPanel.Controls.AddRange([_commentReqMin, _lblReqMin, _commentReqRec, _lblReqRec]);

        _lblReviewsTitle = SectionLabel("ĐÁNH GIÁ CỦA NGƯỜI CHƠI");
        BuildRatingSummary();
        _reviewPanel = new ReviewPanel { Dock = DockStyle.None };
        _reviewPanel.LayoutChanged += LayoutPage;
        _reviewPanel.ReviewsChanged += UpdateRatings;
        _page.Controls.AddRange([_returnButton, _lblBreadcrumb, _lblTitle, _mediaBox, _thumbFlow, _rightPanel, _actions,
            _buyPanel, _checkout, _facts, _lblDescTitle, _description, _lblReqTitle, _reqPanel,
            _expandDescription, _related, _lblReviewsTitle, _ratings, _reviewPanel]);
        ConfigureRelated();
        BuildUpdates();
        _checkout.BringToFront();
        Controls.Add(_scroller);
        Controls.Add(BuildDetailToolbar());
        ConfigureHints();
        FrostyTheme.ApplyAll(this);
        _scroller.ClientSizeChanged += (_, _) => LayoutPage();
        LayoutPage();
    }

    private void BuildRatingSummary()
    {
        _ratings.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 37));
        _ratings.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 63));
        _ratings.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        _ratings.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        var overall = new TableLayoutPanel
        {
            ColumnCount = 1, RowCount = 3, Tag = FrostyTheme.StoreStyled,
            BackColor = FrostyTheme.HoverPanel, Margin = new Padding(0, 0, Px(12), 0),
            Padding = new Padding(0, Px(6), 0, Px(6)), Dock = DockStyle.Fill
        };
        _ratings.Controls.Add(overall, 0, 0);
        _ratings.SetRowSpan(overall, 2);
        _ratingSource = PageLabel("", Fonts.SmallBold, FrostyTheme.Text);
        _badgeTotal = PageLabel("", Fonts.Price);
        _ratingCount = PageLabel("", Fonts.Caption);
        foreach (var label in new[] { _ratingSource, _badgeTotal, _ratingCount })
        {
            overall.RowStyles.Add(new RowStyle(SizeType.Percent, label == _badgeTotal ? 42 : 29));
            label.Dock = DockStyle.Fill;
            label.Margin = Padding.Empty;
            label.TextAlign = ContentAlignment.MiddleCenter;
            overall.Controls.Add(label);
        }
        _totalLabel = PageLabel("", Fonts.Body);
        _sampleLabel = PageLabel("", Fonts.Body);
        foreach (var label in new[] { _totalLabel, _sampleLabel })
        {
            label.Dock = DockStyle.Fill;
            label.BackColor = FrostyTheme.DetailRail;
            label.TextAlign = ContentAlignment.MiddleLeft;
            label.Padding = new Padding(Px(12), 0, 0, 0);
            label.Margin = label == _totalLabel ? new Padding(0, Px(7), 0, Px(3)) : new Padding(0, Px(3), 0, Px(7));
            _ratings.Controls.Add(label, 1, label == _totalLabel ? 0 : 1);
        }
    }

    private async Task LoadBackdropAsync(string? cover)
    {
        var folder = Path.GetDirectoryName(SteamGameCard.ResolveImagePath(cover));
        if (string.IsNullOrEmpty(folder)) return;
        var path = Path.Combine(folder, "library_hero.jpg");
        if (!File.Exists(path)) return;
        var art = await _cache.GetCopyAsync(path);
        if (art is null) return;
        if (IsDisposed || Disposing) { art.Dispose(); return; }
        _backdrop?.Dispose();
        _backdrop = art;
        _canvas.Invalidate(true);
    }

    private void PaintBackdrop(object? sender, PaintEventArgs e)
    {
        if (_backdrop is null || _actions.Top <= 0 || e.ClipRectangle.Top >= _actions.Top) return;
        int x = sender == _page ? -_page.Left : 0;
        var area = new Rectangle(x, 0, _canvas.Width, _actions.Top);
        if (area.Width <= 0) return;
        FrostyTheme.DrawStoreImage(e.Graphics, _backdrop, area, alignTop: true);
        using var shade = new LinearGradientBrush(area, FrostyTheme.DetailShade,
            FrostyTheme.Panel, LinearGradientMode.Vertical);
        e.Graphics.FillRectangle(shade, area);
        int fade = Math.Max(Px(36), _page.Left + Px(45));
        var edge = new Rectangle(x, 0, fade, area.Height);
        using var leftFade = new LinearGradientBrush(edge, FrostyTheme.Panel,
            Color.Transparent, LinearGradientMode.Horizontal);
        e.Graphics.FillRectangle(leftFade, edge);
        edge.X = area.Right - fade;
        using var rightFade = new LinearGradientBrush(edge, Color.Transparent,
            FrostyTheme.Panel, LinearGradientMode.Horizontal);
        e.Graphics.FillRectangle(rightFade, edge);
    }

    private PictureBox MediaBox()
    {
        var picture = new PictureBox { BackColor = FrostyTheme.StorePrice, Cursor = Cursors.Hand };
        picture.Paint += Media_Paint;
        picture.Disposed += (_, _) => picture.Image?.Dispose();
        return picture;
    }

    private void BuildBuyPanel()
    {
        _buyPanel = new BufferedPanel { BackColor = FrostyTheme.DetailBuyLeft };
        _buyPanel.Paint += (_, e) =>
        {
            var bounds = _buyPanel.ClientRectangle;
            if (bounds.Width <= 0 || bounds.Height <= 0) return;
            using var fill = new LinearGradientBrush(bounds, FrostyTheme.DetailBuyLeft,
                FrostyTheme.DetailBuyRight, LinearGradientMode.Horizontal);
            e.Graphics.FillRectangle(fill, bounds);
        };
        _lblBuyTitle = PageLabel("Mua game này", Fonts.Price, FrostyTheme.StoreWhite);
        _lblBuyTitle.AutoEllipsis = true;
        _lblSaleNote = PageLabel("", Fonts.ProductMenu, FrostyTheme.Accent);
        _lblBalance = PageLabel("", Fonts.Caption);
        _lblOwned = PageLabel("✓ Đã có trong thư viện", Fonts.Section, FrostyTheme.Lime);
        _lblOwned.Visible = false;
        _btnLibrary = new FrostyButton(primary: true, buy: true)
            { Text = "Mở trong thư viện", Font = Fonts.Body, Visible = false };
        _btnLibrary.Click += (_, _) => OpenLibrary();
        _buyPanel.Controls.AddRange([_lblBuyTitle, _lblSaleNote, _lblBalance, _lblOwned, _btnLibrary]);

        _checkout = new BufferedPanel { BackColor = FrostyTheme.StorePrice };
        _priceBlock = new PriceBlock();
        _btnBuy = new FrostyButton(primary: true) { Text = "Mua ngay", Font = Fonts.Body, Enabled = false };
        _btnBuy.Click += BtnBuy_Click;
        _btnAddCart = new FrostyButton(primary: true, buy: true) { Text = "Thêm vào giỏ", Font = Fonts.Body, Enabled = false };
        _btnAddCart.Click += BtnAddCart_Click;
        _checkout.Controls.AddRange([_priceBlock, _btnBuy, _btnAddCart]);
    }

    private static int Wrapped(Label label, int x, int y, int width)
    {
        int h = label.Text.Length == 0 ? 0 : label.GetPreferredSize(new Size(Math.Max(1, width - 4), 0)).Height + 3;
        label.SetBounds(x, y, width, h);
        return label.Bottom;
    }

    private int LayoutSummary(int width, int minHeight)
    {
        int pad = Px(10), inner = width - pad;
        _coverBox.SetBounds(0, 0, width, width * 215 / 460);
        int y = Wrapped(_lblShortDesc, 0, _coverBox.Bottom + Px(16), inner) + Px(22);
        void Field(Label key, Label value)
        {
            if (value.Text.Length == 0)
            {
                key.Visible = false;
                value.Height = 0;
                return;
            }
            key.Visible = true;
            int keyWidth = Math.Min(Px(174), inner * 42 / 100);
            int keyBottom = Wrapped(key, 0, y + 2, keyWidth);
            int valueBottom = value is ReviewBadge badge && badge.MeasureWidth() > inner - keyWidth
                ? Wrapped(value, 0, keyBottom, inner)
                : Wrapped(value, keyWidth, y, inner - keyWidth);
            y = Math.Max(keyBottom, valueBottom) + Px(6);
        }
        Field(_reviewKey, _badgeSummary);
        Field(_sampleKey, _sampleValue);
        y += Px(8);
        Field(_releaseKey, _lblRelease);
        y += Px(8);
        Field(_developerKey, _lblDeveloper);
        Field(_publisherKey, _lblPublisher);
        if (_tags.Controls.Count == 0) return Math.Max(y + pad, minHeight);
        _tags.Width = inner;
        int tagsH = _tags.GetPreferredSize(new Size(inner, 0)).Height;
        int captionH = Fonts.ProductCaption.Height + Px(6);
        y = Math.Max(y + pad, minHeight - pad - tagsH - captionH);
        _lblTags.SetBounds(0, y, inner, captionH);
        _tags.SetBounds(0, _lblTags.Bottom, inner, tagsH);
        return _tags.Bottom + pad;
    }

    private bool _layingOut;
    private void LayoutPage()
    {
        if (_layingOut || IsDisposed || _scroller.Width < 100) return;
        _layingOut = true;
        _page.SuspendLayout();
        try
        {
            int width = ProductWidth(_scroller.ClientSize.Width);
            int left = Math.Max(0, (_scroller.ClientSize.Width - width) / 2);
            int gutter = Px(20), pad = Px(14);
            int right = Math.Max(Px(260), width * 375 / 1200);
            int main = width - right - gutter;
            int returnW = _returnLabel == null ? 0 : Math.Min(width / 3,
                TextRenderer.MeasureText(_returnButton.Text, _returnButton.Font).Width + Px(30));
            bool shortWindow = _scroller.ClientSize.Height < Px(700);
            _lblBreadcrumb.SetBounds(0, Px(shortWindow ? 8 : 22), width - returnW, Math.Max(Px(21), Fonts.ProductCaption.Height + 2));
            int latestW = _releases.Count == 0 ? 0 : Math.Min(width / 4,
                TextRenderer.MeasureText(_latestLink.Text, _latestLink.Font).Width + Px(28));
            _lblTitle.SetBounds(0, _lblBreadcrumb.Bottom, width - returnW - latestW - 2 * pad, Math.Max(Fonts.ProductTitle.Height + 4, Px(44)));
            _latestLink.SetBounds(width - returnW - (returnW > 0 ? pad : 0) - latestW, _lblTitle.Top, latestW, Px(40));
            _returnButton.SetBounds(width - returnW, _lblTitle.Top, returnW, Px(40));
            int top = _lblTitle.Bottom + Px(shortWindow ? 5 : 14);
            int arrow = Px(52);
            _mediaBox.SetBounds(0, top, main, main * 9 / 16);
            _btnPrevMedia.SetBounds(0, (_mediaBox.Height - 2 * arrow) / 2, arrow, 2 * arrow);
            _btnNextMedia.SetBounds(main - arrow, _btnPrevMedia.Top, arrow, 2 * arrow);

            int gap = Px(4);
            int count = Math.Clamp(_thumbFlow.Controls.Count, 5, 7);
            int thumbW = (main + gap) / count - gap;
            int thumbH = Math.Min(Px(shortWindow ? 64 : 88), thumbW * 9 / 16);
            _thumbFlow.SetBounds(0, _mediaBox.Bottom + gap, main, thumbH);
            foreach (Control tile in _thumbFlow.Controls)
            {
                tile.Margin = new Padding(0, 0, gap, 0);
                tile.Size = new Size(thumbW, thumbH);
            }
            LayoutMediaStrip(main);
            var summaryHeight = LayoutSummary(right, _stripTrack.Bottom - top);
            _rightPanel.SetBounds(main + gutter, top, right, summaryHeight);
            _actions.SetBounds(0, Math.Max(_stripTrack.Bottom, _rightPanel.Bottom) + pad, width, Px(60));
            int bx = pad;
            foreach (var button in new[] { _btnWishlist, _btnAiCheck, _btnTrailer })
            {
                int bw = Math.Min(Px(168), (width - 2 * pad - 2 * gap) / 3);
                button.SetBounds(bx, Px(14), bw, Px(32));
                bx += bw + gap;
            }

            int links = _releases.Count > 0 ? 4 : 3;
            bool wrapLinks = width - pad - bx < links * Px(96);
            int linkWidth = Math.Min(Px(108), (width - pad - (wrapLinks ? pad : bx)) / links);
            int linkX = width - pad - links * linkWidth;
            _actions.Height = Px(wrapLinks ? 96 : 60);
            foreach (var link in _sectionLinks)
            {
                if (link == _updatesLink && _releases.Count == 0) continue;
                link.SetBounds(linkX, Px(wrapLinks ? 50 : 14), linkWidth, Px(32));
                linkX += linkWidth;
            }

            int y = _actions.Bottom + Px(26);
            int buyW = width * 65 / 100;
            _buyPanel.SetBounds(0, y, buyW, Px(102));
            _lblBuyTitle.SetBounds(pad, pad, buyW - 2 * pad, Px(28));
            _lblSaleNote.SetBounds(pad, _lblBuyTitle.Bottom, buyW - 2 * pad, Px(24));
            _lblBalance.SetBounds(pad, _lblSaleNote.Bottom, buyW - 2 * pad, Px(21));
            _btnLibrary.SetBounds(buyW - pad - Px(164), _lblBuyTitle.Bottom + gap, Px(164), Px(36));
            _lblOwned.SetBounds(pad, _btnLibrary.Top, _btnLibrary.Left - 2 * pad, Px(36));
            int buttonH = Math.Max(Px(32), Fonts.Caption.Height + Fonts.Nav.Height);
            _priceBlock.LayoutCheckout(buttonH);
            int buttonW = Math.Min(Px(114), (buyW - _priceBlock.Width - pad - 12) * 4 / 9);
            _btnBuy.SetBounds(_priceBlock.Right + 2, 2, buttonW, buttonH);
            _btnAddCart.SetBounds(_btnBuy.Right + 2, 2, buttonW * 5 / 4, buttonH);
            int checkoutW = _btnAddCart.Right + 2;
            _checkout.SetBounds(buyW - pad - checkoutW, _buyPanel.Bottom - buttonH / 2, checkoutW, buttonH + 4);

            int factsW = width - buyW - gutter;
            int fy = pad;
            foreach (var label in new[] { _factsHeading, _lblGenres, _lblPlatform, _lblLanguages, _factsDetail })
            {
                if (label.Text.Length > 0) fy = Wrapped(label, pad, fy, factsW - 2 * pad) + Px(8);
            }
            _facts.SetBounds(buyW + gutter, y, factsW, Math.Max(fy + gap, _buyPanel.Height));
            y = ArrangeUpdate(_buyPanel.Bottom + Px(48), buyW, pad);
            _lblDescTitle.SetBounds(0, y, buyW, Px(26));
            _description.Arrange(_lblDescTitle.Bottom + Px(12), buyW, _expanded);
            y = _description.Bottom;
            _expandDescription.Visible = _description.CanExpand;
            if (_description.CanExpand)
            {
                _expandDescription.Text = _expanded ? "THU GỌN  ▴" : "ĐỌC THÊM  ▾";
                _expandDescription.SetBounds(0, y, buyW, Px(32));
                y = _expandDescription.Bottom;
            }
            y += Px(30);
            _lblReqTitle.SetBounds(0, y, buyW, Px(26));
            int colW = (buyW - gutter) / 2;
            _commentReqMin.SetBounds(0, 0, colW, Px(24));
            _commentReqRec.SetBounds(colW + gutter, 0, colW, Px(24));
            int minimum = Wrapped(_lblReqMin, 0, _commentReqMin.Bottom, colW);
            int recommended = Wrapped(_lblReqRec, colW + gutter, _commentReqRec.Bottom, colW);
            _reqPanel.SetBounds(0, _lblReqTitle.Bottom + Px(14), buyW, Math.Max(minimum, recommended));

            y = Math.Max(_reqPanel.Bottom, _facts.Bottom) + Px(36);
            if (_related.GameCount > 0)
            {
                // Chừa khoảng trống khi thẻ xem trước mở rộng lên trên dải ảnh.
                _related.SetBounds(0, y + Px(36), width, _related.PreferredHeightForWidth(width));
                y = _related.Bottom + Px(24);
            }
            _lblReviewsTitle.SetBounds(0, y, width, Px(26));
            int ratingsWidth = Math.Min(width, Px(900));
            _ratings.SetBounds((width - ratingsWidth) / 2, _lblReviewsTitle.Bottom + gap, ratingsWidth, Px(90));
            _reviewPanel.SetBounds(0, _ratings.Bottom + Px(22), width, _reviewPanel.ContentHeight);
            _page.SetBounds(left, 0, width, _reviewPanel.Bottom + Px(40));
            _canvas.Height = _page.Height;
        }
        finally
        {
            _page.ResumeLayout(true);
            _layingOut = false;
        }
    }

    private async Task LoadDataAsync()
    {
        await this.RunSafeAsync(async () =>
        {
            var game = await _gameService.GetByIdAsync(_gameId);
            _currentGame = game;
            if (IsDisposed) return;

            Text = $"Chi tiết game — {game.Title}";
            _lblTitle.Text = game.Title;
            var details = SteamGameDetails.For(game);
            if (Shell != null) _lblBreadcrumb.Cursor = Cursors.Hand;
            // FINAL mục B: breadcrumb chỉ dùng GenreNames (không fallback thẻ capsule).
            var firstGenre = game.GenreNames.FirstOrDefault() ?? "Game";
            _lblBreadcrumb.Text = $"Tất cả trò chơi  >  {StoreCategory.DisplayName(firstGenre)}  >  {game.Title}";
            var publisherDisplay = FrostyTheme.DisplayPublisher(game.PublisherName, details?.Publisher);
            // Tránh lặp tiền tố khi PublisherName đã chứa sẵn "Nhà phát hành: ...".
            if (publisherDisplay.StartsWith("Nhà phát hành:", StringComparison.OrdinalIgnoreCase))
                publisherDisplay = publisherDisplay["Nhà phát hành:".Length..].Trim();
            _lblDeveloper.Text = details?.Developer ?? "";
            _lblPublisher.Text = string.IsNullOrWhiteSpace(publisherDisplay) ? details?.Publisher ?? "" : publisherDisplay;
            _lblRelease.Text = StoreCharts.ReleaseDate(game)?.ToString("dd/MM/yyyy") ?? game.ReleaseDate ?? details?.ReleaseDate ?? "";
            _factsDetail.Text = string.Join(Environment.NewLine, new[]
            {
                ("Nhà phát triển", _lblDeveloper.Text), ("Nhà phát hành", _lblPublisher.Text),
                ("Ngày phát hành", _lblRelease.Text)
            }.Where(pair => !string.IsNullOrWhiteSpace(pair.Item2)).Select(pair => $"{pair.Item1}: {pair.Item2}"));
            var platform = game.Platform ?? details?.Platform;
            _lblPlatform.Text = string.IsNullOrWhiteSpace(platform) ? "" : $"Nền tảng: {platform}";
            _lblBuyTitle.Text = $"Mua {game.Title}";

            var now = DateTime.UtcNow;
            var isOnSale = StorePromotion.IsSaleActive(game, now);
            _displayedPrice = isOnSale ? game.SalePrice!.Value : game.Price;
            _priceBlock.SetPrice(game.Price, isOnSale ? game.SalePrice : null);
            _lblSaleNote.Text = isOnSale && game.SaleEndAt.HasValue
                ? $"ƯU ĐÃI ĐẶC BIỆT! Kết thúc vào {game.SaleEndAt?.ToLocalTime():dd/MM/yyyy}" : string.Empty;

            var summary = string.IsNullOrWhiteSpace(game.Description) ? details?.ShortDescription ?? "" : game.Description;
            _lblShortDesc.Text = Truncate(summary, 260);
            _lblShortDesc.AccessibleDescription = summary.Length > 260 ? summary : null;
            var (minReq, recReq) = ParseRequirements(game.SystemRequirementsJson);
            _lblReqMin.Text = string.IsNullOrWhiteSpace(minReq) ? "Chưa có thông tin cấu hình." : minReq;
            _lblReqRec.Text = string.IsNullOrWhiteSpace(recReq) ? "Chưa có thông tin cấu hình." : recReq;
            _lblGenres.Text = "Thể loại: " + (game.GenreNames.Count > 0
                ? string.Join(", ", game.GenreNames.Select(StoreCategory.DisplayName)) : "—");

            BindTags(SteamGameDetails.TagsFor(game));
            // T9c Bước 4: ẩn dòng Ngôn ngữ khi không có dữ liệu (trước đây hiện "Ngôn ngữ: —").
            _lblLanguages.Text = game.LanguageNames.Count > 0
                ? "Ngôn ngữ: " + string.Join(", ", game.LanguageNames)
                : string.Empty;
            _lblLanguages.Visible = game.LanguageNames.Count > 0;

            SetMedia(game);
            _ = LoadBackdropAsync(game.CoverImagePath);
            _btnBuy.Enabled = _btnAddCart.Enabled = false;

            var wallet = await _walletService.GetMyWalletAsync();
            if (IsDisposed) return;
            _lblBalance.Text = "Số dư ví: " + (wallet.Balance == 0 ? "0đ" : FrostyTheme.FormatPrice(wallet.Balance));
            if (_displayedPrice > wallet.Balance && !game.HasPendingOrder)
                _lblBalance.Text += $"    •    Cần thêm {FrostyTheme.FormatPrice(_displayedPrice - wallet.Balance)} để mua bằng ví";
            LayoutPage();

            await RefreshPurchaseAsync(game);
            if (IsDisposed) return;

            _releases = await _serviceProvider.GetRequiredService<IBuildService>().GetPublicReleasesAsync(_gameId);
            if (IsDisposed) return;
            ShowRelease(0);

            var wishlist = await _wishlistService.GetMyWishlistAsync();
            _wishlistCount = wishlist.Count;
            _wishedIds = wishlist.Select(item => item.GameId).ToHashSet();
            _isWishlisted = _wishedIds.Contains(_gameId);
            if (IsDisposed) return;
            UpdateWishlistButton();

            await _reviewPanel.LoadAsync(_reviewService, _gameId);
            if (IsDisposed) return;
            _reviewPanel.SetPurchased(_hasPurchased);
            LayoutPage();
            var games = await _gameService.GetAllVisibleAsync();
            if (IsDisposed) return;
            StopPreview();
            _related.Bind(SteamGameDetails.Related(game, games), _cache);
            _related.Visible = _related.GameCount > 0;
            LayoutPage();
            if (_restoreScroll is int offset)
            {
                _scroller.AutoScrollPosition = new Point(0, offset);
                _restoreScroll = null;
            }
        });
    }

    private void UpdateRatings(IReadOnlyList<ReviewDto> reviews)
    {
        if (IsDisposed || _currentGame is not { } game) return;
        int positive = reviews.Count(r => r.IsRecommended ?? r.Rating >= 4);
        var ratio = SteamMeta.TryGetPositiveRatio(game.FrostyKey, out var rr) ? rr : (double?)null;
        int? total = game.SteamReviewCount > 0 ? game.SteamReviewCount : null;
        SetRatingHints(positive, reviews.Count, total, ratio);
        bool steam = total.HasValue && ratio.HasValue;
        _badgeSummary.SetReviews(positive, reviews.Count, steam ? total : null, steam ? ratio : null);
        _reviewKey.Text = total.HasValue ? "TỔNG ĐÁNH GIÁ" : "TRÊN PIPE HUB";
        if (total is int count && !steam)
        {
            _badgeSummary.Text = $"{count:N0} đánh giá";
            _badgeSummary.ForeColor = FrostyTheme.Text;
        }
        _ratingSource.Text = steam ? "ĐÁNH GIÁ TRÊN STEAM" : "ĐÁNH GIÁ TRÊN PIPE HUB";
        _badgeTotal.Text = steam ? ReviewBadge.GetLevelLabelFromPct(ratio.GetValueOrDefault() * 100)
            : ReviewBadge.GetLevelLabel(positive, reviews.Count);
        _badgeTotal.ForeColor = _badgeSummary.ForeColor;
        _ratingCount.Text = $"({(steam ? total : reviews.Count):N0} đánh giá)";
        _totalLabel.Text = (total, ratio) switch
        {
            (int n, double r) => $"Tổng trên Steam    {n:N0} đánh giá   ·   {r * 100:0.#}% tích cực",
            (int n, null) => $"Tổng số đánh giá trên Steam    {n:N0}",
            _ => "Chưa có số liệu từ Steam"
        };
        _sampleLabel.Text = reviews.Count == 0 ? "Chưa có đánh giá trong Pipe Hub"
            : $"Mẫu trên Pipe Hub    {reviews.Count:N0} đánh giá   ·   {positive * 100 / reviews.Count}% tích cực";
        _sampleValue.Text = total != null && reviews.Count > 0
            ? $"{positive * 100 / reviews.Count}% tích cực ({reviews.Count:N0})" : "";
        LayoutPage();
    }

    private string? _posterPath;
    private void SetMedia(GameDto game)
    {
        _shots.Clear();
        foreach (var path in ParseStringArray(game.ScreenshotsJson))
            if (SteamGameCard.ResolveImagePath(path) is { } resolved)
                _shots.Add(resolved);

        _ = _cache.LoadIntoAsync(_coverBox, game.CoverImagePath);
        var folder = Path.GetDirectoryName(SteamGameCard.ResolveImagePath(game.CoverImagePath));
        _posterPath = folder == null ? null : Path.Combine(folder, "library_hero.jpg");
        if (!File.Exists(_posterPath)) _posterPath = null;
        _description.Bind(game, _cache, _shots.Take(3).Select(shot =>
        {
            string large = HdVariant(shot);
            return File.Exists(large) ? large : shot;
        }).ToArray());
        while (_thumbFlow.Controls.Count > 0) _thumbFlow.Controls[0].Dispose();
        _stripStart = 0;
        _hasTrailer = Uri.TryCreate(game.TrailerUrl, UriKind.Absolute, out var url) && url.Scheme is "http" or "https";
        _btnTrailer.Visible = _hasTrailer;
        for (int i = _hasTrailer ? -1 : 0; i < _shots.Count; i++)
        {
            var thumb = MediaBox();
            int index = i;
            thumb.Tag = index;
            thumb.AccessibleName = i < 0 ? "Trailer" : $"Ảnh {i + 1}";
            _hint.Bind(thumb, () => index < 0 ? "Phát trailer tại đây" : $"Xem ảnh {index + 1} / {_shots.Count}");
            thumb.Click += (_, _) =>
            {
                ShowMedia(index);
                if (index == -1) PlayTrailerHere(game);
            };
            _thumbFlow.Controls.Add(thumb);
            _ = _cache.LoadIntoAsync(thumb, i < 0 ? _posterPath ?? game.CoverImagePath : _shots[i]);
        }
        _btnPrevMedia.Visible = _btnNextMedia.Visible = MediaCount > 1;
        ShowMedia(_hasTrailer ? -1 : 0);
        LayoutPage();
    }

    private int _mediaVersion;
    private static string HdVariant(string path) => Path.Combine(Path.GetDirectoryName(path)!,
        Path.GetFileNameWithoutExtension(path) + "_hd.jpg");

    private async void ShowMedia(int index) => await LoadMediaAsync(index);

    private async Task LoadMediaAsync(int index)
    {
        CloseInlineTrailer();
        int version = ++_mediaVersion;
        _mediaIndex = _hasTrailer && index == -1 ? -1 : _shots.Count == 0 ? 0 :
            ((index % _shots.Count) + _shots.Count) % _shots.Count;
        SelectThumbnail();
        var path = _mediaIndex == -1 || _shots.Count == 0
            ? SteamGameCard.ResolveImagePath(_currentGame?.CoverImagePath) : _shots[_mediaIndex];
        if (path is null) return;
        if (_mediaIndex < 0 || _shots.Count == 0)
        {
            var folder = Path.GetDirectoryName(path)!;
            path = new[] { "capsule_616x353_2x.jpg", "capsule_616x353.jpg", "library_hero.jpg" }
                .Select(file => Path.Combine(folder, file)).FirstOrDefault(File.Exists) ?? path;
        }
        if (_mediaIndex < 0 && _posterPath != null) path = _posterPath;
        var hd = HdVariant(path);
        var image = File.Exists(hd) ? await _cache.GetCopyAsync(hd) : null;
        image ??= await _cache.GetCopyAsync(path);
        if (IsDisposed || version != _mediaVersion)
        {
            image?.Dispose();
            return;
        }
        var previous = _mediaBox.Image;
        _mediaBox.Image = image;
        previous?.Dispose();
        _mediaBox.Invalidate(true);
        _gallery?.Invalidate();
        _thumbFlow.Invalidate(true);
    }

    private void StepMedia(int direction)
    {
        if (_gallery != null)
        {
            if (_shots.Count > 0) ShowMedia((_mediaIndex + direction + _shots.Count) % _shots.Count);
            return;
        }
        if (MediaCount < 2) return;
        ShowMedia((CurrentTile + direction + MediaCount) % MediaCount - (_hasTrailer ? 1 : 0));
    }

    private void Media_Paint(object? sender, PaintEventArgs e)
    {
        if (sender is not PictureBox pic || pic.Width <= 0 || pic.Height <= 0) return;
        var bounds = pic.ClientRectangle;
        e.Graphics.Clear(pic.BackColor);
        if (pic.Image is { } image) FrostyTheme.DrawStoreImage(e.Graphics, image, bounds);
        else if (_currentGame is { } game) GeneratedCover.Draw(e.Graphics, bounds, game.Title);
        if (pic.Tag is -1 || (pic == _mediaBox && _mediaIndex == -1))
            DrawPlay(e.Graphics, bounds, Math.Min(bounds.Height, Px(pic == _mediaBox ? 92 : 48)));
        if (pic.Tag is int i && i == _mediaIndex)
        {
            using var outline = new Pen(FrostyTheme.StoreWhite, Px(2)) { Alignment = PenAlignment.Inset };
            e.Graphics.DrawRectangle(outline, 0, 0, bounds.Width - 1, bounds.Height - 1);
        }
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength].TrimEnd() + "…";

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

    private async void BtnBuy_Click(object? sender, EventArgs e)
    {
        var confirm = MessageBox.Show(
            _displayedPrice == 0
                ? "Thêm game miễn phí này vào thư viện?" : $"Mua game này với giá {_displayedPrice:N0} đ bằng ví?",
            "Xác nhận mua",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);

        if (confirm != DialogResult.Yes) return;

        await this.RunSafeAsync(async () =>
        {
            try
            {
                _btnBuy.Enabled = false;
                _btnBuy.Text = "Đang xử lý...";

                var result = await _orderService.PurchaseAsync(_gameId, expectedPrice: _displayedPrice);
                if (IsDisposed) return;

                if (!result.IsSuccess)
                {
                    MessageBox.Show(
                        result.ErrorMessage ?? "Mua game thất bại.",
                        "Mua game",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    await LoadDataAsync();
                    return;
                }

                var order = result.Data!;
                var key = order.GameKeys.FirstOrDefault() ?? "(không có key)";

                MessageBox.Show(
                    $"Mua game thành công!\n\n" +
                    $"Mã đơn: {order.OrderCode}\n" +
                    $"Tổng tiền: {order.TotalAmount:N0} đ\n\n" +
                    $"Key của bạn:\n{key}\n\n" +
                    $"Key đã được lưu vào thư viện của bạn.",
                    "Mua thành công",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);

                if (Shell is { } main) await main.LoadWalletBalanceAsync();
                if (IsDisposed) return;
                _btnBuy.Text = "Đã mua";
                _btnBuy.Enabled = false;

                await LoadDataAsync();
            }
            finally
            {
                if (_btnBuy.Enabled == false && _btnBuy.Text == "Đang xử lý...")
                {
                    _btnBuy.Text = "Mua ngay";
                    _btnBuy.Enabled = true;
                }
            }
        });
    }

    private void BtnAiCheck_Click(object? sender, EventArgs e)
    {
        using var aiForm = ActivatorUtilities.CreateInstance<Pipe_Hub.UI.Forms.Shared.AiSpecsForm>(_serviceProvider);
        aiForm.GameIdToCheck = _gameId;
        aiForm.ShowDialog(this);
    }

    private void BtnTrailer_Click(object? sender, EventArgs e)
    {
        CloseInlineTrailer();
        using var trailerForm = new TrailerForm(
            _currentGame?.Title ?? Text,
            _currentGame?.TrailerUrl,
            _currentGame?.CoverImagePath);
        trailerForm.ShowDialog(this);
    }

    private void UpdateWishlistButton()
    {
        _wishlistLink.SetCount(_wishlistCount);
        _btnWishlist.Text = _isWishlisted ? "♥ Đã yêu thích" : "♡ Yêu thích";
    }

    private async void BtnWishlist_Click(object? sender, EventArgs e) => await ToggleWishlistAsync(_gameId);

    private async Task ToggleWishlistAsync(int id)
    {
        if (_changingWishlist) return;
        _changingWishlist = true;
        try
        {
            await this.RunSafeAsync(async () =>
            {
                bool remove = _wishedIds.Contains(id);
                var result = remove ? await _wishlistService.RemoveAsync(id) : await _wishlistService.AddAsync(id);
                if (IsDisposed || Disposing) return;
                if (!result.IsSuccess)
                {
                    MessageBox.Show(result.ErrorMessage ?? "Không cập nhật được danh sách yêu thích.",
                        "Yêu thích", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (remove) _wishedIds.Remove(id);
                else _wishedIds.Add(id);
                _isWishlisted = _wishedIds.Contains(_gameId);
                _wishlistCount = _wishedIds.Count;
                _previewInfo.SetWished(id, !remove);
                UpdateWishlistButton();
            });
        }
        finally { _changingWishlist = false; }
    }

    internal static (string Minimum, string Recommended) ParseRequirements(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return (string.Empty, string.Empty);

        try
        {
            using var doc = JsonDocument.Parse(json);

            string ReadSection(string name)
            {
                if (!doc.RootElement.TryGetProperty(name, out var section) || section.ValueKind != JsonValueKind.Object)
                    return string.Empty;
                var lines = new List<string>();
                foreach (var prop in section.EnumerateObject())
                {
                    var value = prop.Value.ValueKind == JsonValueKind.String
                        ? prop.Value.GetString()
                        : prop.Value.GetRawText();
                    if (!string.IsNullOrWhiteSpace(value))
                    {
                        var label = prop.Name switch
                        {
                            "OS" => "Hệ điều hành", "Processor" => "Bộ xử lý",
                            "Memory" => "Bộ nhớ", "Graphics" => "Đồ họa",
                            "Storage" => "Lưu trữ", "AdditionalNotes" => "Ghi chú",
                            _ => prop.Name
                        };
                        value = value.Replace("Â·", "·").Replace("Â ", " ");
                        lines.Add($"{label}: {value}");
                    }
                }
                return string.Join(Environment.NewLine, lines);
            }

            return (ReadSection("Minimum"), ReadSection("Recommended"));
        }
        catch
        {
            return (string.Empty, string.Empty);
        }
    }

    private async void BtnAddCart_Click(object? sender, EventArgs e)
    {
        if (_currentGame is not { } game) return;
        if (game.HasPendingOrder) { Shell?.OpenOrderHistoryPage(); return; }
        _btnAddCart.Enabled = false;
        try
        {
            await this.RunSafeAsync(async () =>
            {
                using var cart = ActivatorUtilities.CreateInstance<CartForm>(_serviceProvider);
                if (!_inCart && !await cart.AddGameAsync(game)) return;
                if (IsDisposed) return;
                if (Shell is { } main) { main.OpenCartPage(); return; }
                cart.ShowDialog(this);
                if (!IsDisposed) await LoadDataAsync();
            });
        }
        finally
        {
            if (!IsDisposed && !_hasPurchased && ReferenceEquals(game, _currentGame))
                _btnAddCart.Enabled = true;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            CloseInlineTrailer();
            StopPreview();
            _previewTimer.Dispose();
            _previewWatch.Dispose();
            _preview.Dispose();
            _backdrop?.Dispose();
            _cache?.Dispose();
        }

        base.Dispose(disposing);
    }
}
