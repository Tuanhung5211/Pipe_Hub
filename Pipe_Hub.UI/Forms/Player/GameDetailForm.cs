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

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength].TrimEnd() + "…";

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
