using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Controls;

/// <summary>Phần thông tin nằm ngay trong bìa đang phát trailer.</summary>
internal sealed class PosterDetails : BufferedPanel
{
    private readonly Button _cart = new()
    {
        Text = "Thêm vào giỏ", FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
        BackColor = FrostyTheme.StoreCart, ForeColor = FrostyTheme.StoreWhite, UseMnemonic = false
    };
    private GameDto? _game;
    private string[] _tags = [];
    private string _reviews = "";
    private int Px(int value) => FrostyTheme.StorePixels(value, DeviceDpi);
    internal event Action<GameDto>? AddRequested;
    internal event Action<GameDto>? OpenRequested;

    internal PosterDetails()
    {
        Visible = false;
        Tag = FrostyTheme.StoreStyled;
        Cursor = Cursors.Hand;
        _cart.FlatAppearance.BorderSize = 0;
        _cart.FlatAppearance.MouseOverBackColor = FrostyTheme.StoreWishlist;
        _cart.Click += (_, _) => { if (_game != null) AddRequested?.Invoke(_game); };
        Click += (_, _) => { if (_game != null) OpenRequested?.Invoke(_game); };
        Controls.Add(_cart);
    }

    internal void ShowFor(GameDto game, Rectangle cell, int videoHeight)
    {
        _game = game;
        _tags = GameHoverInfo.GetTags(game).Select(StoreCharts.DisplayTag)
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(5).ToArray();
        _reviews = game.SteamReviewCount == 0 ? "Chưa có đánh giá" : $"{game.SteamReviewCount:N0} đánh giá";
        if (game.SteamReviewCount > 0 && SteamMeta.TryGetPositiveRatio(game.FrostyKey, out var ratio))
            _reviews = $"{ReviewBadge.GetLevelLabelFromPct(100 * ratio)} ({game.SteamReviewCount:N0})";
        Bounds = new Rectangle(cell.Left, cell.Top + videoHeight, cell.Width, cell.Height - videoHeight);
        var fonts = FrostyTheme.StoreText(DeviceDpi);
        _cart.Font = fonts.SmallBold;
        _cart.AccessibleName = $"Thêm {game.Title} vào giỏ";
        int h = Math.Max(Px(31), fonts.SmallBold.Height + Px(10));
        _cart.SetBounds(Px(12), Height - h - Px(12), Math.Min(Px(112), Width - Px(24)), h);
        BringToFront();
        Visible = true;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (_game is not { } game) return;
        var g = e.Graphics;
        FrostyTheme.DrawVerticalGradient(g, ClientRectangle, FrostyTheme.DetailBuyLeft, FrostyTheme.StoreBarEnd);
        var fonts = FrostyTheme.StoreText(DeviceDpi);
        const TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding |
            TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
        int pad = Px(14), gap = Px(5), width = Width - 2 * pad;
        int bottom = _cart.Top - gap;
        var price = new Rectangle(_cart.Right + gap, _cart.Top, Width - _cart.Right - gap, _cart.Height);
        if (price.Width < Px(172))
        {
            bottom -= DealsGridControl.PriceHeight(DeviceDpi);
            price = new Rectangle(0, bottom, Width, DealsGridControl.PriceHeight(DeviceDpi));
        }
        DealsGridControl.DrawPrice(g, price, game, DealsGridControl.DiscountPercent(game), DeviceDpi);
        var titleFont = bottom < Px(110) ? fonts.Section : fonts.LongTitle;
        int y = Px(10);
        TextRenderer.DrawText(g, game.Title, titleFont, new Rectangle(pad, y, width, titleFont.Height + gap),
            FrostyTheme.StoreWhite, flags);
        y += titleFont.Height + 2 * gap;
        if (y + fonts.SmallBold.Height > bottom) return;
        TextRenderer.DrawText(g, _reviews, fonts.SmallBold, new Rectangle(pad, y, width, fonts.SmallBold.Height + gap),
            FrostyTheme.StoreAction, flags);
        y += fonts.SmallBold.Height + 3 * gap;
        int x = pad, chipHeight = fonts.SmallBold.Height + Px(7);
        using var brush = new SolidBrush(FrostyTheme.HoverChip);
        foreach (string tag in _tags)
        {
            int w = Math.Min(width, TextRenderer.MeasureText(g, tag, fonts.SmallBold, new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding).Width + Px(12));
            if (x > pad && x + w > Width - pad) { x = pad; y += chipHeight + gap; }
            if (y + chipHeight + gap > bottom) break;
            var r = new Rectangle(x, y, w, chipHeight);
            using var path = FrostyTheme.RoundedRect(r, Px(3));
            g.FillPath(brush, path);
            TextRenderer.DrawText(g, tag, fonts.SmallBold, r, FrostyTheme.Text, flags | TextFormatFlags.HorizontalCenter);
            x += w + gap;
        }
    }
}
