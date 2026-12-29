using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

public partial class StorefrontForm
{
    private void BuildScrollArea()
    {
        // T14 mục 1: chỉ giữ StatusStrip của MainForm.
        _statusStrip = new StatusStrip { Dock = DockStyle.Bottom, Visible = false };
        _lblCount = new ToolStripStatusLabel { Text = "0 game", Spring = true, TextAlign = ContentAlignment.MiddleLeft };
        _statusStrip.Items.Add(_lblCount);

        _pageScroll = new BufferedPanel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = FrostyTheme.Page };
        DarkScrollPanel.ApplyDarkScrollTheme(_pageScroll);
        // Nền đặc tránh để lại vệt hình khi cuộn nhanh.
        _pageContent = new BufferedPanel { Dock = DockStyle.Top, BackColor = FrostyTheme.Page };
        // Dock.Top xếp ngược thứ tự thêm: thêm từ mục dưới cùng (tab) lên mục trên cùng nằm cuối.
        _storeLinks = new StoreLinks(ScrollHomeTop, () => ActivateSubnavTab("genres")) { Dock = DockStyle.Top };
        _pageContent.Controls.Add(_storeLinks);
        _pageContent.Controls.Add(_budget);
        _pageContent.Controls.Add(_genres);
        _pageContent.Controls.Add(_tabsGames);
        _pageContent.Controls.Add(_railBecause);
        _pageContent.Controls.Add(_railRecommended);
        _pageContent.Controls.Add(_offersPanel);
        _pageContent.Controls.Add(_wishlistDeals);
        _pageContent.Controls.Add(_dotsPanel);
        _pageContent.Controls.Add(_heroPanel);
        _pageContent.Controls.Add(_campaign);
        _pageScroll.Controls.Add(_pageContent);
        _pageScroll.Resize += (s, e) => LayoutPageContent();
        // WinForms tự dịch nội dung. Gộp các nấc cuộn và chỉ vẽ lại phần đang thấy.
        _pageContent.LocationChanged += (_, _) => QueueScrollPaint();
        _pageScroll.Scroll += (_, _) => QueueScrollPaint();
        _pageScroll.MouseWheel += (_, _) => QueueScrollPaint();
        _scrollPaint.Tick += (_, _) =>
        {
            _scrollPaint.Stop();
            if (!Visible || _pageContent.IsDisposed) return;
            var view = new Rectangle(-_pageContent.Left, -_pageContent.Top,
                _pageScroll.ClientSize.Width, _pageScroll.ClientSize.Height);
            _pageContent.Invalidate(view, true);
        };
    }

    private static void PaintStoreFrame(object? sender, PaintEventArgs e)
    {
        if (sender is not Panel panel || panel.Width < 2 || panel.Height < 2) return;
        FrostyTheme.DrawVerticalGradient(e.Graphics, panel.ClientRectangle, FrostyTheme.Panel, FrostyTheme.StorePanelEnd);
        using var pen = new Pen(FrostyTheme.StoreEdge);
        e.Graphics.DrawRectangle(pen, 0, 0, panel.Width - 1, panel.Height - 1);
    }

    private int LayoutCampaign(int scrollWidth, int left, int width)
    {
        int Px(int value) => FrostyTheme.StorePixels(value, DeviceDpi);
        int y = 0;
        _posters.Visible = _campaignArt.Visible = _posters.GameCount == 3;
        if (_posters.GameCount == 3)
        {
            int posterWidth = _posters.PosterRowWidth(width);
            int bannerHeight = Math.Clamp(scrollWidth / 4, Px(300), Px(416));
            _campaignArt.SetBounds(0, 0, scrollWidth, bannerHeight);
            _posters.SetBounds(left + (width - posterWidth) / 2, bannerHeight - bannerHeight / 5,
                posterWidth, _posters.PreferredHeightForWidth(posterWidth));
            y = _posters.Bottom + Px(32);
        }

        _deepShelf.Visible = _deepGrid.GameCount == 3;
        if (_deepGrid.GameCount == 3)
        {
            var fonts = FrostyTheme.StoreText(DeviceDpi);
            int pad = Px(16), inner = width - 2 * pad;
            _deepTitle.Font = fonts.Price;
            _deepSubtitle.Font = fonts.Body;
            _allDeepDeals.Font = fonts.SmallBold;
            _allDeepDeals.SetBounds(width - pad - Px(100), pad, Px(100), Px(26));
            _deepTitle.SetBounds(pad, pad, inner - _allDeepDeals.Width - pad, Px(26));
            _deepSubtitle.SetBounds(pad, _deepTitle.Bottom, inner, Px(24));
            _deepGrid.SetBounds(pad, _deepSubtitle.Bottom + Px(14), inner, _deepGrid.PreferredHeightForWidth(inner));
            _deepShelf.SetBounds(left, Math.Max(pad, y), width, _deepGrid.Bottom + Px(24));
            y = _deepShelf.Bottom + Px(28);
        }
        return y;
    }

    private int LayoutOffers(int left, int width)
    {
        if (_dealsGrid.GameCount == 0) return _offersPanel.Height = 0;
        int Px(int value) => FrostyTheme.StorePixels(value, DeviceDpi);
        var fonts = FrostyTheme.StoreText(DeviceDpi);
        _offersHeading.Font = fonts.Price;
        _exploreDeals.Font = fonts.SmallBold;
        int gridW = width;
        int gridH = _dealsGrid.PreferredHeightForWidth(gridW);
        int gridY = Px(60);
        int height = gridY + gridH + Px(16);
        _offersPanel.Height = height;
        _offersInner.SetBounds(left, 0, width, height);
        _offersHeader.Padding = new Padding(0, 0, 0, Px(9));
        _exploreDeals.Width = Math.Max(Px(156),
            TextRenderer.MeasureText(_exploreDeals.Text, _exploreDeals.Font, Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width + Px(16));
        _offersHeader.SetBounds(0, Px(15), gridW, Px(35));
        _dealsGrid.SetBounds(0, gridY, gridW, gridH);
        return height;
    }

    /// <summary>Chiều rộng vùng cuộn = chiều rộng nhìn thấy; chiều cao = hero + dots + ưu đãi (động theo bề rộng cột).</summary>
    private void LayoutPageContent()
    {
        if (_pageScroll is null || _pageContent is null || _offersPanel is null) return;
        if (_layingOut || _pageScroll.ClientSize.Width <= 0) return;
        _layingOut = true;
        _pageContent.SuspendLayout();
        int offersH;
        try
        {
            var scrollW = _pageScroll.ClientSize.Width;
            int left = FrostyTheme.StoreInset(ClientSize.Width, DeviceDpi);
            int width = Math.Max(LogicalToDeviceUnits(600), ClientSize.Width - 2 * left);
            int campaignHeight = LayoutCampaign(scrollW, left, width);
            _campaign.Height = campaignHeight;
            int genreHeight = _genres.Fit(left, width);
            int linkHeight = _storeLinks.Fit(left, width);
            _budget.Height = _budget.GameCount == 0 ? 0 : _budget.PreferredHeightForWidth(scrollW);
            _wishlistDeals.Height = _wishlistDeals.GameCount == 0 ? 0 : _wishlistDeals.PreferredHeightForWidth(scrollW);
            LayoutHero(left, width);
            offersH = LayoutOffers(left, width);

            // Đợt B: chiều cao rail Gợi ý / Bạn đã chơi / cụm tab theo bề rộng cột hiện tại.
            var recoH = _railRecommended is not null && _railRecommended.GameCount > 0
                ? _railRecommended.PreferredHeightForWidth(scrollW) : 0;
            var becauseH = _railBecause is not null && _railBecause.GameCount > 0 && _railBecause.Visible
                ? _railBecause.PreferredHeightForWidth(scrollW) : 0;
            var tabsH = _tabsGames?.ContentHeight ?? 0;
            if (_railRecommended is not null) _railRecommended.Height = recoH;
            if (_railBecause is not null) _railBecause.Height = becauseH;
            if (_tabsGames is not null) _tabsGames.Height = tabsH;

            _pageContent.Height = campaignHeight + _heroPanel.Height + _dotsPanel.Height + offersH
                + recoH + becauseH + tabsH + genreHeight + _budget.Height + _wishlistDeals.Height + linkHeight;
        }
        finally
        {
            _pageContent.ResumeLayout(true);
            _layingOut = false;
        }

    }

    private void MakeScrollBackgroundsSolid()
    {
        if (_pageScroll is null) return;
        var stack = new Stack<Control>();
        stack.Push(_pageScroll);
        while (stack.Count > 0)
        {
            var c = stack.Pop();
            if (c.Tag is FrostyTheme.StoreStyled) continue;
            if (c.BackColor == Color.Transparent)
                c.BackColor = FrostyTheme.Page;
            foreach (Control child in c.Controls) stack.Push(child);
        }
    }

    private void QueueScrollPaint()
    {
        if (Disposing || IsDisposed || !_pageScroll.IsHandleCreated) return;
        if (_hoverCellGame is not null || _hoverInfo.Visible) HideHoverPreview();
        if (!_scrollPaint.Enabled) _scrollPaint.Start();
    }
}
