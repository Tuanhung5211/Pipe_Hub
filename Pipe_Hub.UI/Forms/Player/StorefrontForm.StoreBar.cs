using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

public partial class StorefrontForm
{
    private Button StoreButton(string text, Color background, Color foreground)
    {
        var button = new Button
        {
            Text = text, UseMnemonic = false, FlatStyle = FlatStyle.Flat,
            BackColor = background, ForeColor = foreground, Font = FrostyTheme.StoreText(DeviceDpi).SmallBold,
            Cursor = Cursors.Hand, Margin = Padding.Empty
        };
        button.FlatAppearance.BorderSize = 0;
        return button;
    }

    private Panel BuildStoreBar()
    {
        var bar = new BufferedPanel
        {
            Dock = DockStyle.Top, Height = 36, Tag = FrostyTheme.StoreStyled,
            BackColor = FrostyTheme.StoreBar
        };
        bar.Paint += (_, e) =>
        {
            FrostyTheme.DrawVerticalGradient(e.Graphics, bar.ClientRectangle, FrostyTheme.StoreBar, FrostyTheme.StoreBarEnd);
            using var edge = new Pen(FrostyTheme.StoreDivider);
            e.Graphics.DrawLine(edge, 0, bar.Height - 1, bar.Width, bar.Height - 1);
        };
        var tabs = new FlowLayoutPanel
        {
            Dock = DockStyle.Left, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Color.Transparent, WrapContents = false
        };
        foreach (var (mode, label) in new[]
        {
            ("all", "Cửa hàng"), ("genres", "Danh mục"), ("sale", "Ưu đãi đặc biệt"),
            ("bestselling", "Bán chạy nhất"), ("topcharts", "Top Charts")
        })
        {
            var button = StoreButton(label, Color.Transparent, FrostyTheme.StoreNavText);
            button.Font = FrostyTheme.StoreText(DeviceDpi).Nav;
            button.Tag = mode;
            button.FlatAppearance.MouseOverBackColor = FrostyTheme.StoreWishlist;
            button.Click += (_, _) => ActivateSubnavTab(mode);
            tabs.Controls.Add(button);
            _storefrontTabs.Add((mode, button));
        }
        SetSubnavActive("all");

        var search = new BufferedPanel { Dock = DockStyle.Fill, BackColor = FrostyTheme.StoreSearch };
        _txtSearch = new TextBox
        {
            AccessibleName = "Tìm trong cửa hàng", BorderStyle = BorderStyle.None,
            BackColor = FrostyTheme.StoreSearch, ForeColor = FrostyTheme.StoreWhite,
            Font = FrostyTheme.BodyFont, Dock = DockStyle.Fill
        };
        var clear = StoreButton("×", FrostyTheme.StoreSearch, FrostyTheme.Text);
        clear.AccessibleName = "Xóa từ khóa";
        clear.Dock = DockStyle.Right;
        clear.Visible = false;
        clear.Click += (_, _) => { _txtSearch.Clear(); _txtSearch.Focus(); };
        var go = StoreButton("\uE721", FrostyTheme.StoreAction, FrostyTheme.StorePrice);
        go.Font = FrostyTheme.StoreText(DeviceDpi).Glyph;
        go.AccessibleName = "Tìm kiếm";
        go.Dock = DockStyle.Right;
        go.Click += (_, _) => OpenSearchWithKeyword(_txtSearch.Text.Trim());
        // Giữ gợi ý khi ô tìm đang có focus, chừa chỗ cho con trỏ nhập liệu.
        var hint = StoreLabel("Tìm trong cửa hàng", FrostyTheme.BodyFont, FrostyTheme.TextMuted);
        hint.BackColor = FrostyTheme.StoreSearch;
        hint.Cursor = Cursors.IBeam;
        hint.Click += (_, _) => _txtSearch.Focus();
        _txtSearch.TextChanged += (_, _) =>
        {
            clear.Visible = _txtSearch.TextLength > 0;
            hint.Visible = _txtSearch.TextLength == 0;
            _suggestions.Visible = false;
            _suggestionIndex = -1;
            _debounce.Debounce(() => { if (!IsDisposed && _txtSearch.Focused && !_suggestions.Visible) UpdateSuggestions(); });
        };
        var textHost = new Panel { Dock = DockStyle.Fill, BackColor = FrostyTheme.StoreSearch };
        textHost.Controls.AddRange([hint, _txtSearch]);
        search.Controls.AddRange([textHost, clear, go]);
        _btnWishlistNav = new StoreCountButton("Yêu thích", "\uE735", FrostyTheme.StoreWishlist);
        _btnCartNav = new StoreCountButton("Giỏ hàng", "\uE7BF", FrostyTheme.StoreCart);
        _btnWishlistNav.Click += (_, _) => OpenWishlistFromHome();
        _btnCartNav.Click += (_, _) => OpenCartFromHome();
        var counts = new FlowLayoutPanel
        {
            Dock = DockStyle.Right, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Color.Transparent, WrapContents = false
        };
        counts.Controls.AddRange([_btnWishlistNav, _btnCartNav]);
        bar.Controls.AddRange([search, tabs, counts]);

        void FitBar()
        {
            int Px(int value) => FrostyTheme.StorePixels(value, DeviceDpi);
            var fonts = FrostyTheme.StoreText(DeviceDpi);
            _btnWishlistNav.Font = _btnCartNav.Font = clear.Font = fonts.SmallBold;
            go.Font = fonts.Glyph;
            bar.Height = Px(36);
            var inset = FrostyTheme.StoreInset(bar.Width, DeviceDpi);
            bool compact = bar.Width - 2 * inset < Px(980);
            bar.Padding = new Padding(inset, Px(4), inset, Px(4));
            int height = Math.Max(Px(26), bar.Height - bar.Padding.Vertical);
            foreach (var (_, button) in _storefrontTabs)
            {
                if (button.Tag is "sale") button.Text = compact ? "Ưu đãi" : "Ưu đãi đặc biệt";
                if (button.Tag is "bestselling") button.Text = compact ? "Bán chạy" : "Bán chạy nhất";
                button.Font = compact ? fonts.SmallBold : fonts.Nav;
                button.Size = new Size(TextRenderer.MeasureText(button.Text, button.Font).Width + Px(compact ? 6 : 13), height);
                button.Margin = new Padding(0, 0, Px(compact ? 2 : 8), 0);
            }
            _btnWishlistNav.Size = _btnCartNav.Size = new Size(Px(compact ? 106 : 108), height);
            _btnWishlistNav.Margin = _btnCartNav.Margin = new Padding(Px(compact ? 5 : 10), 0, 0, 0);
            go.Width = Px(32);
            clear.Width = Px(24);
            search.Padding = new Padding(Px(6), 0, 0, 0);
        }
        void CenterSearch()
        {
            int offset = LogicalToDeviceUnits(5);
            textHost.Padding = new Padding(0, Math.Max(0, (textHost.Height - _txtSearch.Height) / 2), 0, 0);
            hint.SetBounds(offset, 0, Math.Max(0, textHost.Width - offset), textHost.Height);
        }
        textHost.SizeChanged += (_, _) => CenterSearch();
        _txtSearch.FontChanged += (_, _) => CenterSearch();
        CenterSearch();
        bar.SizeChanged += (_, _) => FitBar();
        bar.DpiChangedAfterParent += (_, _) => FitBar();
        FitBar();
        return bar;
    }

