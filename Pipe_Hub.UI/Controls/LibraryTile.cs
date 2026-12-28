using System.Drawing.Drawing2D;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Controls;

internal sealed class LibraryTile : Button
{
    private readonly LibraryItemDto _game;
    private readonly bool _featured;
    private readonly bool _recent;
    private Image? _cover;
    private bool _highlight;
    private int Px(int n) => FrostyTheme.StorePixels(n, DeviceDpi);

    internal LibraryTile(LibraryItemDto game, ImageCache cache, bool recent, bool featured)
    {
        _game = game;
        _featured = featured;
        _recent = recent;
        AccessibleName = game.GameTitle;
        AccessibleDescription = FrostyTheme.FormatPlaytime(game.TotalPlayMinutes);
        Cursor = Cursors.Hand;
        FlatStyle = FlatStyle.Flat;
        Tag = FrostyTheme.StoreStyled;
        DoubleBuffered = ResizeRedraw = true;
        BackColor = FrostyTheme.DetailSide;
        _ = LoadArtAsync(cache);
    }

    private async Task LoadArtAsync(ImageCache cache)
    {
        var path = SteamGameCard.ResolveImagePath(_game.CoverImagePath);
        if (path == null) return;
        string variant = _featured ? "library_hero.jpg" : "library_600x900.jpg";
        string art = Path.Combine(Path.GetDirectoryName(path) ?? "", variant);
        var image = await cache.GetCopyAsync(File.Exists(art) ? art : path);
        if (IsDisposed || Disposing) { image?.Dispose(); return; }
        _cover = image;
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e) { _highlight = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _highlight = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var fonts = FrostyTheme.StoreText(DeviceDpi);
        int footer = _featured ? 0 : Px(_recent ? 55 : 34);
        var art = new Rectangle(0, 0, Width, Height - footer);
        if (art.Width < 1 || art.Height < 1) return;
        bool active = _highlight || (Focused && ShowFocusCues);
        g.Clear(active ? FrostyTheme.AccentDark : BackColor);
        if (_cover != null) FrostyTheme.DrawStoreImage(g, _cover, art);
        else GeneratedCover.Draw(g, art, _game.GameTitle, !_featured);
        const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix |
            TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
        int x = Px(_featured ? 20 : 9);
        int y = _featured ? Height - Px(135) : art.Bottom + Px(3);
        int w = Math.Max(1, Width - 2 * x);
        if (_featured)
        {
            using var gradient = new LinearGradientBrush(art, Color.FromArgb(0, FrostyTheme.StorePrice),
                FrostyTheme.StorePrice, LinearGradientMode.Vertical);
            gradient.Blend = new Blend { Positions = [0f, 0.4f, 1f], Factors = [0f, 0.18f, 1f] };
            g.FillRectangle(gradient, art);
        }
        int titleHeight = Px(_featured ? 40 : 27);
        TextRenderer.DrawText(g, _game.GameTitle, _featured ? fonts.DetailTitle : fonts.Nav,
            new Rectangle(x, y, w, titleHeight), FrostyTheme.StoreWhite, flags);
        if (_recent)
        {
            var subtitle = FrostyTheme.FormatPlaytime(_game.TotalPlayMinutes);
            if (_featured && _game.LastPlayedAt is DateTime last)
                subtitle += $"    ·    Lần cuối {last.ToLocalTime():dd/MM/yyyy}";
            TextRenderer.DrawText(g, subtitle, _featured ? fonts.Body : fonts.Caption,
                new Rectangle(x, y + titleHeight, w, Px(21)), FrostyTheme.Text, flags);
        }
        if (active)
        {
            using var outline = new Pen(FrostyTheme.Accent, Px(2));
            g.DrawRectangle(outline, 1, 1, Width - 2, Height - 2);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _cover?.Dispose();
        base.Dispose(disposing);
    }
}
