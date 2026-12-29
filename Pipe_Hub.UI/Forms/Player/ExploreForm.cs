using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;
using static Pipe_Hub.UI.Controls.StorePromotion;

namespace Pipe_Hub.UI.Forms.Player;

internal sealed record ExploreView(string Keyword, string? Genre, int Price, bool SaleOnly,
    bool IncludeFree, int VisibleCards, int Scroll);

/// <summary>Danh sách game theo thể loại, giá và ưu đãi. Mỗi lần tải thêm tối đa 30 thẻ.</summary>
public partial class ExploreForm : Form, IMessageFilter
{
    private readonly IGameService _gameService;
    private readonly IReviewService _reviewService;
    private readonly IServiceProvider _serviceProvider;
    private readonly ImageCache _cache = new(200);
    private readonly DebounceTimer _debounce = new(300);
    private readonly string? _initialKeyword;
    private readonly string? _initialGenre;
    private readonly string _mode;

    private PlaceholderTextBox _txtSearch = null!;
    private Label _lblTitle = null!;
    private ListBox _lstGenres = null!;
    private RadioButton[] _priceRadios = Array.Empty<RadioButton>();
    private CheckBox _chkSaleOnly = null!;
    private readonly CheckBox _includeFree = new()
    {
        Text = "Gồm game miễn phí", Checked = true, AutoSize = true,
        ForeColor = FrostyTheme.Text, BackColor = FrostyTheme.PanelSoft
    };
    private Label _lblSection = null!;
    private BufferedFlowLayoutPanel _cardsPanel = null!;
    private BufferedFlowLayoutPanel _sideFlow = null!;
    private FrostyButton _btnLoadMore = null!;
    private readonly List<GameDto> _filteredGames = new();
    private int _visibleCardCount;
    private const int CardPageSize = 30;
    private ExploreView? _restore;

    private List<GameDto> _games = new();
    private StoreSearch? _searchIndex;
    private BufferedPanel _pageScroll = null!;
    private BufferedPanel _pageContent = null!;
    private Panel _bodyPanel = null!;
    private Panel _bodyInner = null!;

    // Hover-preview trailer dùng chung 1 WebView2 phủ lên ảnh bìa của thẻ đang hover.
    private readonly HoverTrailerPlayer _trailer = new();
    private SteamGameCard? _hoverCard;
    private readonly System.Windows.Forms.Timer _hoverWatch = new() { Interval = 100 };
    private Point _hoverOrigin;
    private readonly GameHoverInfo _hoverInfo = new();
    private readonly System.Windows.Forms.Timer _hoverInfoTimer = new() { Interval = 300 };
    // Dự phòng offline: trình chiếu ảnh chụp local (Ken Burns) khi không phát được trailer trực tuyến.
    private PictureBox? _hoverSlideshow;
    private readonly System.Windows.Forms.Timer _slideTimer = new() { Interval = 120 };
    private readonly List<Image> _slideImages = new();
    private int _slideIndex;
    private double _slideProgress;

    public ExploreForm(
        IGameService gameService,
        IReviewService reviewService,
        IServiceProvider serviceProvider,
        string? keyword,
        string? genre,
        string? mode)
    {
        _gameService = gameService;
        _reviewService = reviewService;
        _serviceProvider = serviceProvider;
        _initialKeyword = keyword;
        _initialGenre = genre;
        _includeFree.Checked = mode is not ("paid-new" or "paid-hot");
        _mode = _includeFree.Checked ? mode ?? "all" : mode![5..];
        DoubleBuffered = true;
        InitializeComponents();
        Application.AddMessageFilter(this);
        Load += async (s, e) => await LoadGamesAsync();
    }

    private string ResolveTitle() =>
        !string.IsNullOrWhiteSpace(_initialKeyword) ? $"Tìm kiếm: {_initialKeyword}"
        : !string.IsNullOrWhiteSpace(_initialGenre) ? $"Thể loại: {_initialGenre}"
        : _mode switch
        {
            DeepSale => StorePromotion.Heading.ToUpperInvariant(),
            "sale" => "ƯU ĐÃI ĐẶC BIỆT",
            "new" or "hot" or "free" => StoreCharts.Tabs.First(tab => tab.Key == _mode).Label.ToUpperInvariant(),
            "bestselling" => "BÁN CHẠY NHẤT",
            "topcharts" => "TOP CHARTS",
            _ => "KHÁM PHÁ GAME"
        };

