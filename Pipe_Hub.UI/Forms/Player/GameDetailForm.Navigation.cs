using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

public partial class GameDetailForm
{
    private readonly StoreCountButton _wishlistLink = new("Yêu thích", "\uE735", FrostyTheme.DetailToolbar);
    private readonly StoreCountButton _cartLink = new("Giỏ hàng", "\uE7BF", FrostyTheme.DetailAction);
    private int _wishlistCount;
    private Button _returnButton = null!;

    internal const int MaxProductWidth = 1500;
    private int ProductWidth(int viewport) =>
        Math.Max(580, Math.Min(MaxProductWidth, viewport - Px(48)));

    private Button DetailButton(string text, Color background, Color foreground, Action? action = null)
    {
        var button = new Button
        {
            Text = text, Font = Fonts.ProductMenu, ForeColor = foreground, BackColor = background,
            FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, Tag = FrostyTheme.StoreStyled,
            Margin = Padding.Empty, UseMnemonic = false, AutoEllipsis = true
        };
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = FrostyTheme.StoreWishlist;
        if (action != null) button.Click += (_, _) => action();
        return button;
    }

    private Panel BuildDetailToolbar()
    {
        var bar = new BufferedPanel
        {
            Dock = DockStyle.Top, Height = Px(58), BackColor = FrostyTheme.DetailToolbar,
            Tag = FrostyTheme.StoreStyled
        };
        var links = new FlowLayoutPanel
        {
            Dock = DockStyle.Left, WrapContents = false, BackColor = bar.BackColor
        };
        void Link(string text, Action open) =>
            links.Controls.Add(DetailButton(text, bar.BackColor, FrostyTheme.StoreWhite, open));
        Link("Cửa hàng", () => Shell?.OpenStorefrontPage());
        Link("Khám phá", () => Shell?.OpenExplorePage(null, null, "all"));
        Link("Bán chạy nhất", () => Shell?.OpenExplorePage(null, null, "bestselling"));
        Link("Ưu đãi", () => Shell?.OpenExplorePage(null, null, "sale"));
        Link("Mới phát hành", () => Shell?.OpenExplorePage(null, null, "new"));

        var input = new TextBox
        {
            BorderStyle = BorderStyle.None, Font = Fonts.ProductMenu, ForeColor = FrostyTheme.StoreWhite,
            BackColor = FrostyTheme.DetailInput, PlaceholderText = "Tìm trong cửa hàng",
            AccessibleName = "Tìm trong cửa hàng", Dock = DockStyle.Fill
        };
        void Search() => Shell?.OpenSearchPage(input.Text.Trim());
        input.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            Search();
        };
        var find = DetailButton("\uE721", FrostyTheme.DetailAction, FrostyTheme.StoreWhite, Search);
        find.Font = Fonts.Glyph;
        find.AccessibleName = "Tìm kiếm";
        find.Dock = DockStyle.Right;
        var textHost = new BufferedPanel { Dock = DockStyle.Fill, BackColor = input.BackColor };
        textHost.Controls.Add(input);
        _wishlistLink.Click += (_, _) => Shell?.OpenWishlistPage();
        _cartLink.Click += (_, _) => Shell?.OpenCartPage();
        _wishlistLink.Dock = _cartLink.Dock = DockStyle.Right;
        bar.Controls.AddRange([textHost, find, _wishlistLink, _cartLink, links]);
        void Fit()
        {
            int inset = Math.Max(0, (bar.Width - ProductWidth(bar.Width)) / 2);
            int height = bar.Height - Px(18);
            bool small = ProductWidth(bar.Width) < Px(1060);
            bar.Padding = new Padding(inset, Px(9), inset, Px(9));
            _wishlistLink.Width = Px(small ? 108 : 148);
            _cartLink.Width = Px(small ? 104 : 126);
            _wishlistLink.Font = _cartLink.Font = small ? Fonts.SmallBold : Fonts.Nav;
            int width = 0;
            foreach (Button button in links.Controls)
            {
                button.Font = small ? Fonts.SmallBold : Fonts.ProductMenu;
                button.Size = new Size(TextRenderer.MeasureText(button.Text, button.Font).Width + Px(small ? 10 : 28), height);
                width += button.Width;
            }
            links.Width = width + Px(8);
            find.Width = height;
            textHost.Padding = new Padding(Px(12), Math.Max(0, (height - input.PreferredHeight) / 2), Px(4), 0);
        }
        bar.Resize += (_, _) => Fit();
        Fit();
        this.RegisterShortcut(Keys.Control | Keys.F, () => input.Focus());
        return bar;
    }
}
