using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;
using static Pipe_Hub.UI.Controls.StorePromotion;

namespace Pipe_Hub.UI.Forms.Player;

public partial class StorefrontForm
{
    private void BuildCampaign()
    {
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
    }

    private void BuildShelves()
    {
        _genres = new StoreGenreStrip(_cache) { Dock = DockStyle.Top };
        _genres.Selected += name => Shell?.OpenCategoryPage(new CategoryView(name));
        _budget = CreateRail("Dưới 200.000đ");
        _wishlistDeals = CreateRail("Đang giảm giá trong danh sách yêu thích của bạn");

        BuildHero();
        BuildOffersPanel();
        _railRecommended = CreateRail("Gợi ý dựa trên các game bạn chơi");
        _railBecause = CreateRail("");
        _railBecause.ShowTags = true;
        _railBecause.Visible = false;
    }

    private void BuildGameTabs()
    {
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
                await LoadCartCountAsync();
                if (!IsDisposed && Visible) OpenCartFromHome();
            });
        }
        finally { _addingPoster = false; }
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

    // Dùng chung một lần đọc Yêu thích cho số đếm, ưu đãi và gợi ý.
    private async Task BuildPersonalRailsAsync(int version)
    {
        try
        {
            var wishlist = await _wishlistService.GetMyWishlistAsync();
            if (IsDisposed || version != _loadVersion) return;
            _btnWishlistNav.SetCount(wishlist.Count);
            var wished = wishlist.Select(w => w.GameId).ToHashSet();
            var now = DateTime.UtcNow;
            _wishlistDeals.Bind(_games.Where(game => wished.Contains(game.Id) && IsSaleActive(game, now))
                .OrderByDescending(DiscountOf).ToList(), _cache);
            var library = await _libraryService.GetMyLibraryAsync();
            if (IsDisposed || version != _loadVersion) return;
            var interactedIds = new HashSet<int>(library.Select(l => l.GameId).Concat(wished));

            var preference = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var game in _games.Where(g => interactedIds.Contains(g.Id)))
            {
                var tags = game.GenreNames
                    .Concat(GameMetadata.ReadStrings(game.CapsuleTagsJson))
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
                    .Concat(GameMetadata.ReadStrings(g.CapsuleTagsJson))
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
        catch (Exception ex)
        {
            Serilog.Log.Warning(ex, "Không tải được gợi ý cá nhân trên trang chủ");
            if (!IsDisposed && version == _loadVersion) LayoutPageContent();
        }
    }
}