    private void InitializeComponents()
    {
        Text = "Khám phá game";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(1100, 640);
        MinimumSize = new Size(880, 560);
        Font = FrostyTheme.UiFont;
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = FrostyTheme.Page;

        var header = BuildSearchBar();
        var body = new Panel { Dock = DockStyle.Top, Height = 660, BackColor = Color.Transparent };
        _bodyPanel = body;

        var content = BuildCardList();
        var sidebar = BuildFilters();
        _bodyInner = new Panel { BackColor = Color.Transparent };
        _bodyInner.Controls.Add(content);
        _bodyInner.Controls.Add(sidebar);
        body.Controls.Add(_bodyInner);
        body.Resize += (s, e) =>
        {
            CenterInColumn(_bodyInner, body.Width);
            _bodyInner.Size = new Size(_bodyInner.Width, body.Height);
        };

        _pageScroll = new BufferedPanel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = FrostyTheme.Page };
        DarkScrollPanel.ApplyDarkScrollTheme(_pageScroll);
        _pageContent = new BufferedPanel { Dock = DockStyle.Top, BackColor = FrostyTheme.Page };
        _pageContent.Controls.Add(body);
        _pageContent.Controls.Add(header);
        _pageScroll.Controls.Add(_pageContent);
        _pageScroll.Resize += (s, e) => LayoutPageContent();
        _pageScroll.Scroll += (s, e) => _pageScroll.Invalidate(true);
        _pageScroll.MouseWheel += (s, e) => _pageScroll.Invalidate(true);

        Controls.Add(_pageScroll);
        Paint += (s, e) => FrostyTheme.PaintPageGradient(this, e);

        ConfigurePreviews();

        // Tag nền trong suốt để ApplyAll không ghi đè, sau đó MakeScrollBackgroundsSolid chuyển về màu đặc.
        body.Tag = "frosty-transparent";
        content.Tag = "frosty-transparent";
        _bodyInner.Tag = "frosty-transparent";
        _cardsPanel.Tag = "frosty-transparent";
        sidebar.Tag = "frosty-panelsoft";
        _sideFlow.Tag = "frosty-panelsoft";