    private void ConfigureSuggestions()
    {
        _txtSearch.PreviewKeyDown += (_, e) =>
        {
            if (e.KeyCode is Keys.Down or Keys.Up) e.IsInputKey = true;
        };
        _txtSearch.KeyDown += SearchKeyDown;
        _txtSearch.Leave += (_, _) =>
        {
            if (IsHandleCreated && !Disposing)
                BeginInvoke(() =>
                {
                    if (!IsDisposed && !_suggestions.ContainsFocus && !_txtSearch.Focused) _suggestions.Visible = false;
                });
        };
        _suggestions.Leave += (_, _) => _suggestions.Visible = false;
        _txtSearch.Click += (_, _) => UpdateSuggestions();
        SizeChanged += (_, _) => _suggestions.Visible = false;
        Controls.Add(_suggestions);
    }

    private void OpenSearchWithKeyword(string keyword)
    {
        _suggestions.Visible = false;
        Shell?.OpenSearchPage(keyword);
    }

    private void SearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode is not (Keys.Enter or Keys.Escape or Keys.Up or Keys.Down)) return;
        e.SuppressKeyPress = true;
        if (e.KeyCode == Keys.Escape)
        {
            _debounce.Cancel();
            _suggestions.Visible = false;
            _suggestionIndex = -1;
            return;
        }
        if (!_suggestions.Visible && e.KeyCode is Keys.Up or Keys.Down) UpdateSuggestions();
        var rows = _suggestions.Controls.OfType<SearchResultRow>().ToList();
        if (e.KeyCode == Keys.Enter)
        {
            if (_suggestions.Visible && _suggestionIndex >= 0 && _suggestionIndex < rows.Count)
                OpenSuggestion(rows[_suggestionIndex].Game.Id);
            else OpenSearchWithKeyword(_txtSearch.Text.Trim());
            return;
        }
        _suggestionIndex = Math.Clamp(_suggestionIndex + (e.KeyCode == Keys.Down ? 1 : -1), -1, rows.Count - 1);
        for (int i = 0; i < rows.Count; i++) rows[i].SetSelected(i == _suggestionIndex);
    }

    // FINAL mục B2: 4 tab thanh phụ đều có tác dụng thật —
    // Cửa hàng: cuộn về đầu trang; Ưu đãi đặc biệt: cuộn tới mục Ưu đãi;
    // Bán chạy nhất / Top Charts: mở trang Khám phá với chế độ sắp xếp tương ứng.
    private void ActivateSubnavTab(string mode)
    {
        SetSubnavActive(mode);
        switch (mode)
        {
            case "genres":
                _pageScroll.AutoScrollPosition = new Point(0, _genres.Top);
                QueueScrollPaint();
                break;
            case "sale":
                ScrollToOffers();
                break;
            case "bestselling":
                OpenExploreFromHome(null, null, "bestselling");
                break;
            case "topcharts":
                OpenExploreFromHome(null, null, "topcharts");
                break;
            default:
                ScrollHomeTop();
                break;
        }
    }

    private void SetSubnavActive(string mode)
    {
        _activeSubnav = mode;
        foreach (var (tabMode, btn) in _storefrontTabs)
        {
            var active = string.Equals(tabMode, mode, StringComparison.OrdinalIgnoreCase);
            btn.BackColor = active ? FrostyTheme.StoreTab : Color.Transparent;
            btn.ForeColor = active ? FrostyTheme.StoreWhite : FrostyTheme.StoreNavText;
            btn.FlatAppearance.BorderColor = active ? FrostyTheme.Accent : FrostyTheme.Border;
            // T13 mục 1/6: font giữ nguyên mọi tab — chỉ đổi màu nền/chữ tab đang chọn.
        }
    }

    private void ScrollHomeTop()
    {
        if (_pageScroll is null || _pageScroll.IsDisposed) return;
        _pageScroll.AutoScrollPosition = Point.Empty;
        QueueScrollPaint();
    }

    private void ScrollToOffers()
    {
        if (_pageScroll is null || _pageContent is null || _offersInner is null) return;
        var targetY = _dealsGrid.GameCount == 0 ? _campaign.Top : _offersPanel.Top + _offersInner.Top;
        var max = Math.Max(0, _pageContent.Height - _pageScroll.ClientSize.Height);
        _pageScroll.AutoScrollPosition = new Point(0, Math.Clamp(targetY, 0, max));
        QueueScrollPaint();
    }

    private Main.MainForm? Shell => TopLevelControl as Main.MainForm;

    private void OpenExploreFromHome(string? keyword, string? genre, string? mode) =>
        Shell?.OpenExplorePage(keyword, genre, mode);

    private void OpenWishlistFromHome() => Shell?.OpenWishlistPage();
    private void OpenCartFromHome() => Shell?.OpenCartPage();

    private int _cartCountVersion;

    private async Task LoadCartCountAsync()
    {
        int version = ++_cartCountVersion;
        try
        {
            var cart = await _cartService.GetAsync();
            if (IsDisposed || version != _cartCountVersion) return;
            _btnCartNav.SetCount(cart.Count);
        }
        catch (Exception ex) { Serilog.Log.Warning(ex, "Không đọc được số game trong giỏ"); }
    }

    private void OpenSuggestion(int id)
    {
        if (TopLevelControl is Main.MainForm main)
            main.OpenSuggestion(id, new SearchView(_txtSearch.Text.Trim(), SelectedId: id));
        else OpenDetail(id);
    }

    private void UpdateSuggestions()
    {
        _suggestionIndex = -1;
        _suggestions.Visible = false;
        string term = _txtSearch.Text.Trim();
        if (_searchIndex == null || term.Length == 0) return;
        var matches = _searchIndex.Find(new SearchView(term));
        int Px(int n) => FrostyTheme.StorePixels(n, DeviceDpi);
        var location = PointToClient(_txtSearch.PointToScreen(new Point(0, _txtSearch.Height)));
        int width = Math.Min(ClientSize.Width - Px(16), Math.Max(Px(410), _txtSearch.Width));
        int left = Math.Max(Px(8), Math.Min(location.X, ClientSize.Width - width - Px(8)));
        int top = location.Y + Px(6), rowH = Px(50);
        int limit = Math.Clamp((ClientSize.Height - top - Px(48)) / rowH, 0, 6);
        int y = Px(4);
        _suggestions.SuspendLayout();
        try
        {
            while (_suggestions.Controls.Count > 0) _suggestions.Controls[0].Dispose();
            foreach (var game in matches.Take(limit))
            {
                var row = new SearchResultRow(game, _cache, compact: true);
                row.SetBounds(Px(4), y, width - Px(8), rowH - Px(2));
                row.Click += (_, _) => OpenSuggestion(game.Id);
                _suggestions.Controls.Add(row);
                y += rowH;
            }
            var all = StoreButton(matches.Count == 0 ? "Không có kết quả  ·  Tìm kiếm nâng cao  ›"
                : $"Xem tất cả {matches.Count} kết quả  ›", FrostyTheme.StoreTab, FrostyTheme.StoreWhite);
            all.SetBounds(Px(4), y, width - Px(8), Px(34));
            all.Click += (_, _) => OpenSearchWithKeyword(term);
            _suggestions.Controls.Add(all);
            _suggestions.SetBounds(left, top, width, all.Bottom + Px(4));
        }
        finally { _suggestions.ResumeLayout(); }
        HideHoverPreview();
        _suggestions.BringToFront();
        _suggestions.Visible = true;
    }
}
