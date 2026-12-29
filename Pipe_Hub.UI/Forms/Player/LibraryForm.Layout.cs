using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

public partial class LibraryForm
{
    private Panel BuildToolbar()
    {
        var bar = new TableLayoutPanel
        {
            Dock = DockStyle.Top, Height = 48, Padding = new Padding(8, 5, 8, 5),
            RowCount = 1, ColumnCount = 5, BackColor = FrostyTheme.PanelSoft
        };
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 148));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 174));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 138));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 114));

        StorePicker Picker(string label, params string[] choices)
        {
            var picker = new StorePicker(label)
            {
                Dock = DockStyle.Fill, Tag = FrostyTheme.StoreStyled, Font = FrostyTheme.BodyFont
            };
            picker.SetItems(choices);
            picker.Changed += () => { _selected = null; ApplyFilter(); };
            return picker;
        }

        _filter = Picker("Lọc thư viện", "Tất cả game", "Đã chơi", "Chưa chơi");
        _sort = Picker("Sắp xếp theo", "Tên A – Z", "Chơi gần đây", "Thời gian chơi", "Mới mua");
        var refresh = new FrostyButton { Text = "Làm mới", Dock = DockStyle.Fill };
        refresh.Click += async (_, _) => await OnRefreshClickedAsync();
        _resume.Click += async (_, _) =>
        {
            if (_allLibrary.FirstOrDefault(g => g.GameId == _session.GameId) is not { } current) return;
            _txtSearch.Clear();
            _filter.SelectIndex(0);
            ApplyFilter();
            await SelectGameAsync(current);
        };
        bar.Controls.Add(_filter, 0, 0);
        bar.Controls.Add(_sort, 1, 0);
        bar.Controls.Add(_lblStatus, 2, 0);
        bar.Controls.Add(_resume, 3, 0);
        bar.Controls.Add(refresh, 4, 0);
        return bar;
    }

    // ===== Cột trái: tìm kiếm + nút Trang chủ + danh sách game =====
    private Panel BuildLeftColumn()
    {
        var left = new Panel
        {
            Dock = DockStyle.Left,
            Width = 250, Tag = FrostyTheme.StoreStyled,
            BackColor = FrostyTheme.DetailBackdrop,
            Padding = new Padding(10)
        };

        _txtSearch = new TextBox
        {
            Dock = DockStyle.Top,
            PlaceholderText = "Tìm trong thư viện…",
            BackColor = FrostyTheme.StoreSearch, ForeColor = FrostyTheme.Text,
            BorderStyle = BorderStyle.None, Font = FrostyTheme.BodyFont,
            Height = 28
        };
        _txtSearch.TextChanged += (s, e) =>
            _searchDebounce.Debounce(() =>
            {
                if (IsDisposed) return;
                _selected = null;
                ApplyFilter();
            });

        _homeButton = new FrostyButton { Text = "Trang chủ", Dock = DockStyle.Top, Height = 32, Margin = new Padding(0, 8, 0, 0) };
        _homeButton.Click += (_, _) =>
        {
            _txtSearch.Clear();
            _filter.SelectIndex(0);
            _selected = null;
            ApplyFilter();
        };
        var searchBox = new Panel { Dock = DockStyle.Top, Height = 46, Padding = new Padding(10, 10, 10, 6),
            BackColor = FrostyTheme.StoreSearch };
        searchBox.Controls.Add(_txtSearch);

        _groupHeader = new Label
        {
            Dock = DockStyle.Top,
            Height = 40,
            Margin = new Padding(0, 8, 0, 0),
            Text = "GAME CỦA BẠN",
            Font = FrostyTheme.StoreText(DeviceDpi).SmallBold,
            ForeColor = FrostyTheme.TextMuted,
            BackColor = FrostyTheme.PanelSoft,
            TextAlign = ContentAlignment.MiddleLeft
        };

        _leftList = new DarkScrollPanel { Dock = DockStyle.Fill, BackColor = FrostyTheme.PanelSoft, Padding = new Padding(0, 6, 4, 0) };

        // Dock.Top xếp ngược thứ tự thêm: thêm từ dưới lên trên.
        left.Controls.Add(_leftList);
        left.Controls.Add(_groupHeader);
        left.Controls.Add(searchBox);
        left.Controls.Add(_homeButton);
        return left;
    }

    // ===== Vùng phải: cuộn chứa trang chủ / trang game / trạng thái trống =====
    private void BuildRightArea()
    {
        _rightScroll = new DarkScrollPanel { Dock = DockStyle.Fill, BackColor = FrostyTheme.Page };
        _rightScroll.Resize += (s, e) => LayoutRight();
        _rightScroll.Tag = FrostyTheme.StoreStyled;
        _rightScroll.BackColor = FrostyTheme.Panel;

        BuildHomePanel();
        BuildGamePanel();
        BuildEmptyPanel();

        // Chỉ một trong ba khối hiển thị tại một thời điểm (ẩn thì docking bỏ qua).
        _rightScroll.Content.Controls.Add(_gamePanel);
        _rightScroll.Content.Controls.Add(_homePanel);
        _rightScroll.Content.Controls.Add(_emptyPanel);
    }

    private void BuildHomePanel()
    {
        _homePanel = new BufferedPanel
        {
            Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = FrostyTheme.Panel, Padding = new Padding(20, 4, 20, 18)
        };
        _suggFlow = new BufferedFlowLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = FrostyTheme.Panel
        };
        _recentFlow = new BufferedFlowLayoutPanel { Dock = DockStyle.Top, WrapContents = false };
        _gridFlow = new BufferedFlowLayoutPanel { Dock = DockStyle.Top };
        _gridFlow.BackColor = _recentFlow.BackColor = FrostyTheme.Panel;
        _gridFlow.SizeChanged += (_, _) => ArrangeShelves();
        _recentFlow.SizeChanged += (_, _) => ArrangeShelves();
        _lblRecentHeader = SectionHeader("Chơi gần đây");
        _lblAllHeader = SectionHeader("Tất cả trò chơi");
        _lblSuggHeader = SectionHeader("Gợi ý cho bạn");
        _homePanel.Controls.AddRange([_suggFlow, _lblSuggHeader, _gridFlow, _lblAllHeader, _recentFlow, _lblRecentHeader]);
    }

    private bool _sizingShelves;
    private void ArrangeShelves()
    {
        if (_sizingShelves || _gridFlow == null || _recentFlow == null) return;
        _sizingShelves = true;
        try
        {
            int gap = Px(14);
            foreach (var flow in new[] { _recentFlow, _gridFlow })
            {
                int n = flow.Controls.Count, width = flow.ClientSize.Width;
                if (width < Px(300) || n == 0) continue;
                bool recent = flow == _recentFlow;
                int columns = recent ? n : Math.Clamp((width + gap) / (Px(140) + gap), 1, 8);
                if (!recent && n < columns && n >= 4) columns = n;
                int space = width - (columns - 1) * gap;
                int cardWidth = recent ? Math.Min(Px(196), space / (n + 2)) : Math.Min(Px(212), space / columns);
                int height = recent ? Math.Max(Px(220), cardWidth * 3 / 2 + Px(55)) : cardWidth * 3 / 2 + Px(34);
                flow.SuspendLayout();
                for (int i = 0; i < n; i++)
                {
                    var card = flow.Controls[i];
                    int w = recent && i == 0 ? Math.Min(Px(980), space - cardWidth * (n - 1)) : cardWidth;
                    card.Margin = new Padding(0, 0, i % columns == columns - 1 ? 0 : gap, gap);
                    card.Size = new Size(w, height);
                }
                flow.Height = ((n + columns - 1) / columns) * (height + gap);
                flow.ResumeLayout(true);
            }
        }
        finally { _sizingShelves = false; }
    }

    private Label SectionHeader(string text) => new()
    {
        Dock = DockStyle.Top,
        Height = Px(48),
        Margin = new Padding(0, 10, 0, 2),
        Text = text,
        Font = FrostyTheme.StoreText(DeviceDpi).Price,
        ForeColor = FrostyTheme.StoreWhite,
        BackColor = Color.Transparent,
        Tag = "frosty-transparent",
        TextAlign = ContentAlignment.MiddleLeft
    };

    private void BuildEmptyPanel()
    {
        _emptyPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 420,
            BackColor = FrostyTheme.Page,
            Visible = false
        };
        var flow = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            BackColor = Color.Transparent
        };
        var lbl = new Label
        {
            Text = "Thư viện của bạn đang trống.\nHãy khám phá cửa hàng và mua game đầu tiên.",
            AutoSize = true,
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = FrostyTheme.TextMuted,
            Font = FrostyTheme.UiFont,
            Margin = new Padding(0, 0, 0, 12)
        };
        var btnStore = new FrostyButton(primary: true) { Text = "Về cửa hàng", Size = new Size(160, 34) };
        btnStore.Click += (s, e) => TryOpenStorefront();
        flow.Controls.Add(lbl);
        flow.Controls.Add(btnStore);
        _emptyPanel.Controls.Add(flow);
        _emptyPanel.Resize += (_, _) =>
        {
            flow.Location = new Point(
                Math.Max(0, (_emptyPanel.ClientSize.Width - flow.Width) / 2),
                Math.Max(0, (_emptyPanel.ClientSize.Height - flow.Height) / 2));
        };
    }

    private void TryOpenStorefront()
    {
        for (Control? c = this; c is not null; c = c.Parent)
        {
            if (c is Pipe_Hub.UI.Forms.Main.MainForm main)
            {
                main.OpenStorefrontPage();
                return;
            }
        }
        Close();
    }

    private void LayoutRight()
    {
        if (_rightScroll is null || _bannerBox is null) return;
        var w = Math.Max(320, _rightScroll.ClientSize.Width);
        _bannerBox.Height = Math.Clamp(w * 3 / 10, Px(185), Px(380));
        _homePanel.Width = w;
        _gamePanel.Width = w;
        _emptyPanel.Width = w;
        UpdateInfoHeight();
    }

    private void UpdateInfoHeight()
    {
        if (_lblInfo is null || _gamePanel is null) return;
        var width = Math.Max(120, _gamePanel.ClientSize.Width - _gamePanel.Padding.Horizontal);
        if (width <= 120 || string.IsNullOrEmpty(_lblInfo.Text))
        {
            _lblInfo.Height = 20;
            return;
        }
        var measured = TextRenderer.MeasureText(_lblInfo.Text, _lblInfo.Font, new Size(width, int.MaxValue),
            TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
        _lblInfo.Height = measured.Height + 4;
    }
}
