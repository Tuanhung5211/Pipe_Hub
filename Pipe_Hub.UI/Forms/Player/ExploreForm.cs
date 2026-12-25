using Microsoft.Extensions.DependencyInjection;
using Microsoft.Web.WebView2.WinForms;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

/// <summary>
/// Trang riêng cho bộ lọc + lưới thẻ (Đợt A theo PipeWeb): chuyển từ thân Trang chủ cũ sang,
/// mở từ ô tìm kiếm/thể loại/ưu đãi trên Trang chủ. Giữ ListBox Thể loại cho rubric,
/// lưới phân trang 30 thẻ/lượt với nút Xem thêm, hover preview trailer/ảnh + hộp thông tin game.
/// </summary>
public class ExploreForm : Form, IMessageFilter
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
    private Label _lblSection = null!;
    private BufferedFlowLayoutPanel _cardsPanel = null!;
    private BufferedFlowLayoutPanel _sideFlow = null!;
    private FrostyButton _btnLoadMore = null!;
    private readonly List<GameDto> _filteredGames = new();
    private int _visibleCardCount;
    private const int CardPageSize = 30;
    private int _lastLoggedBodyHeight = -1;
    private StatusStrip _statusStrip = null!;
    private ToolStripStatusLabel _lblCount = null!;

    private List<GameDto> _games = new();
    private BufferedPanel _pageScroll = null!;
    private BufferedPanel _pageContent = null!;
    private Panel _bodyPanel = null!;
    private Panel _bodyInner = null!;

    // Hover-preview trailer dùng chung 1 WebView2 phủ lên ảnh bìa của thẻ đang hover.
    private WebView2? _hoverPreview;
    private SteamGameCard? _hoverCard;
    private readonly System.Windows.Forms.Timer _hoverHideTimer = new() { Interval = 350 };
    private readonly System.Windows.Forms.Timer _hoverWatch = new() { Interval = 100 };
    private Point _hoverOrigin;
    private readonly GameHoverInfo _hoverInfo = new();
    private readonly System.Windows.Forms.Timer _hoverInfoTimer = new() { Interval = 300 };
    private bool _hoverPreviewReady;
    private bool _hoverInitFailed;
    private string? _hoverUrl;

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
        _mode = mode ?? "all";
        DoubleBuffered = true;
        InitializeComponents();
        Application.AddMessageFilter(this);
        FormClosed += (s, e) => Application.RemoveMessageFilter(this);
        Load += async (s, e) => await LoadGamesAsync();
    }

    private string ResolveTitle() =>
        !string.IsNullOrWhiteSpace(_initialKeyword) ? $"Tìm kiếm: {_initialKeyword}"
        : !string.IsNullOrWhiteSpace(_initialGenre) ? $"Thể loại: {_initialGenre}"
        : _mode switch
        {
            "sale" => "ƯU ĐÃI ĐẶC BIỆT",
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

        // Header: tiêu đề + ô tìm (từ khóa ban đầu nếu mở từ ô tìm Trang chủ).
        var header = new Panel { Dock = DockStyle.Top, Height = 52, Padding = new Padding(16, 10, 16, 0), BackColor = FrostyTheme.Page };
        _lblTitle = new Label
        {
            Dock = DockStyle.Fill,
            Text = ResolveTitle(),
            Font = new Font("Segoe UI", 15F, FontStyle.Bold),
            ForeColor = Color.White,
            TextAlign = ContentAlignment.MiddleLeft
        };
        header.Controls.Add(_lblTitle);

        _txtSearch = new PlaceholderTextBox
        {
            Placeholder = "tìm kiếm",
            PlaceholderText = "tìm kiếm",
            Dock = DockStyle.Right,
            Width = 320,
            Height = 28,
            BorderStyle = BorderStyle.None,
            BackColor = FrostyTheme.SearchBoxBg,
            ForeColor = FrostyTheme.Text,
            Font = FrostyTheme.UiFont,
            Tag = "frosty-searchbox"
        };
        if (!string.IsNullOrWhiteSpace(_initialKeyword)) _txtSearch.Text = _initialKeyword;
        _txtSearch.TextChanged += (s, e) =>
            _debounce.Debounce(() => { if (!IsDisposed) BuildCards(); });
        header.Controls.Add(_txtSearch);
        _txtSearch.BringToFront();

        // Thân trang: sidebar lọc + lưới thẻ (chuyển từ thân Trang chủ cũ).
        var body = new Panel { Dock = DockStyle.Top, Height = 660, BackColor = Color.Transparent };
        _bodyPanel = body;

        var content = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
        _lblSection = new Label
        {
            Dock = DockStyle.Top,
            Height = 28,
            Padding = new Padding(12, 6, 0, 0),
            Text = ResolveTitle(),
            Font = new Font("Segoe UI", 11F, FontStyle.Bold),
            ForeColor = FrostyTheme.Text,
            BackColor = Color.Transparent
        };
        _cardsPanel = new BufferedFlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = false,
            BackColor = Color.Transparent,
            Padding = new Padding(6, 2, 6, 10)
        };
        var loadMoreBar = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 44,
            Padding = new Padding(0, 6, 0, 6),
            BackColor = FrostyTheme.Page
        };
        _btnLoadMore = new FrostyButton(secondary: true)
        {
            Text = "Xem thêm",
            Size = new Size(190, 32),
            Visible = false
        };
        _btnLoadMore.Click += (s, e) => AppendNextCards();
        loadMoreBar.Controls.Add(_btnLoadMore);
        loadMoreBar.Resize += (s, e) =>
        {
            _btnLoadMore.Left = Math.Max(0, (loadMoreBar.ClientSize.Width - _btnLoadMore.Width) / 2);
            _btnLoadMore.Top = 6;
        };

        content.Controls.Add(_cardsPanel);
        content.Controls.Add(loadMoreBar);
        content.Controls.Add(_lblSection);

        var sidebar = new Panel
        {
            Dock = DockStyle.Left,
            Width = 214,
            BackColor = FrostyTheme.PanelSoft,
            Padding = new Padding(12)
        };
        _sideFlow = new BufferedFlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = false,
            BackColor = FrostyTheme.PanelSoft
        };

        var lblFilter = new Label
        {
            Text = "BỘ LỌC",
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 10),
            Font = new Font("Segoe UI", 11F, FontStyle.Bold),
            ForeColor = FrostyTheme.Accent,
            BackColor = FrostyTheme.PanelSoft
        };
        var lblGenres = new Label
        {
            Text = "Thể loại",
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 4),
            Font = FrostyTheme.HeaderFont,
            ForeColor = FrostyTheme.Text,
            BackColor = FrostyTheme.PanelSoft
        };
        _lstGenres = new ListBox
        {
            Width = 186,
            Height = 228,
            BorderStyle = BorderStyle.None,
            BackColor = FrostyTheme.Panel,
            ForeColor = FrostyTheme.Text,
            Font = FrostyTheme.UiFont,
            Margin = new Padding(0, 0, 0, 12),
            // FINAL mục B: DrawMode.Normal để Windows tự vẽ toàn bộ items (xem ghi chú ở StorefrontForm).
            DrawMode = DrawMode.Normal,
            IntegralHeight = false,
            ItemHeight = 24
        };
        DarkScrollPanel.ApplyDarkScrollTheme(_lstGenres);
        _lstGenres.SelectedIndexChanged += (s, e) => BuildCards();

        var lblPrice = new Label
        {
            Text = "Khoảng giá",
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 4),
            Font = FrostyTheme.HeaderFont,
            ForeColor = FrostyTheme.Text,
            BackColor = FrostyTheme.PanelSoft
        };
        var priceTexts = new[] { "Tất cả mức giá", "Dưới 200k", "200k – 500k", "Trên 500k" };
        _priceRadios = priceTexts.Select((text, i) => new RadioButton
        {
            Text = text,
            AutoSize = true,
            Checked = i == 0,
            Margin = new Padding(0, 0, 0, 3),
            ForeColor = FrostyTheme.Text,
            BackColor = FrostyTheme.PanelSoft
        }).ToArray();
        foreach (var radio in _priceRadios)
            radio.CheckedChanged += (s, e) => { if (radio.Checked) BuildCards(); };

        _chkSaleOnly = new CheckBox
        {
            Text = "Đang giảm giá",
            AutoSize = true,
            Margin = new Padding(0, 8, 0, 0),
            ForeColor = FrostyTheme.Text,
            BackColor = FrostyTheme.PanelSoft
        };
        _chkSaleOnly.CheckedChanged += (s, e) => BuildCards();
        if (_mode == "sale") _chkSaleOnly.Checked = true;

        var lblHint = new Label
        {
            Text = "Lọc kết hợp với ô tìm kiếm phía trên.",
            AutoSize = true,
            MaximumSize = new Size(186, 0),
            Margin = new Padding(0, 12, 0, 0),
            ForeColor = FrostyTheme.TextMuted,
            BackColor = FrostyTheme.PanelSoft
        };

        _sideFlow.Controls.Add(lblFilter);
        _sideFlow.Controls.Add(lblGenres);
        _sideFlow.Controls.Add(_lstGenres);
        _sideFlow.Controls.Add(lblPrice);
        foreach (var radio in _priceRadios) _sideFlow.Controls.Add(radio);
        _sideFlow.Controls.Add(_chkSaleOnly);
        _sideFlow.Controls.Add(lblHint);
        sidebar.Controls.Add(_sideFlow);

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

        _statusStrip = new StatusStrip { Dock = DockStyle.Bottom, Visible = false };
        _lblCount = new ToolStripStatusLabel { Text = "0 game", Spring = true, TextAlign = ContentAlignment.MiddleLeft };
        _statusStrip.Items.Add(_lblCount);

        Controls.Add(_pageScroll);
        Controls.Add(_statusStrip);
        Paint += (s, e) => FrostyTheme.PaintPageGradient(this, e);

        _hoverHideTimer.Tick += (s, e) => { _hoverHideTimer.Stop(); HideHoverPreview(); };
        _hoverWatch.Tick += (_, _) =>
        {
            if (_hoverCard is null || _hoverCard.IsDisposed || !Visible) { HideHoverPreview(); return; }
            var origin = _hoverCard.PointToScreen(Point.Empty);
            var rect = new Rectangle(origin, _hoverCard.Size);
            if (origin != _hoverOrigin || !rect.Contains(Cursor.Position)) HideHoverPreview();
        };
        _hoverInfoTimer.Tick += (_, _) =>
        {
            _hoverInfoTimer.Stop();
            if (_hoverCard is not null && !_hoverCard.IsDisposed && Visible) ShowHoverInfo(_hoverCard);
        };
        Controls.Add(_hoverInfo);
        _hoverInfo.Visible = false;

        _hoverPreview = new WebView2 { Visible = false, BackColor = Color.Black };
        Controls.Add(_hoverPreview);

        _hoverSlideshow = new PictureBox
        {
            Visible = false,
            BackColor = Color.Black,
            SizeMode = PictureBoxSizeMode.Normal
        };
        _hoverSlideshow.Paint += HoverSlideshow_Paint;
        Controls.Add(_hoverSlideshow);
        _slideTimer.Tick += (s, e) =>
        {
            _slideProgress += 0.12;
            if (_slideProgress >= 1.0)
            {
                _slideProgress = 0;
                if (_slideImages.Count > 0) _slideIndex = (_slideIndex + 1) % _slideImages.Count;
            }
            _hoverSlideshow?.Invalidate();
        };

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

    private void MakeScrollBackgroundsSolid()
    {
        if (_pageScroll is null) return;
        var sidebar = _sideFlow?.Parent;
        var stack = new Stack<(Control C, bool InSidebar)>();
        stack.Push((_pageScroll, false));
        while (stack.Count > 0)
        {
            var (c, inSidebar) = stack.Pop();
            var childInSidebar = inSidebar || ReferenceEquals(c, sidebar);
            if (c.BackColor == Color.Transparent)
                c.BackColor = childInSidebar ? FrostyTheme.PanelSoft : FrostyTheme.Page;
            foreach (Control child in c.Controls) stack.Push((child, childInSidebar));
        }
    }

    public bool PreFilterMessage(ref Message m)
    {
        if (m.Msg == 0x020A && _pageScroll is not null && !_pageScroll.IsDisposed)
        {
            _pageScroll.Invalidate(true);
            HideHoverPreview();
        }
        return false;
    }

    private void CenterColumn()
    {
        if (_bodyInner is null || _bodyPanel is null) return;
        CenterInColumn(_bodyInner, _bodyPanel.Width);
        _bodyInner.Size = new Size(_bodyInner.Width, _bodyPanel.Height);
    }

    private static void CenterInColumn(Control inner, int availableWidth)
    {
        var colW = FrostyTheme.ContentColumnWidth(Math.Max(280, availableWidth));
        inner.Width = colW;
        inner.Left = Math.Max(0, (availableWidth - colW) / 2);
    }

    private void LayoutPageContent()
    {
        if (_pageScroll is null || _pageContent is null || _bodyPanel is null) return;
        _pageContent.SuspendLayout();
        try
        {
            _pageContent.Height = 52 + _bodyPanel.Height;
        }
        finally
        {
            _pageContent.PerformLayout();
            _pageContent.ResumeLayout(true);
        }

        if (_bodyPanel.Height != _lastLoggedBodyHeight)
        {
            _lastLoggedBodyHeight = _bodyPanel.Height;
            try
            {
                System.IO.File.AppendAllText(
                    Path.Combine(AppContext.BaseDirectory, "storefront-layout.log"),
                    $"EXPLORE pageContentH={_pageContent.Height} bodyH={_bodyPanel.Height} pageChildren={_pageContent.Controls.Count} cards={_cardsPanel?.Controls.Count ?? -1} visibleCards={_visibleCardCount} filtered={_filteredGames.Count}\n");
            }
            catch { }
        }
    }

    private async Task LoadGamesAsync()
    {
        await this.RunSafeAsync(async () =>
        {
            _games = (await _gameService.GetAllVisibleAsync()).ToList();
            if (IsDisposed) return;

            var genres = _games.SelectMany(GetAllGenres)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .ToList();
            _lstGenres.Items.Clear();
            _lstGenres.Items.Add("Tất cả");
            foreach (var g in genres) _lstGenres.Items.Add(g);
            _lstGenres.SelectedItem = !string.IsNullOrWhiteSpace(_initialGenre)
                && genres.Contains(_initialGenre, StringComparer.OrdinalIgnoreCase)
                ? genres.First(g => string.Equals(g, _initialGenre, StringComparison.OrdinalIgnoreCase))
                : "Tất cả";
            _lstGenres.Invalidate(true);

            BuildCards();
        });
    }

    private void BuildCards()
    {
        if (_games.Count == 0) return;
        HideHoverPreview();

        var term = _txtSearch.Text.Trim();
        var genre = _lstGenres.SelectedItem as string;
        var priceIndex = Array.FindIndex(_priceRadios, r => r.Checked);
        if (priceIndex < 0) priceIndex = 0;

        IEnumerable<GameDto> query = _games;

        if (!string.IsNullOrWhiteSpace(genre) && !string.Equals(genre, "Tất cả", StringComparison.OrdinalIgnoreCase))
            query = query.Where(g => GetAllGenres(g).Any(n => string.Equals(n, genre, StringComparison.OrdinalIgnoreCase)));

        query = priceIndex switch
        {
            1 => query.Where(g => EffectivePrice(g) < 200_000m),
            2 => query.Where(g => EffectivePrice(g) >= 200_000m && EffectivePrice(g) <= 500_000m),
            3 => query.Where(g => EffectivePrice(g) > 500_000m),
            _ => query
        };

        if (_chkSaleOnly.Checked)
        {
            var now = DateTime.UtcNow;
            query = query.Where(g => IsSaleActive(g, now));
        }

        if (!string.IsNullOrWhiteSpace(term))
            query = query.Where(g => g.Title.Contains(term, StringComparison.OrdinalIgnoreCase));

        query = _mode switch
        {
            "sale" => query.Where(g => IsSaleActive(g, DateTime.UtcNow)),
            "bestselling" => query.OrderByDescending(g => g.SteamReviewCount),
            "topcharts" => query
                .OrderByDescending(g => g.SalePrice.HasValue && g.Price > 0
                    ? (1 - (double)g.SalePrice.Value / (double)g.Price)
                    : 0)
                .ThenByDescending(g => g.SteamReviewCount),
            _ => query
        };

        var list = query.ToList();

        _filteredGames.Clear();
        _filteredGames.AddRange(list);
        _visibleCardCount = 0;
        DisposeAllCards();
        AppendNextCards();

        var sectionTitle = _mode switch
        {
            "sale" => "ƯU ĐÃI ĐẶC BIỆT",
            "bestselling" => "BÁN CHẠY NHẤT",
            "topcharts" => "TOP CHARTS",
            _ => "KHÁM PHÁ GAME"
        };
        _lblSection.Text = sectionTitle +
            (string.IsNullOrWhiteSpace(genre) || genre == "Tất cả" ? string.Empty : $" · {genre.ToUpperInvariant()}") +
            $" ({list.Count})";
        _lblCount.Text = $"{list.Count} game";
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

    private void AppendNextCards()
    {
        if (_visibleCardCount >= _filteredGames.Count) return;

        var take = Math.Min(CardPageSize, _filteredGames.Count - _visibleCardCount);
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
        _bodyPanel.Height = Math.Max(660, 28 + 12 + rows * 230 + (_btnLoadMore.Visible ? 44 : 0));
        LayoutPageContent();
    }

    private void OpenDetail(int gameId)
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

    private static List<string> GetAllGenres(GameDto game) => game.GenreNames.ToList();

    private static decimal EffectivePrice(GameDto game)
    {
        var now = DateTime.UtcNow;
        return IsSaleActive(game, now) ? game.SalePrice!.Value : game.Price;
    }

    private static bool IsSaleActive(GameDto game, DateTime now) =>
        game.SalePrice.HasValue
        && game.Price > 0
        && game.SalePrice.Value < game.Price
        && (game.SaleStartAt is null || game.SaleStartAt.Value <= now)
        && (game.SaleEndAt is null || game.SaleEndAt.Value >= now);

    private static List<string> ParseStringArray(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new List<string>();
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != System.Text.Json.JsonValueKind.Array) return new List<string>();
            return doc.RootElement.EnumerateArray()
                .Where(e => e.ValueKind == System.Text.Json.JsonValueKind.String)
                .Select(e => e.GetString() ?? string.Empty)
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .ToList();
        }
        catch
        {
            return new List<string>();
        }
    }

    // ===== Hover preview (chuyển từ StorefrontForm) =====

    private void OnCardHoverStarted(object? sender, EventArgs e)
    {
        if (sender is not SteamGameCard card || _hoverCard == card) return;
        HideHoverPreview();
        _hoverHideTimer.Stop();
        _hoverCard = card;
        _hoverOrigin = card.PointToScreen(Point.Empty);
        _hoverWatch.Start();
        _hoverInfoTimer.Stop();
        _hoverInfoTimer.Start();
        _ = ShowHoverPreviewAsync(card);
    }

    private void OnCardHoverEnded(object? sender, EventArgs e)
    {
        if (sender is SteamGameCard card)
        {
            var topLeft = card.PointToScreen(Point.Empty);
            var rect = new Rectangle(topLeft, card.Size);
            if (rect.Contains(Cursor.Position)) return;
        }
        _hoverHideTimer.Start();
    }

    private async Task ShowHoverPreviewAsync(SteamGameCard card)
    {
        var url = card.Game.TrailerUrl;
        if (!string.IsNullOrWhiteSpace(url) && !_hoverInitFailed && _hoverPreview is not null && !IsDisposed)
        {
            if (await TryShowVideoPreviewAsync(card, url)) return;
            if (IsDisposed || _hoverCard != card) return;
        }
        ShowSlideshowPreview(card);
    }

    private async Task<bool> TryShowVideoPreviewAsync(SteamGameCard card, string url)
    {
        if (_hoverPreview is null) return false;

        try
        {
            if (!_hoverPreviewReady)
            {
                await _hoverPreview.EnsureCoreWebView2Async(null);
                _hoverPreviewReady = true;
            }
        }
        catch
        {
            _hoverInitFailed = true;
            return false;
        }

        if (IsDisposed || _hoverCard != card || _hoverPreview.CoreWebView2 is null) return false;

        PositionHoverControl(_hoverPreview, card);

        var tcs = new TaskCompletionSource<bool>();
        void OnNavCompleted(object? s, Microsoft.Web.WebView2.Core.CoreWebView2NavigationCompletedEventArgs e)
        {
            if (!e.IsSuccess) tcs.TrySetResult(false);
        }
        void OnMessage(object? s, Microsoft.Web.WebView2.Core.CoreWebView2WebMessageReceivedEventArgs e)
        {
            var msg = e.WebMessageAsJson?.Trim('"');
            if (msg == "ready") tcs.TrySetResult(true);
            else if (msg == "error") tcs.TrySetResult(false);
        }

        _hoverPreview.CoreWebView2.NavigationCompleted += OnNavCompleted;
        _hoverPreview.CoreWebView2.WebMessageReceived += OnMessage;
        try
        {
            _hoverUrl = url;
            _hoverPreview.NavigateToString(TrailerForm.BuildHoverHtml(url));
            var finished = await Task.WhenAny(tcs.Task, Task.Delay(6000));
            if (IsDisposed || _hoverCard != card) return false;
            var ok = finished == tcs.Task && tcs.Task.Result;
            if (!ok) _hoverPreview.Visible = false;
            return ok;
        }
        catch
        {
            if (!IsDisposed && _hoverCard == card) _hoverPreview.Visible = false;
            return false;
        }
        finally
        {
            _hoverPreview.CoreWebView2.NavigationCompleted -= OnNavCompleted;
            _hoverPreview.CoreWebView2.WebMessageReceived -= OnMessage;
        }
    }

    private void PositionHoverControl(Control control, SteamGameCard card)
    {
        var screenTopLeft = card.CoverBox.PointToScreen(Point.Empty);
        control.Location = PointToClient(screenTopLeft);
        control.Size = card.CoverBox.Bounds.Size;
        control.BringToFront();
        control.Visible = true;
    }

    private void ShowHoverInfo(SteamGameCard card)
    {
        if (IsDisposed || card.IsDisposed) return;
        ShowHoverInfoAt(card.Game, new Rectangle(card.PointToScreen(Point.Empty), card.Size));
    }

    private void ShowHoverInfoAt(GameDto game, Rectangle screenRect)
    {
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

    private void ShowSlideshowPreview(SteamGameCard card)
    {
        if (_hoverSlideshow is null || IsDisposed) return;
        if (!LoadSlideImages(card)) return;

        _slideIndex = 0;
        _slideProgress = 0;
        PositionHoverControl(_hoverSlideshow, card);
        _slideTimer.Start();
    }

    private bool LoadSlideImages(SteamGameCard card)
    {
        foreach (var img in _slideImages) img.Dispose();
        _slideImages.Clear();

        var paths = ParseStringArray(card.Game.ScreenshotsJson);
        if (!string.IsNullOrWhiteSpace(card.Game.CoverImagePath))
            paths.Add(card.Game.CoverImagePath);

        foreach (var path in paths)
        {
            var resolved = SteamGameCard.ResolveImagePath(path);
            if (resolved is null) continue;
            try { _slideImages.Add(Image.FromFile(resolved)); } catch { /* ảnh lỗi thì bỏ qua */ }
        }

        return _slideImages.Count > 0;
    }

    private void HoverSlideshow_Paint(object? sender, PaintEventArgs e)
    {
        if (_hoverSlideshow is null || _slideImages.Count == 0) return;

        var img = _slideImages[_slideIndex % _slideImages.Count];
        var bounds = _hoverSlideshow.ClientRectangle;
        if (img.Width <= 0 || img.Height <= 0 || bounds.Width <= 0 || bounds.Height <= 0) return;

        var zoom = 1.0 + 0.08 * _slideProgress;
        var scale = Math.Max((double)bounds.Width / img.Width, (double)bounds.Height / img.Height) * zoom;
        var w = (int)(img.Width * scale);
        var h = (int)(img.Height * scale);
        var x = (bounds.Width - w) / 2;
        var y = (bounds.Height - h) / 2;
        e.Graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
        e.Graphics.DrawImage(img, x, y, w, h);
    }

    private void HideHoverPreview()
    {
        _hoverWatch.Stop();
        _hoverInfoTimer.Stop();
        _hoverInfo.Visible = false;
        _slideTimer.Stop();
        if (_hoverPreview is not null) _hoverPreview.Visible = false;
        if (_hoverSlideshow is not null) _hoverSlideshow.Visible = false;
        _hoverCard = null;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _cache?.Dispose();
            _debounce?.Dispose();
            _hoverHideTimer?.Dispose();
            _hoverWatch.Dispose();
            _hoverInfoTimer.Dispose();
            _hoverPreview?.Dispose();
            _slideTimer?.Dispose();
            foreach (var img in _slideImages) img.Dispose();
        }
        base.Dispose(disposing);
    }
}
