using System.Drawing.Drawing2D;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;
using static Pipe_Hub.UI.Controls.StorePromotion;

namespace Pipe_Hub.UI.Forms.Player;

public partial class StorefrontForm
{
    private Dictionary<int, int> _reviewRanks = [];
    private readonly Dictionary<int, (int Positive, int Total)> _heroReviews = [];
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

    private void SetFeatured(int index)
    {
        EndHover(_heroArt);
        int count = _featuredGames.Count;
        _featuredIndex = count == 0 ? 0 : ((index % count) + count) % count;
        _heroGame = count == 0 ? null : _featuredGames[_featuredIndex];
        _btnHero.Enabled = _heroGame != null;
        _btnPrevHero.Enabled = _btnNextHero.Enabled = count > 1;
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

    private void UpdateHero()
    {
        _badgeHeroReviews.Visible = false;
        _heroShots.Clear();
        if (_heroGame is null)
        {
            SetImage(_heroArt, null);
            foreach (var thumb in _thumbBoxes) SetImage(thumb, null);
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
        _ = LoadHeroBadgeAsync(_heroGame);
        var heroGenres = string.Join(", ", _heroGame.GenreNames.Take(3));
        var heroPublisher = FrostyTheme.DisplayPublisher(_heroGame.PublisherName, null);
        _lblHeroMeta.Text = string.IsNullOrEmpty(heroPublisher)
            ? heroGenres
            : heroGenres.Length == 0 ? heroPublisher : $"{heroPublisher} · {heroGenres}";

        int rank = _reviewRanks.GetValueOrDefault(_heroGame.Id);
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
        var shots = GameMetadata.ReadStrings(_heroGame.ScreenshotsJson);
        _heroShots.AddRange(shots);
        ShowHeroCover();
        for (var i = 0; i < _thumbBoxes.Length; i++)
        {
            SetImage(_thumbBoxes[i], i < shots.Count ? shots[i] : _heroGame.CoverImagePath);
        }
    }

    private async Task LoadHeroBadgeAsync(GameDto game)
    {
        bool hasRatio = SteamMeta.TryGetPositiveRatio(game.FrostyKey, out var ratio);
        if (hasRatio && game.SteamReviewCount > 0)
        {
            _badgeHeroReviews.SetReviews(0, 0, game.SteamReviewCount, ratio);
            return;
        }

        int version = _loadVersion;
        try
        {
            if (!_heroReviews.TryGetValue(game.Id, out var counts))
            {
                var reviews = await _reviewService.GetByGameAsync(game.Id);
                if (IsDisposed || version != _loadVersion) return;
                counts = (reviews.Count(r => r.IsRecommended == true), reviews.Count);
                _heroReviews[game.Id] = counts;
            }
            if (_heroGame?.Id != game.Id) return;
            _badgeHeroReviews.SetReviews(counts.Positive, counts.Total,
                game.SteamReviewCount > 0 ? game.SteamReviewCount : null,
                hasRatio ? ratio : null);
        }
        catch (Exception ex)
        {
            Serilog.Log.Warning(ex, "Không tải được đánh giá game {GameId}", game.Id);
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

    private void SetImage(PictureBox target, string? path)
    {
        var previous = target.Image;
        target.Image = null;
        previous?.Dispose();
        // Cả đường dẫn trống cũng cần hủy kết quả của lần tải trước.
        _ = _cache.LoadIntoAsync(target, path);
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
}