        FrostyTheme.ApplyAll(this);
        MakeScrollBackgroundsSolid();
        LayoutPageContent();
    }

    internal ExploreView CaptureView() => _restore ?? new ExploreView(
        _txtSearch.Text, _lstGenres.SelectedItem as string ?? _initialGenre,
        Math.Max(0, Array.FindIndex(_priceRadios, r => r.Checked)), _chkSaleOnly.Checked,
        _includeFree.Checked, _visibleCardCount, -_pageScroll.AutoScrollPosition.Y);

    internal void Restore(ExploreView view)
    {
        _restore = view;
        _txtSearch.Text = view.Keyword;
        _debounce.Cancel();
        _priceRadios[view.Price].Checked = true;
        _chkSaleOnly.Checked = view.SaleOnly;
        _includeFree.Checked = view.IncludeFree;
    }

    private async Task LoadGamesAsync()
    {
        await this.RunSafeAsync(async () =>
        {
            _games = (await _gameService.GetAllVisibleAsync()).ToList();
            if (IsDisposed) return;
            var genres = _games.SelectMany(game => game.GenreNames)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .ToList();
            _lstGenres.Items.Clear();
            _lstGenres.Items.Add("Tất cả");
            foreach (var g in genres) _lstGenres.Items.Add(g);
            string? genre = _restore?.Genre ?? _initialGenre;
            _lstGenres.SelectedItem = genres.FirstOrDefault(g =>
                string.Equals(g, genre, StringComparison.OrdinalIgnoreCase)) ?? "Tất cả";
            _lstGenres.Invalidate(true);
            _searchIndex = new StoreSearch(_games);
            _debounce.Cancel();
            BuildCards(_restore?.VisibleCards ?? CardPageSize);
            if (_restore != null) _pageScroll.AutoScrollPosition = new Point(0, _restore.Scroll);
            _restore = null;
        });
    }

    private void BuildCards(int initialCount = CardPageSize)
    {
        if (_searchIndex == null) return;
        HideHoverPreview();

        var term = _txtSearch.Text.Trim();
        var genre = _lstGenres.SelectedItem as string;
        var priceIndex = Array.FindIndex(_priceRadios, r => r.Checked);
        if (priceIndex < 0) priceIndex = 0;

        IEnumerable<GameDto> query = term.Length > 0
            ? _searchIndex.Find(new SearchView(term)) : _games;

        if (!string.IsNullOrWhiteSpace(genre) && !string.Equals(genre, "Tất cả", StringComparison.OrdinalIgnoreCase))
            query = query.Where(g => g.GenreNames.Any(n => string.Equals(n, genre, StringComparison.OrdinalIgnoreCase)));

        query = priceIndex switch
        {
            1 => query.Where(g => EffectivePrice(g) < 200_000m),
            2 => query.Where(g => EffectivePrice(g) >= 200_000m && EffectivePrice(g) <= 500_000m),
            3 => query.Where(g => EffectivePrice(g) > 500_000m),
            _ => query
        };

        var now = DateTime.UtcNow;
        if (_chkSaleOnly.Checked)
        {
            query = _mode switch
            {
                DeepSale => query.Where(g => IsDeepSale(g, now)),
                "sale" => StoreCharts.SelectGames(query, "sale", now),
                _ => query.Where(g => IsSaleActive(g, now))
            };
        }
        if (!_includeFree.Checked) query = query.Where(g => !StoreCharts.IsFree(g, now));

        query = _mode switch
        {
            "new" or "hot" or "free" => StoreCharts.SelectGames(query, _mode, now),
            DeepSale => query.OrderBy(g => IsSaleActive(g, now) ? g.SalePrice / g.Price : 1m)
                .ThenByDescending(g => g.SteamReviewCount),
            "bestselling" => query.OrderByDescending(g => g.SteamReviewCount),
            "topcharts" => query
                .OrderByDescending(g => IsSaleActive(g, now)
                    ? (1 - (double)g.SalePrice!.Value / (double)g.Price)
                    : 0)
                .ThenByDescending(g => g.SteamReviewCount),
            _ => query
        };

        var list = query.ToList();

        _filteredGames.Clear();
        _filteredGames.AddRange(list);
        _visibleCardCount = 0;
        DisposeAllCards();
        AppendNextCards(Math.Max(CardPageSize, initialCount));

        var sectionTitle = _mode switch
        {
            "new" or "hot" or "free" => ResolveTitle(),
            DeepSale when _chkSaleOnly.Checked => StorePromotion.Heading.ToUpperInvariant(),
            "sale" when _chkSaleOnly.Checked => "ƯU ĐÃI ĐẶC BIỆT",
            "bestselling" => "BÁN CHẠY NHẤT",
            "topcharts" => "TOP CHARTS",
            _ => "KHÁM PHÁ GAME"
        };
        if (_mode is DeepSale or "sale") _lblTitle.Text = sectionTitle;
        _lblSection.Text = sectionTitle +
            (string.IsNullOrWhiteSpace(genre) || genre == "Tất cả" ? string.Empty : $" · {genre.ToUpperInvariant()}") +
            $" ({list.Count})";
    }

    private void DisposeAllCards()
    {
        _cardsPanel.SuspendLayout();
        try
        {
            foreach (var card in _cardsPanel.Controls.OfType<SteamGameCard>().ToList())
            {
                _cardsPanel.Controls.Remove(card);
                card.Dispose();
            }
        }
        finally
        {
            _cardsPanel.ResumeLayout();
        }
    }

    private void AppendNextCards(int pageSize = CardPageSize)
    {
        var take = Math.Min(pageSize, _filteredGames.Count - _visibleCardCount);
        _cardsPanel.SuspendLayout();
        try
        {
            for (var i = 0; i < take; i++)
            {
                var game = _filteredGames[_visibleCardCount + i];
                var card = new SteamGameCard(game, OpenDetail, _reviewService, _cache);
                card.HoverStarted += OnCardHoverStarted;
                card.HoverEnded += OnCardHoverEnded;
                _cardsPanel.Controls.Add(card);
            }
        }
        finally
        {
            _cardsPanel.ResumeLayout();
        }

        _visibleCardCount += take;
        _btnLoadMore.Visible = _visibleCardCount < _filteredGames.Count;
        _btnLoadMore.Text = _visibleCardCount < _filteredGames.Count
            ? $"Xem thêm ({_filteredGames.Count - _visibleCardCount} game nữa)"
            : "Xem thêm";
        UpdateBodyHeightAndLayout();
        _pageScroll.Invalidate(true);
    }

    private void UpdateBodyHeightAndLayout()
    {
        if (_bodyPanel is null) return;
        var innerWidth = _bodyInner is not null && _bodyInner.Width > 300
            ? _bodyInner.Width
            : _bodyPanel.Width;
        var contentWidth = Math.Max(248, innerWidth - 214 - 12);
        var cols = Math.Max(1, contentWidth / 248);
        var rows = Math.Max(1, (int)Math.Ceiling(_visibleCardCount / (double)cols));
        _bodyPanel.Height = Math.Max(660, 28 + 12 + rows * 230 + (_visibleCardCount < _filteredGames.Count ? 44 : 0));
        LayoutPageContent();
    }

    private void OpenDetail(int gameId)
    {
        HideHoverPreview();
        (TopLevelControl as Main.MainForm)?.OpenGameDetailPage(gameId);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _cache?.Dispose();
            _debounce?.Dispose();
            Application.RemoveMessageFilter(this);
            _hoverWatch.Dispose();
            _hoverInfoTimer.Dispose();
            _trailer.Dispose();
            _slideTimer?.Dispose();
            foreach (var img in _slideImages) img.Dispose();
        }
        base.Dispose(disposing);
    }
}
