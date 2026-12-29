using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;
using static Pipe_Hub.UI.Controls.StorePromotion;

namespace Pipe_Hub.UI.Forms.Player;

public partial class ExploreForm
{
    private Panel BuildSearchBar()
    {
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
        return header;
    }

    private Panel BuildCardList()
    {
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
        return content;
    }

    private Panel BuildFilters()
    {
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
        return sidebar;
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
}
