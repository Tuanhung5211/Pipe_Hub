using System.Drawing.Drawing2D;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

/// <summary>
/// Trang chi tiết game theo STEAM_REF.md mục 08 (T5): breadcrumb + tên lớn; hàng hai cột
/// (media 16:9 có mũi tên + dải thumbnail bên trái, capsule/mô tả ngắn/badge/tag bên phải);
/// khung "Mua {game}" dùng PriceBlock; mô tả Label tự giãn; cấu hình hai cột; đánh giá
/// người dùng với badge tổng + ReviewPanel. Toàn trang cuộn dọc một lần trong cột giữa.
/// Mở bằng MainForm.OpenGameDetailPage (nhúng toàn trang) hoặc ShowDialog khi dùng độc lập.
/// </summary>
public class GameDetailForm : Form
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

    private Panel _colPanel = null!;
    private DarkScrollPanel _scroller = null!;
    private Panel _page = null!;

    private Label _lblBreadcrumb = null!;
    private Label _lblTitle = null!;
    private readonly Font _titleFont = new("Segoe UI", 26F, FontStyle.Bold);

    private Panel _mediaPanel = null!;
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
    private Label _lblDescription = null!;
    private Label _lblGenres = null!;
    private Label _lblLanguages = null!;
    private Label _lblReqTitle = null!;
    private Panel _reqPanel = null!;
    private Label _lblReqMin = null!;
    private Label _lblReqRec = null!;
    private Label _commentReqMin = null!;
    private Label _commentReqRec = null!;

    private Label _lblReviewsTitle = null!;
    private ReviewBadge _badgeTotal = null!;
    private ReviewPanel _reviewPanel = null!;

    private bool _isWishlisted;
    private bool _hasPurchased;
    private int _reviewPanelHeight = 320;
    private GameDto? _currentGame;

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

    private void InitializeComponents()
    {
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;

        Text = "Chi tiết game";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(1280, 800);
        MinimumSize = new Size(900, 600);
        Font = FrostyTheme.UiFont;
        FormBorderStyle = FormBorderStyle.Sizable;

        _colPanel = new Panel { Location = new Point(0, 0), Size = new Size(1200, ClientSize.Height), BackColor = FrostyTheme.Page };
        _colPanel.Paint += (s, e) => FrostyTheme.DrawVerticalGradient(e.Graphics, _colPanel.ClientRectangle,
            FrostyTheme.Panel, FrostyTheme.Page);
        _colPanel.Resize += (_, _) => CenterColumn();

        _scroller = new DarkScrollPanel { Dock = DockStyle.Fill };
        _page = new Panel { Location = new Point(0, 0), Size = new Size(1152, 1400), BackColor = Color.Transparent };
        _scroller.Content.Controls.Add(_page);
        _colPanel.Controls.Add(_scroller);

        _lblBreadcrumb = new Label
        {
            Text = "Cửa hàng",
            Height = 20,
            ForeColor = FrostyTheme.Accent,
            BackColor = Color.Transparent
        };
        _page.Controls.Add(_lblBreadcrumb);

        _lblTitle = new Label
        {
            Text = "Đang tải…",
            Font = _titleFont,
            ForeColor = Color.White,
            BackColor = Color.Transparent
        };
        _page.Controls.Add(_lblTitle);

        // Media bên trái + cột phải.
        _mediaPanel = new Panel { BackColor = Color.Transparent };
        _mediaBox = new PictureBox
        {
            Location = new Point(0, 0),
            SizeMode = PictureBoxSizeMode.Normal,
            BackColor = Color.Black
        };
        _mediaBox.Paint += Media_Paint;
        _btnPrevMedia = MediaArrowButton("‹");
        _btnNextMedia = MediaArrowButton("›");
        _btnPrevMedia.Click += (_, _) => StepMedia(-1);
        _btnNextMedia.Click += (_, _) => StepMedia(1);
        _mediaPanel.Controls.Add(_mediaBox);
        _mediaPanel.Controls.Add(_btnPrevMedia);
        _mediaPanel.Controls.Add(_btnNextMedia);
        _page.Controls.Add(_mediaPanel);

        _thumbFlow = new FlowLayoutPanel
        {
            Height = 74,
            BackColor = Color.Transparent,
            Padding = new Padding(0, 8, 0, 0),
            WrapContents = false
        };
        _page.Controls.Add(_thumbFlow);

        _rightPanel = new Panel { BackColor = Color.Transparent };
        _coverBox = new PictureBox
        {
            Location = new Point(0, 0),
            SizeMode = PictureBoxSizeMode.Normal,
            BackColor = FrostyTheme.Panel
        };
        _coverBox.Paint += Media_Paint;
        _lblShortDesc = new Label
        {
            ForeColor = FrostyTheme.Text,
            BackColor = Color.Transparent,
            AutoEllipsis = true,
            // T9 Bước 2: không cho Label tự giãn tràn mép phải — LayoutPage giới hạn theo bề rộng cột.
            AutoSize = false
        };
        _badgeSummary = new ReviewBadge();
        _lblPublisher = new Label
        {
            ForeColor = FrostyTheme.TextMuted,
            BackColor = Color.Transparent,
            AutoEllipsis = true
        };
        _lblTags = new Label
        {
            ForeColor = FrostyTheme.TextMuted,
            BackColor = Color.Transparent
        };
        _rightPanel.Controls.Add(_coverBox);
        _rightPanel.Controls.Add(_lblShortDesc);
        _rightPanel.Controls.Add(_badgeSummary);
        _rightPanel.Controls.Add(_lblPublisher);
        _rightPanel.Controls.Add(_lblTags);
        _page.Controls.Add(_rightPanel);

        BuildBuyPanel();
        _page.Controls.Add(_buyPanel);

        // T13 mục 3: cả ba nút phụ cùng kiểu gradient #417a9b→#2a475e và cùng bề rộng/hàng.
        _btnWishlist = new FrostyButton(secondary: true) { Text = "♡ Wishlist", Size = new Size(186, 36) };
        _btnWishlist.Click += BtnWishlist_Click;
        _btnAiCheck = new FrostyButton(secondary: true) { Text = "⚡ AI Check cấu hình", Size = new Size(186, 36) };
        _btnAiCheck.Click += BtnAiCheck_Click;
        _btnTrailer = new FrostyButton(secondary: true) { Text = "▶ Xem trailer", Size = new Size(186, 36) };
        _btnTrailer.Click += BtnTrailer_Click;
        _page.Controls.Add(_btnWishlist);
        _page.Controls.Add(_btnAiCheck);
        _page.Controls.Add(_btnTrailer);

        _lblDescTitle = SectionLabel("MÔ TẢ");
        _lblDescription = new Label { ForeColor = FrostyTheme.Text, BackColor = Color.Transparent, AutoSize = false };
        _page.Controls.Add(_lblDescTitle);
        _page.Controls.Add(_lblDescription);

        _lblGenres = new Label { Height = 20, ForeColor = FrostyTheme.Text, BackColor = Color.Transparent, AutoEllipsis = true };
        _lblLanguages = new Label { Height = 20, ForeColor = FrostyTheme.TextMuted, BackColor = Color.Transparent, AutoEllipsis = true };
        _page.Controls.Add(_lblGenres);
        _page.Controls.Add(_lblLanguages);

        _lblReqTitle = SectionLabel("CẤU HÌNH YÊU CẦU");
        _reqPanel = new Panel { BackColor = Color.Transparent };
        _commentReqMin = new Label { Text = "Tối thiểu", Font = FrostyTheme.HeaderFont, ForeColor = FrostyTheme.Text, BackColor = Color.Transparent };
        _lblReqMin = new Label { ForeColor = FrostyTheme.TextMuted, BackColor = Color.Transparent };
        _commentReqRec = new Label { Text = "Đề nghị", Font = FrostyTheme.HeaderFont, ForeColor = FrostyTheme.Text, BackColor = Color.Transparent };
        _lblReqRec = new Label { ForeColor = FrostyTheme.TextMuted, BackColor = Color.Transparent };
        _reqPanel.Controls.Add(_commentReqMin);
        _reqPanel.Controls.Add(_lblReqMin);
        _reqPanel.Controls.Add(_commentReqRec);
        _reqPanel.Controls.Add(_lblReqRec);
        _page.Controls.Add(_lblReqTitle);
        _page.Controls.Add(_reqPanel);

        _lblReviewsTitle = SectionLabel("ĐÁNH GIÁ CỦA NGƯỜI DÙNG");
        _badgeTotal = new ReviewBadge { Font = new Font("Segoe UI", 12F, FontStyle.Bold) };
        // ReviewPanel tự đặt Dock=Fill trong ctor — phải tắt để định vị tuyệt đối trong _page,
        // nếu không nó phủ toàn trang và lộ ra sau media/cột phải.
        _reviewPanel = new ReviewPanel { Dock = DockStyle.None, Height = _reviewPanelHeight };
        _page.Controls.Add(_lblReviewsTitle);
        _page.Controls.Add(_badgeTotal);
        _page.Controls.Add(_reviewPanel);

        Controls.Add(_colPanel);
        // T13 mục 5: nền trang gradient trải hết bề ngang form — hai bên cột nội dung không còn mảng đen trơn.
        Paint += (s, e) => FrostyTheme.PaintPageGradient(this, e);
        CenterColumn();
        Resize += (_, _) => CenterColumn();

        FrostyTheme.ApplyAll(this);
        LayoutPage();
    }

    private Button MediaArrowButton(string text) => new()
    {
        Text = text,
        // Đặt Name rõ ràng để kiểm chứng bằng UIA InvokePattern (T5c): WinForms Button không có AutomationId.
        Name = text == "‹" ? "MediaPrevButton" : "MediaNextButton",
        Size = new Size(42, 64),
        FlatStyle = FlatStyle.Flat,
        BackColor = Color.FromArgb(120, 27, 40, 56),
        ForeColor = Color.White,
        Font = new Font("Segoe UI", 20F, FontStyle.Bold),
        Cursor = Cursors.Hand
    };

    private void BuildBuyPanel()
    {
        // T13 mục 3: khung mua gradient #4b5a2f → #242f1f, bo nhẹ; vẽ trong OnPaintBackground
        // để nhãn trong suốt bên trong lấy đúng nền.
        _buyPanel = new GradientPanel
        {
            Size = new Size(780, 118),
            TopColor = FrostyTheme.BuyPanelTop,
            BottomColor = FrostyTheme.BuyPanelBottom,
            CornerRadius = 8,
            BackColor = FrostyTheme.BuyPanelBottom,
            Tag = "frosty-transparent",
            Padding = new Padding(12)
        };
        _lblBuyTitle = new Label
        {
            Text = "Mua game này",
            Location = new Point(12, 10),
            AutoSize = true,
            Font = FrostyTheme.SectionTitleFont,
            ForeColor = Color.White,
            BackColor = Color.Transparent
        };
        _lblSaleNote = new Label
        {
            Text = string.Empty,
            Location = new Point(12, 34),
            AutoSize = true,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            ForeColor = FrostyTheme.Accent,
            BackColor = Color.Transparent
        };
        _lblBalance = new Label
        {
            Text = "Số dư ví: đang tải...",
            Location = new Point(12, 58),
            AutoSize = true,
            ForeColor = FrostyTheme.TextMuted,
            BackColor = Color.Transparent
        };
        _lblOwned = new Label
        {
            Text = "✓ Đã có trong thư viện",
            Location = new Point(12, 44),
            AutoSize = true,
            Font = new Font("Segoe UI", 13F, FontStyle.Bold),
            ForeColor = FrostyTheme.Lime,
            BackColor = Color.Transparent,
            Visible = false
        };
        _priceBlock = new PriceBlock { Location = new Point(500, 10) };
        _btnBuy = new FrostyButton(primary: true)
        {
            Text = "Mua ngay",
            Size = new Size(150, 38)
        };
        _btnBuy.Click += BtnBuy_Click;
        _btnAddCart = new FrostyButton(primary: true, buy: true)
        {
            Text = "Thêm vào giỏ hàng",
            Size = new Size(190, 38)
        };
        _btnAddCart.Click += BtnAddCart_Click;

        _buyPanel.Controls.AddRange(new Control[]
        {
            _lblBuyTitle, _lblSaleNote, _lblBalance, _lblOwned, _priceBlock, _btnBuy, _btnAddCart
        });
    }

    private static Label SectionLabel(string text) => new()
    {
        Text = text,
        Height = 26,
        Padding = new Padding(0, 6, 0, 0),
        Font = FrostyTheme.SectionTitleFont,
        ForeColor = FrostyTheme.Text,
        BackColor = Color.Transparent
    };

    private void CenterColumn()
    {
        if (_colPanel is null) return;
        var w = FrostyTheme.ContentColumnWidth(Math.Max(280, ClientSize.Width));
        _colPanel.Width = w;
        _colPanel.Left = Math.Max(0, (ClientSize.Width - w) / 2);
        _colPanel.Height = ClientSize.Height;
        LayoutPage();
    }

    private static int MeasureWrappedHeight(Label label, string text, int width)
    {
        if (string.IsNullOrEmpty(text)) return label.Height;
        // T13 mục 3: trừ đệm mép phải khi đo để dòng cuối không bị cắt cụt ở mép cột.
        var size = TextRenderer.MeasureText(text, label.Font, new Size(Math.Max(40, width - 6), 0),
            TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
        return size.Height + 6;
    }

    private void LayoutPage()
    {
        if (_page is null || _colPanel is null) return;
        var colW = _colPanel.ClientSize.Width;
        // T10 Bước 1: trừ cả thanh cuộn dọc của _scroller để tổng hai cột + khoảng cách không tràn viewport.
        var scrollBarW = _scroller is not null && _scroller.VerticalScroll.Visible
            ? SystemInformation.VerticalScrollBarWidth + 4
            : 0;
        var innerW = Math.Max(280, colW - 48 - scrollBarW);
        try
        {
            System.IO.File.AppendAllText(@"C:\Users\admin\AppData\Local\Temp\opencode\detail-layout.log",
                $"colW={colW} scrollBarW={scrollBarW} innerW={innerW}\n");
        }
        catch { }
        _page.Width = innerW;
        _scroller.Width = colW;

        var x = 24;
        var y = 16;

        _lblBreadcrumb.Location = new Point(x, y);
        _lblBreadcrumb.Width = innerW;
        y += 22;

        _lblTitle.Location = new Point(x, y);
        _lblTitle.Width = innerW;
        _lblTitle.Height = MeasureWrappedHeight(_lblTitle, _lblTitle.Text, innerW);
        y += _lblTitle.Height + 12;

        var mediaW = (int)(innerW * 0.65);
        var mediaH = Math.Max(120, mediaW * 9 / 16);
        var rightW = Math.Max(160, innerW - mediaW - 16);
        var rightX = x + mediaW + 16;
        try
        {
            System.IO.File.AppendAllText(@"C:\Users\admin\AppData\Local\Temp\opencode\detail-layout.log",
                $"mediaW={mediaW} rightW={rightW} rightX={rightX} rightEdge={rightX + rightW} innerEnd={x + innerW}\n");
        }
        catch { }

        _mediaPanel.Location = new Point(x, y);
        _mediaPanel.Size = new Size(mediaW, mediaH);
        _mediaBox.Size = new Size(mediaW, mediaH);
        _btnPrevMedia.Location = new Point(8, (mediaH - 64) / 2);
        _btnNextMedia.Location = new Point(Math.Max(58, mediaW - 50), (mediaH - 64) / 2);
        _btnPrevMedia.BringToFront();
        _btnNextMedia.BringToFront();

        _thumbFlow.Location = new Point(x, y + mediaH + 8);
        _thumbFlow.Width = mediaW;

        _rightPanel.Location = new Point(rightX, y);
        _rightPanel.Size = new Size(rightW, mediaH + 78);
        var capsuleH = Math.Min(190, (int)(rightW * 353.0 / 616));
        _coverBox.Location = new Point(0, 0);
        _coverBox.Size = new Size(rightW, capsuleH);
        var ry = capsuleH + 10;
        _lblShortDesc.Location = new Point(0, ry);
        // T13 mục 3 (vòng chụp): chừa 14px mép phải — Label/GDI+ có thể đặt từ cuối tràn 1 ký tự
        // ("dangerous" bị cắt thành "dangerou" ở 1920) khi bề rộng vừa khít.
        _lblShortDesc.Width = Math.Max(40, rightW - 14);
        _lblShortDesc.MaximumSize = new Size(Math.Max(40, rightW - 14), 0);
        _lblShortDesc.Height = MeasureWrappedHeight(_lblShortDesc, _lblShortDesc.Text, rightW - 14);
        ry += _lblShortDesc.Height + 6;
        _badgeSummary.Location = new Point(0, ry);
        ry += 22;
        _lblPublisher.Location = new Point(0, ry);
        _lblPublisher.Width = rightW;
        // Không có nhà phát hành thật thì ẩn dòng và không chiếm chiều cao (T8b).
        _lblPublisher.Visible = !string.IsNullOrWhiteSpace(_lblPublisher.Text);
        if (_lblPublisher.Visible) ry += 20;
        _lblTags.Location = new Point(0, ry);
        _lblTags.Width = rightW;
        _lblTags.Height = MeasureWrappedHeight(_lblTags, _lblTags.Text, rightW);

        y += mediaH + 78;

        _buyPanel.Location = new Point(x, y);
        _buyPanel.Width = mediaW;
        _lblBuyTitle.Text = _currentGame is null ? "Mua game này" : $"Mua {_currentGame.Title}";
        _priceBlock.Location = new Point(mediaW - _priceBlock.Width - 12, 10);
        _btnAddCart.Location = new Point(mediaW - 12 - _btnAddCart.Width, _buyPanel.Height - 48);
        _btnBuy.Location = new Point(_btnAddCart.Left - _btnBuy.Width - 8, _buyPanel.Height - 48);
        y += _buyPanel.Height + 12;

        // T13 mục 3: ba nút phụ một hàng, bề rộng bằng nhau (186) và khoảng cách đều (8px).
        _btnWishlist.Location = new Point(x, y);
        _btnAiCheck.Location = new Point(x + 194, y);
        _btnTrailer.Location = new Point(x + 388, y);
        y += 48;

        _lblDescTitle.Location = new Point(x, y);
        _lblDescTitle.Width = innerW;
        y += 28;
        _lblDescription.Location = new Point(x, y);
        _lblDescription.Width = Math.Max(40, innerW - 6);
        _lblDescription.MaximumSize = new Size(Math.Max(40, innerW - 6), 0);
        _lblDescription.Height = MeasureWrappedHeight(_lblDescription, _lblDescription.Text, innerW);
        y += _lblDescription.Height + 10;

        _lblGenres.Location = new Point(x, y);
        _lblGenres.Width = innerW;
        if (_lblLanguages.Visible)
        {
            _lblLanguages.Location = new Point(x, y + 22);
            _lblLanguages.Width = innerW;
            y += 52;
        }
        else
        {
            y += 30;
        }

        _lblReqTitle.Location = new Point(x, y);
        _lblReqTitle.Width = innerW;
        y += 28;
        var reqColW = (innerW - 24) / 2;
        // Tọa độ tương đối trong _reqPanel (không dùng tọa độ trang như trước).
        _lblReqMin.Location = new Point(0, 20);
        _lblReqMin.Width = reqColW;
        _lblReqMin.Height = MeasureWrappedHeight(_lblReqMin, _lblReqMin.Text, reqColW);
        _commentReqMin.Location = new Point(0, 0);
        _commentReqRec.Location = new Point(reqColW + 24, 0);
        _lblReqRec.Location = new Point(reqColW + 24, 20);
        _lblReqRec.Width = reqColW;
        _lblReqRec.Height = MeasureWrappedHeight(_lblReqRec, _lblReqRec.Text, reqColW);
        var reqH = Math.Max(_lblReqMin.Height, _lblReqRec.Height) + 24;
        _reqPanel.Location = new Point(x, y);
        _reqPanel.Size = new Size(innerW, reqH);
        y += reqH + 12;

        _lblReviewsTitle.Location = new Point(x, y);
        _lblReviewsTitle.Width = innerW;
        y += 28;
        _badgeTotal.Location = new Point(x, y);
        y += 24;
        _reviewPanel.Location = new Point(x, y);
        _reviewPanel.Size = new Size(innerW, _reviewPanelHeight);
        y += _reviewPanelHeight + 24;

        _page.Height = y;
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
            // FINAL mục B: breadcrumb chỉ dùng GenreNames (không fallback thẻ capsule).
            var firstGenre = game.GenreNames.FirstOrDefault() ?? "Game";
            _lblBreadcrumb.Text = $"Cửa hàng > {firstGenre} > {game.Title}";
            var publisherDisplay = FrostyTheme.DisplayPublisher(game.PublisherName, null);
            // Tránh lặp tiền tố khi PublisherName đã chứa sẵn "Nhà phát hành: ...".
            if (publisherDisplay.StartsWith("Nhà phát hành:", StringComparison.OrdinalIgnoreCase))
                publisherDisplay = publisherDisplay["Nhà phát hành:".Length..].Trim();
            _lblPublisher.Text = string.IsNullOrEmpty(publisherDisplay) ? string.Empty : $"Nhà phát hành: {publisherDisplay}";

            var now = DateTime.UtcNow;
            var isOnSale = game.SalePrice.HasValue
                        && game.SaleStartAt.HasValue
                        && game.SaleEndAt.HasValue
                        && game.SaleStartAt.Value <= now
                        && game.SaleEndAt.Value >= now;
            _priceBlock.SetPrice(game.Price, isOnSale ? game.SalePrice : null);
            _lblSaleNote.Text = isOnSale ? "ƯU ĐÃI ĐẶC BIỆT! Kết thúc theo lịch khuyến mãi" : string.Empty;

            _lblDescription.Text = game.Description ?? "(không có mô tả)";
            _lblShortDesc.Text = Truncate(game.Description ?? string.Empty, 220);
            var (minReq, recReq) = ParseRequirements(game.SystemRequirementsJson);
            _lblReqMin.Text = string.IsNullOrWhiteSpace(minReq) ? "Chưa có thông tin cấu hình." : minReq;
            _lblReqRec.Text = string.IsNullOrWhiteSpace(recReq) ? "Chưa có thông tin cấu hình." : recReq;
            _lblGenres.Text = "Thể loại: " + (game.GenreNames.Count > 0
                ? string.Join(", ", game.GenreNames) : "—");

            var tags = ParseStringArray(game.CapsuleTagsJson);
            if (tags.Count == 0) tags = game.TagNames.ToList();
            _lblTags.Text = tags.Count > 0 ? string.Join("  ", tags.Take(8).Select(t => "#" + t.TrimStart('#'))) : string.Empty;
            // T9c Bước 4: ẩn dòng Ngôn ngữ khi không có dữ liệu (trước đây hiện "Ngôn ngữ: —").
            _lblLanguages.Text = game.LanguageNames.Count > 0
                ? "Ngôn ngữ: " + string.Join(", ", game.LanguageNames)
                : string.Empty;
            _lblLanguages.Visible = game.LanguageNames.Count > 0;

            SetMedia(game);

            var wallet = await _walletService.GetMyWalletAsync();
            _lblBalance.Text = $"Số dư ví: {FrostyTheme.FormatPrice(wallet.Balance)}";
            if (IsDisposed) return;
            LayoutPage();

            if (game.Status != "Approved")
            {
                _btnBuy.Enabled = false;
                _btnBuy.Text = "Chưa mở bán";
            }

            _hasPurchased = await _reviewService.HasPurchasedGameAsync(_gameId);
            if (IsDisposed) return;
            if (_hasPurchased)
            {
                _lblOwned.Visible = true;
                _lblOwned.Location = new Point(12, 54);
                _lblBalance.Visible = false;
                _priceBlock.Visible = false;
                _btnBuy.Visible = false;
                _btnAddCart.Visible = false;
                _lblSaleNote.Visible = false;
            }

            _isWishlisted = await _wishlistService.IsInWishlistAsync(_gameId);
            UpdateWishlistButton();

            var reviews = await _reviewService.GetByGameAsync(_gameId);
            if (IsDisposed) return;
            var recommended = reviews.Count(r => r.IsRecommended == true);
            var metaRatio = SteamMeta.TryGetPositiveRatio(game.FrostyKey, out var rr) ? rr : (double?)null;
            _badgeSummary.SetReviews(recommended, reviews.Count,
                game.SteamReviewCount > 0 ? game.SteamReviewCount : null, metaRatio);
            _badgeTotal.SetReviews(recommended, reviews.Count,
                game.SteamReviewCount > 0 ? game.SteamReviewCount : null, metaRatio);
            _reviewPanelHeight = Math.Clamp(140 + Math.Min(reviews.Count, 18) * 23, 220, 560);

            await _reviewPanel.LoadAsync(_reviewService, _gameId);
            _reviewPanel.SetPurchased(_hasPurchased);
            if (IsDisposed) return;
            LayoutPage();
        });
    }

    private void SetMedia(GameDto game)
    {
        _shots.Clear();
        _shots.AddRange(ParseStringArray(game.ScreenshotsJson));
        _mediaIndex = 0;

        var coverPath = game.CoverImagePath;
        var capsule = CapsulePath(coverPath);
        _ = _cache.LoadIntoAsync(_coverBox, capsule);
        ShowMedia(0, fallbackCover: coverPath);

        _thumbFlow.Controls.Clear();
        // T9c Bước 4: chỉ hiện số thumbnail vừa bề rộng cột media ở 1280 (mỗi ô 126+6px,
        // cộng ô Trailer) để nút Trailer không đè lên thumbnail cuối.
        var mediaWNow = Math.Max(280, _page is null ? 760 : _page.Width - 48);
        var fits = Math.Max(1, (mediaWNow - 132) / 132);
        var thumbCount = Math.Min(6, fits);
        var thumbPaths = _shots.Select(SteamGameCard.ResolveImagePath).Where(p => p is not null).Cast<string>().Take(thumbCount).ToList();
        for (var i = 0; i < thumbPaths.Count; i++)
        {
            var thumb = new PictureBox
            {
                Size = new Size(126, 66),
                Margin = new Padding(0, 0, 6, 0),
                SizeMode = PictureBoxSizeMode.Normal,
                BackColor = FrostyTheme.Panel,
                Cursor = Cursors.Hand
            };
            thumb.Paint += Media_Paint;
            var capturedIndex = i;
            thumb.Click += (_, _) => ShowMedia(capturedIndex);
            _ = _cache.LoadIntoAsync(thumb, thumbPaths[i]);
            _thumbFlow.Controls.Add(thumb);
        }

        var trailerTile = new Button
        {
            Text = "▶ Trailer",
            Size = new Size(126, 66),
            Margin = new Padding(0, 0, 6, 0),
            FlatStyle = FlatStyle.Flat,
            BackColor = FrostyTheme.AccentDark,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 10F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        trailerTile.FlatAppearance.BorderSize = 0;
        trailerTile.Click += BtnTrailer_Click;
        _thumbFlow.Controls.Add(trailerTile);

        var hasShots = _shots.Count > 1;
        _btnPrevMedia.Visible = hasShots;
        _btnNextMedia.Visible = hasShots;
    }

    private void ShowMedia(int index, string? fallbackCover = null)
    {
        if (_shots.Count == 0)
        {
            if (!string.IsNullOrWhiteSpace(fallbackCover))
                _ = _cache.LoadIntoAsync(_mediaBox, fallbackCover);
            return;
        }
        _mediaIndex = ((index % _shots.Count) + _shots.Count) % _shots.Count;
        _ = _cache.LoadIntoAsync(_mediaBox, _shots[_mediaIndex]);
    }

    private void StepMedia(int direction) => ShowMedia(_mediaIndex + direction);

    private static string? CapsulePath(string? cover)
    {
        if (string.IsNullOrWhiteSpace(cover)) return null;
        var capsule = cover.Replace("cover.jpg", "capsule_616x353.jpg");
        return SteamGameCard.ResolveImagePath(capsule) is not null ? capsule : cover;
    }

    private void Media_Paint(object? sender, PaintEventArgs e)
    {
        if (sender is not PictureBox pic) return;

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

        FrostyTheme.DrawVerticalGradient(e.Graphics, pic.ClientRectangle, FrostyTheme.AccentDark, FrostyTheme.Panel);
        var letter = string.IsNullOrWhiteSpace(_currentGame?.Title) ? "P" : _currentGame!.Title[..1].ToUpperInvariant();
        using var letterFont = new Font("Segoe UI", 36F, FontStyle.Bold);
        using var letterBrush = new SolidBrush(Color.FromArgb(140, 190, 230));
        e.Graphics.DrawString(letter, letterFont, letterBrush, new PointF(12, 12));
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
            "Bạn có chắc chắn muốn mua game này?",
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

                var result = await _orderService.PurchaseAsync(_gameId);

                if (!result.IsSuccess)
                {
                    MessageBox.Show(
                        result.ErrorMessage ?? "Mua game thất bại.",
                        "Mua game",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    _btnBuy.Enabled = true;
                    _btnBuy.Text = "Mua ngay";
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
        using var trailerForm = new TrailerForm(
            _currentGame?.Title ?? Text,
            _currentGame?.TrailerUrl,
            _currentGame?.CoverImagePath);
        trailerForm.ShowDialog(this);
    }

    private void UpdateWishlistButton()
    {
        _btnWishlist.Text = _isWishlisted ? "♥ Đã lưu wishlist" : "♡ Wishlist";
    }

    private async void BtnWishlist_Click(object? sender, EventArgs e)
    {
        await this.RunSafeAsync(async () =>
        {
            var result = _isWishlisted
                ? await _wishlistService.RemoveAsync(_gameId)
                : await _wishlistService.AddAsync(_gameId);

            if (!result.IsSuccess)
            {
                MessageBox.Show(result.ErrorMessage ?? "Không cập nhật được wishlist.",
                    "Wishlist", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _isWishlisted = !_isWishlisted;
            UpdateWishlistButton();
        });
    }

    private static (string Minimum, string Recommended) ParseRequirements(string? json)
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
                        lines.Add($"{prop.Name}: {value}");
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
        using var cartForm = ActivatorUtilities.CreateInstance<CartForm>(_serviceProvider);
        if (_currentGame is not null) await cartForm.AddGameAsync(_currentGame);
        cartForm.ShowDialog(this);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _cache?.Dispose();
            _titleFont?.Dispose();
        }

        base.Dispose(disposing);
    }
}
