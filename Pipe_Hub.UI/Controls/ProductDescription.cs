using System.Drawing.Drawing2D;
using System.Net;
using System.Text.RegularExpressions;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Controls;

// Đo và vẽ bằng cùng bộ cờ GDI. Chỉ đọc nội dung chữ từ dữ liệu Steam, không chạy HTML.
internal sealed class ProductDescription : Control
{
    private const TextFormatFlags Flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix |
        TextFormatFlags.WordBreak | TextFormatFlags.PreserveGraphicsClipping;
    private readonly List<(string Text, Font Font, Rectangle Bounds)> _lines = [];
    private readonly HashSet<string> _headings = new(StringComparer.OrdinalIgnoreCase);
    private int _measuredWidth, _measuredDpi, _fullHeight, _imageVersion;
    private Image?[] _pictures = [];
    private readonly List<Rectangle> _imageBounds = [];

    internal bool CanExpand => _fullHeight > Px(850);
    internal event Action<int>? IllustrationClicked;
    private int Px(int value) => FrostyTheme.StorePixels(value, DeviceDpi);

    internal ProductDescription()
    {
        Tag = FrostyTheme.StoreStyled;
        BackColor = FrostyTheme.Panel;
        AccessibleRole = AccessibleRole.StaticText;
        TabStop = false;
        DoubleBuffered = true;
        ResizeRedraw = true;
    }

    internal void Bind(GameDto game, ImageCache cache, IReadOnlyList<string> pictures)
    {
        var plain = SteamGameDetails.Description(game);
        Text = string.IsNullOrWhiteSpace(plain) ? "Chưa có mô tả." : plain.Trim();
        AccessibleName = Text;
        _headings.Clear();
        if (SteamGameDetails.For(game)?.About is { Length: > 0 } html)
        {
            foreach (Match match in Regex.Matches(html, @"<(h[1-6]|strong|b)\b[^>]*>(.{1,180}?)</\1>", RegexOptions.IgnoreCase))
            {
                string title = WebUtility.HtmlDecode(Regex.Replace(match.Groups[2].Value, "<[^>]+>", ""));
                _headings.Add(title.Replace('\u00a0', ' ').Trim());
            }
        }
        _measuredWidth = 0;
        _imageBounds.Clear();
        ++_imageVersion;
        foreach (var image in _pictures) image?.Dispose();
        _pictures = new Image?[Math.Min(pictures.Count, Math.Clamp(_headings.Count, 1, 3))];
        for (int i = 0; i < _pictures.Length; i++)
            _ = LoadIllustrationAsync(cache, pictures[i], i, _imageVersion);
        Invalidate();
    }

    private async Task LoadIllustrationAsync(ImageCache cache, string path, int index, int version)
    {
        var picture = await cache.GetCopyAsync(path);
        if (IsDisposed || version != _imageVersion) { picture?.Dispose(); return; }
        _pictures[index] = picture;
        Invalidate();
    }

    internal void Arrange(int top, int width, bool expanded)
    {
        if (width != _measuredWidth || _measuredDpi != DeviceDpi)
        {
            _measuredWidth = width;
            _measuredDpi = DeviceDpi;
            _lines.Clear();
            _imageBounds.Clear();
            var fonts = FrostyTheme.StoreText(DeviceDpi);
            int y = 0;
            void AddPicture()
            {
                if (_imageBounds.Count >= _pictures.Length) return;
                int w = width * 4 / 5;
                _imageBounds.Add(new Rectangle(0, y, w, w * 9 / 16));
                y = _imageBounds[^1].Bottom + Px(16);
            }
            bool inSection = false, hasBody = false;
            foreach (string line in Text.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                bool heading = _headings.Contains(line);
                if (heading)
                {
                    if (inSection && hasBody) AddPicture();
                    inSection = true;
                    hasBody = false;
                }
                else hasBody = true;
                var font = heading ? fonts.Section : fonts.ProductCaption;
                int height = TextRenderer.MeasureText(line, font, new Size(width, int.MaxValue), Flags).Height;
                _lines.Add((line, font, new Rectangle(0, y, width, height)));
                y += height + Px(heading ? 5 : 12);
            }
            if (hasBody || _imageBounds.Count == 0) AddPicture();
            _fullHeight = y;
        }
        SetBounds(0, top, width, expanded ? _fullHeight : Math.Min(_fullHeight, Px(850)));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        foreach (var line in _lines)
        {
            if (line.Bounds.Top >= e.ClipRectangle.Bottom) break;
            if (!line.Bounds.IntersectsWith(e.ClipRectangle)) continue;
            TextRenderer.DrawText(e.Graphics, line.Text, line.Font, line.Bounds,
                line.Font.Bold ? FrostyTheme.StoreWhite : FrostyTheme.Text, Flags);
        }
        for (int i = 0; i < _imageBounds.Count; i++)
            if (_pictures[i] is { } picture && _imageBounds[i].IntersectsWith(e.ClipRectangle))
                FrostyTheme.DrawStoreImage(e.Graphics, picture, _imageBounds[i]);
        if (Height < _fullHeight && Width > 0)
        {
            int fadeHeight = Px(79);
            var fade = new Rectangle(0, Height - fadeHeight, Width, fadeHeight);
            using var brush = new LinearGradientBrush(fade, Color.FromArgb(0, BackColor), BackColor, LinearGradientMode.Vertical);
            e.Graphics.FillRectangle(brush, fade);
        }
    }

    private int PictureAt(Point point)
    {
        int index = _imageBounds.FindIndex(rect => rect.Contains(point));
        return index >= 0 && _pictures[index] != null ? index : -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Cursor = PictureAt(e.Location) >= 0 ? Cursors.Hand : Cursors.Default;
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        int index = PictureAt(e.Location);
        if (e.Button == MouseButtons.Left && index >= 0) IllustrationClicked?.Invoke(index);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) foreach (var image in _pictures) image?.Dispose();
        base.Dispose(disposing);
    }
}
