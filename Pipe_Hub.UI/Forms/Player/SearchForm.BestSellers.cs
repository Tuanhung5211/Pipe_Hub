using System.Drawing.Drawing2D;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

public partial class SearchForm
{
    private readonly bool _bestSellers;
    private SellerCatalog? _catalog;
    private Panel _sellerHeading = null!, _sellerRail = null!;
    private DarkScrollPanel? _sellerBody;
    private BufferedPanel _sellerNav = null!;
    private CheckBox _hideOwned = null!, _hideWishlist = null!;
    private StorePicker _platform = null!, _players = null!;
    private TextBox _tagQuery = null!;
    private readonly HashSet<string> _include = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _exclude = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<(CheckBox Check, Button Minus)> _tags = [];
    private bool _syncingTags;

    private void StyleSellerHeading(Panel header, Button home)
    {
        _sellerHeading = header;
        _sellerNav = new BufferedPanel { Dock = DockStyle.Top, Height = Px(44),
            BackColor = FrostyTheme.StoreBar, Padding = new Padding(0, Px(6), 0, Px(6)) };
        var cart = ActionButton("Giỏ hàng", 96, DockStyle.Right, () => Shell?.OpenCartPage());
        cart.BackColor = FrostyTheme.StoreTab;
        var current = ActionButton("Bán chạy nhất", 135, DockStyle.Left, () =>
        {
            if (_sellerBody != null) _sellerBody.AutoScrollPosition = Point.Empty;
            _txtSearch.Focus();
        });
        current.ForeColor = FrostyTheme.Accent;
        var charts = ActionButton("Top Charts", 106, DockStyle.Left, () => Shell?.OpenExplorePage(null, null, "topcharts"));
        var sales = ActionButton("Ưu đãi đặc biệt", 132, DockStyle.Left, () => Shell?.OpenExplorePage(null, null, "sale"));
        foreach (var link in new[] { home, charts, sales }) link.BackColor = FrostyTheme.StoreBar;
        _sellerNav.Controls.AddRange([charts, current, sales, home, _btnModeList, _btnModeTable,
            ActionButton("Yêu thích", 96, DockStyle.Right, () => Shell?.OpenWishlistPage()), cart]);
        _sellerNav.Resize += (_, _) => charts.Visible = _sellerNav.Width >= Px(930);
        header.Padding = Padding.Empty;
        header.Paint += (_, e) =>
        {
            if (header.Width < 2 || header.Height < 2) return;
            using var glow = new LinearGradientBrush(header.ClientRectangle, FrostyTheme.Panel,
                FrostyTheme.Panel, LinearGradientMode.Horizontal)
            {
                InterpolationColors = new ColorBlend
                {
                    Colors = [FrostyTheme.Panel, FrostyTheme.SearchGlow, FrostyTheme.SearchGlow, FrostyTheme.Panel],
                    Positions = [0f, .32f, .7f, 1f]
                }
            };
            e.Graphics.FillRectangle(glow, header.ClientRectangle);
            var flags = TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis |
                TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter;
            int top = Math.Max(Px(6), (header.Height - Fonts.ChartTitle.Height - Fonts.ChartGame.Height - Px(12)) / 2);
            var title = new Rectangle(0, top, header.Width, Fonts.ChartTitle.Height + Px(3));
            TextRenderer.DrawText(e.Graphics, Text, Fonts.ChartTitle, title, FrostyTheme.StoreWhite, flags);
            var subtitle = _view.Keyword.Length > 0 ? $"Kết quả cho “{_view.Keyword}”" :
                _view.Sellers?.ChartOnly == true ? "Bảng xếp hạng cửa hàng" : "Tất cả sản phẩm";
            if (_view.Sellers is { } filters)
            {
                foreach (var tag in filters.Include) subtitle += "   ·   " + StoreCharts.DisplayTag(tag);
                foreach (var tag in filters.Exclude) subtitle += "   ·   − " + StoreCharts.DisplayTag(tag);
            }
            TextRenderer.DrawText(e.Graphics, subtitle, Fonts.ChartGame,
                new Rectangle(0, title.Bottom + Px(5), header.Width, Fonts.ChartGame.Height + Px(3)),
                FrostyTheme.TextMuted, flags);
        };
    }

    private void MountSellerPage()
    {
        _sellerBody = new DarkScrollPanel { Dock = DockStyle.Fill, BackColor = FrostyTheme.Panel };
        _column.Dock = DockStyle.Top;
        _list.AutoScroll = false;
        _sellerBody.Controls.Add(_column);
        _sellerBody.Scroll += (_, _) => StopPreview();
        _sellerBody.MouseWheel += (_, _) => StopPreview();
        Controls.AddRange([_info, _sellerBody, _sellerNav]);
        _sellerBody.ClientSizeChanged += (_, _) => FitSellerPage();
    }

    // Danh sách ảnh và bộ lọc cuộn cùng nhau. Chế độ bảng giữ thanh cuộn riêng.
    private void FitSellerPage()
    {
        if (_sellerBody == null || _sellerBody.IsDisposed || _sellerRail.Controls.Count == 0 || Disposing) return;
        _sellerRail.AutoScroll = _view.Table;
        int content = _view.Table ? 0 : _sellerHeading.Height + Math.Max(
            _sellerRail.Controls[0].Height, _rows.Count * RowStep + Px(148));
        _column.Height = Math.Max(_sellerBody.ClientSize.Height, content);
    }

