using Microsoft.Extensions.DependencyInjection;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;
using static Pipe_Hub.UI.Controls.StorePromotion;

namespace Pipe_Hub.UI.Forms.Player;

internal sealed record ExploreView(string Keyword, string? Genre, int Price, bool SaleOnly,
    bool IncludeFree, int VisibleCards, int Scroll);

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
        _txtSearch.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter || TopLevelControl is not Main.MainForm main) return;
            e.SuppressKeyPress = true;
            _debounce.Cancel();
            main.OpenSearchPage(_txtSearch.Text.Trim());
        };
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
            Text = _mode == DeepSale ? StorePromotion.Heading : "Đang giảm giá",
            AutoSize = true,
            Margin = new Padding(0, 8, 0, 0),
            ForeColor = FrostyTheme.Text,
            BackColor = FrostyTheme.PanelSoft
        };
        _chkSaleOnly.CheckedChanged += (s, e) => BuildCards();
        if (_mode is "sale" or DeepSale) _chkSaleOnly.Checked = true;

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
        _includeFree.Visible = _mode is "hot" or "new";
        _includeFree.CheckedChanged += (_, _) => BuildCards();
        _sideFlow.Controls.Add(_includeFree);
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

        Controls.Add(_pageScroll);
        Paint += (s, e) => FrostyTheme.PaintPageGradient(this, e);

        _hoverWatch.Tick += (_, _) =>
        {
            if (!StillHovering()) HideHoverPreview();
        };
        _hoverInfoTimer.Tick += (_, _) =>
        {
            _hoverInfoTimer.Stop();
            if (!StillHovering() || _hoverCard is not { } card)
            {
                HideHoverPreview();
                return;
            }
            _hoverInfo.ShowBeside(card.Game, card.RectangleToScreen(card.ClientRectangle));
            _ = _trailer.PlayAsync(card.CoverBox, card.CoverBox.ClientRectangle, card.Game, () =>
            {
                if (_hoverCard == card && !card.IsDisposed) ShowSlideshowPreview(card);
            });
        };
        Controls.Add(_hoverInfo);
        _hoverInfo.Visible = false;

        _pageContent.LocationChanged += (_, _) => HideHoverPreview();
        VisibleChanged += (_, _) => { if (!Visible) HideHoverPreview(); };
        SizeChanged += (_, _) => HideHoverPreview();

        _hoverSlideshow = new PictureBox
        {
            Visible = false,
            BackColor = FrostyTheme.StorePrice,
            SizeMode = PictureBoxSizeMode.Normal
        };
        _hoverSlideshow.Paint += HoverSlideshow_Paint;
        _hoverSlideshow.Cursor = Cursors.Hand;
        _hoverSlideshow.Click += (_, _) => { if (_hoverCard is { } card) OpenDetail(card.Game.Id); };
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

    private static void CenterInColumn(Control inner, int availableWidth)
    {
        var colW = FrostyTheme.ContentColumnWidth(Math.Max(280, availableWidth));
        inner.Width = colW;
        inner.Left = Math.Max(0, (availableWidth - colW) / 2);
    }

    private void LayoutPageContent()
    {
        if (_pageScroll is null || _pageContent is null || _bodyPanel is null) return;
        _pageContent.Height = 52 + _bodyPanel.Height;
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
            var genres = _games.SelectMany(GetAllGenres)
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
            query = query.Where(g => GetAllGenres(g).Any(n => string.Equals(n, genre, StringComparison.OrdinalIgnoreCase)));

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
        _hoverCard = card;
        _hoverOrigin = card.RectangleToScreen(card.ClientRectangle).Location;
        _hoverWatch.Start();
        _hoverInfoTimer.Stop();
        _hoverInfoTimer.Start();
    }

    private bool StillHovering()
    {
        if (_hoverCard is not { IsDisposed: false, Visible: true } card ||
            TopLevelControl is not Form { ContainsFocus: true }) return false;
        var bounds = card.RectangleToScreen(card.ClientRectangle);
        return bounds.Location == _hoverOrigin && bounds.Contains(Cursor.Position) &&
            _pageScroll.RectangleToScreen(_pageScroll.ClientRectangle).Contains(Cursor.Position);
    }

    private void OnCardHoverEnded(object? sender, EventArgs e)
    {
        if (_hoverCard == sender && !StillHovering()) HideHoverPreview();
    }

    private void PositionHoverControl(Control control, SteamGameCard card)
    {
        var screenTopLeft = card.CoverBox.PointToScreen(Point.Empty);
        control.Location = PointToClient(screenTopLeft);
        control.Size = card.CoverBox.Bounds.Size;
        control.BringToFront();
        control.Visible = true;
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
        var scale = Math.Min(1.2, Math.Max((double)bounds.Width / img.Width, (double)bounds.Height / img.Height) * zoom);
        var w = (int)(img.Width * scale);
        var h = (int)(img.Height * scale);
        var x = (bounds.Width - w) / 2;
        var y = (bounds.Height - h) / 2;
        e.Graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
        e.Graphics.DrawImage(img, x, y, w, h);
    }

    private void HideHoverPreview()
    {
        if (_hoverCard is null) return;
        _hoverWatch.Stop();
        _hoverInfoTimer.Stop();
        _hoverInfo.Visible = false;
        _slideTimer.Stop();
        _trailer.Stop();
        if (_hoverSlideshow is not null) _hoverSlideshow.Visible = false;
        _hoverCard = null;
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
