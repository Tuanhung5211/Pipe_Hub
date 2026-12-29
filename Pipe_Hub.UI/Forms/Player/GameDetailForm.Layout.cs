using System.Drawing.Drawing2D;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

public partial class GameDetailForm
{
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

        BuildGallery();
        BuildGameSummary();
        BuildGameActions();
        BuildDescription();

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

    private void BuildGallery()
    {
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
    }

    private void BuildGameSummary()
    {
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
    }

    private void BuildGameActions()
    {
        _actions = new BufferedPanel { BackColor = FrostyTheme.PanelSoft };
        _btnWishlist = new FrostyButton(secondary: true) { Text = "♡ Yêu thích", Font = Fonts.Body };
        _btnAiCheck = new FrostyButton(secondary: true) { Text = "Kiểm tra cấu hình AI", Font = Fonts.Body };
        _btnTrailer = new FrostyButton(secondary: true) { Text = "▶ Xem trailer", Font = Fonts.Body };
        _btnWishlist.Click += BtnWishlist_Click;
        _btnAiCheck.Click += BtnAiCheck_Click;
        _btnTrailer.Click += BtnTrailer_Click;
        _actions.Controls.AddRange([_btnWishlist, _btnAiCheck, _btnTrailer]);
        BuildBuyPanel();
    }

    private void BuildDescription()
    {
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
}