    private void AddSellerFilters(Action<Control, int, int> place, Action<string> heading)
    {
        CheckBox Choice(string text) => new()
        {
            Text = text, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, AutoEllipsis = true,
            ForeColor = FrostyTheme.Text, BackColor = FrostyTheme.Panel, UseMnemonic = false, Font = Fonts.Body
        };
        heading("Tùy chọn cá nhân");
        _hideOwned = Choice("Ẩn game trong thư viện");
        _hideWishlist = Choice("Ẩn game đã yêu thích");
        foreach (var box in new[] { _hideOwned, _hideWishlist })
        {
            place(box, 31, 12);
            box.CheckedChanged += (_, _) => ApplySearch();
        }
        void Gap() => place(new Panel { BackColor = FrostyTheme.Panel }, 16, 0);
        Gap();
        heading("Thu hẹp theo nhãn");
        for (int i = 0; i < 5; i++)
        {
            var line = new BufferedPanel { BackColor = FrostyTheme.Panel };
            var check = Choice("");
            check.Dock = DockStyle.Fill;
            var minus = ActionButton("−", 28, DockStyle.Right, () =>
            {
                if (check.Tag is not string tag) return;
                _include.Remove(tag);
                if (!_exclude.Remove(tag)) _exclude.Add(tag);
                RefreshTagChoices();
                ApplySearch();
            });
            check.CheckedChanged += (_, _) =>
            {
                if (_syncingTags || check.Tag is not string tag) return;
                _exclude.Remove(tag);
                if (check.Checked) _include.Add(tag);
                else _include.Remove(tag);
                RefreshTagChoices();
                ApplySearch();
            };
            line.Controls.AddRange([check, minus]);
            place(line, 31, 12);
            _tags.Add((check, minus));
        }
        var input = new BufferedPanel { BackColor = FrostyTheme.SearchToolbar, Padding = new Padding(Px(7), Px(6), Px(7), 0) };
        _tagQuery = new TextBox
        {
            Dock = DockStyle.Fill, PlaceholderText = "Tìm thêm nhãn", BorderStyle = BorderStyle.None,
            BackColor = input.BackColor, ForeColor = FrostyTheme.Text, Font = Fonts.Body
        };
        _tagQuery.TextChanged += (_, _) => RefreshTagChoices();
        input.Controls.Add(_tagQuery);
        place(input, 34, 12);
        Gap();
        StorePicker AddPicker(string headingText, string[] choices, Func<string, string>? display = null)
        {
            heading(headingText);
            var picker = new StorePicker(headingText) { Font = Fonts.Nav };
            picker.SetItems(choices, display);
            picker.Changed += ApplySearch;
            place(picker, 32, 8);
            Gap();
            return picker;
        }
        _players = AddPicker("Số người chơi", ["Tất cả", "Singleplayer", "Multiplayer", "Co-op", "Online Co-Op"],
            t => t switch { "Singleplayer" => "Chơi đơn", "Multiplayer" => "Nhiều người chơi",
                "Co-op" => "Phối hợp", "Online Co-Op" => "Phối hợp trực tuyến", _ => t });
        _platform = AddPicker("Hệ điều hành", ["Tất cả", "PC", "Mac", "Linux"], t => t == "PC" ? "Windows" : t);
    }

    private void RefreshTagChoices()
    {
        if (_catalog == null) return;
        string query = StoreSearch.Normalize(_tagQuery.Text);
        var choices = _catalog.Popular.Where(x => query.Length == 0 ||
            StoreSearch.Normalize(x.Tag + " " + StoreCharts.DisplayTag(x.Tag)).Contains(query, StringComparison.Ordinal))
            .Take(_tags.Count).ToArray();
        _syncingTags = true;
        try
        {
            for (int i = 0; i < _tags.Count; i++)
            {
                var (box, button) = _tags[i];
                box.Visible = button.Visible = i < choices.Length;
                if (i >= choices.Length) continue;
                var (tag, count) = choices[i];
                var excluded = _exclude.Contains(tag);
                box.Tag = tag;
                box.Text = $"{StoreCharts.DisplayTag(tag)}   {count:N0}";
                box.Checked = _include.Contains(tag);
                box.BackColor = box.Checked ? FrostyTheme.StoreTab : FrostyTheme.Panel;
                box.ForeColor = excluded ? FrostyTheme.TextMuted : FrostyTheme.Text;
                button.AccessibleName = (excluded ? "Bỏ loại trừ " : "Loại trừ ") + tag;
                button.Text = excluded ? "×" : "−";
                button.BackColor = excluded ? FrostyTheme.AccentDark : FrostyTheme.SearchFilterHeader;
            }
        }
        finally { _syncingTags = false; }
    }

    private void RestoreSellerFilters(SellerFilters filters)
    {
        _hideOwned.Checked = filters.HideOwned;
        _hideWishlist.Checked = filters.HideWishlist;
        _platform.SelectValue(filters.Platform);
        _players.SelectValue(filters.Players);
        _include.Clear();
        _exclude.Clear();
        _include.UnionWith(filters.Include);
        _exclude.UnionWith(filters.Exclude);
        _tagQuery.Text = filters.TagQuery;
        RefreshTagChoices();
    }

    private SellerFilters? ReadSellerFilters() => !_bestSellers ? null : new SellerFilters(_view.Sellers?.ChartOnly == true)
    {
        HideOwned = _hideOwned.Checked, HideWishlist = _hideWishlist.Checked,
        Include = _include.ToArray(), Exclude = _exclude.ToArray(), TagQuery = _tagQuery.Text,
        Platform = _platform.Value, Players = _players.Value
    };
}
