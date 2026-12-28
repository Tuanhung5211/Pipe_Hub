using System.Drawing.Drawing2D;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Controls;

internal sealed class StoreGenreStrip : BufferedPanel
{
    private readonly List<(string Genre, string? Cover)> _genres = new();
    private readonly GenreTile[] _tiles = [new(), new(), new(), new(), new()];
    private readonly Label _title = new() { Text = "Duyệt theo danh mục", ForeColor = FrostyTheme.StoreWhite };
    private readonly Button _prev = new StoreArrowButton(false) { AccessibleName = "Danh mục trước" };
    private readonly Button _next = new StoreArrowButton(true) { AccessibleName = "Danh mục tiếp theo" };
    private readonly ImageCache _cache;
    private int _start;
    private readonly List<Button> _dots = new();
    private string? _selected;
    internal event Action<string>? Selected;
    internal int Count => _genres.Count;

    public StoreGenreStrip(ImageCache cache)
    {
        _cache = cache;
        Tag = FrostyTheme.StoreStyled;
        BackColor = FrostyTheme.Panel;
        Controls.AddRange([_title, _prev, _next]);
        _prev.Click += (_, _) => ShowPage(_start - _tiles.Length);
        _next.Click += (_, _) => ShowPage(_start + _tiles.Length);
        foreach (var tile in _tiles)
        {
            tile.Click += (_, _) => Selected?.Invoke(tile.Text);
            Controls.Add(tile);
        }
    }

    internal void Bind(IEnumerable<GameDto> games) => BindCategories(StoreCategory.Build(games));

    internal void BindCategories(IReadOnlyList<StoreCategory> categories)
    {
        _genres.Clear();
        var used = new HashSet<int>();
        foreach (var category in categories)
        {
            var game = category.Games.FirstOrDefault(g => g.CoverImagePath != null && used.Add(g.Id))
                ?? category.Games[0];
            _genres.Add((category.Name, game.CoverImagePath));
        }
        foreach (var dot in _dots) dot.Dispose();
        _dots.Clear();
        for (var i = 0; Count > _tiles.Length && i < Count; i += _tiles.Length)
        {
            int offset = i;
            var dot = new Button
            {
                FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
                AccessibleName = $"Trang danh mục {_dots.Count + 1}"
            };
            dot.FlatAppearance.BorderSize = 0;
            dot.Click += (_, _) => ShowPage(offset);
            _dots.Add(dot);
            Controls.Add(dot);
        }
        SelectCategory(null);
    }

    internal void SelectCategory(string? name)
    {
        _selected = name;
        int index = _genres.FindIndex(x => x.Genre == name);
        ShowPage(Math.Max(0, index) / _tiles.Length * _tiles.Length);
    }

    private void ShowPage(int start)
    {
        _start = Math.Clamp(start, 0, Math.Max(0, Count - 1) / _tiles.Length * _tiles.Length);
        for (int i = 0; i < _dots.Count; i++)
            _dots[i].BackColor = i == _start / _tiles.Length ? FrostyTheme.StoreWhite : FrostyTheme.StoreDot;
        _prev.Visible = _next.Visible = Count > _tiles.Length;
        _prev.Enabled = _start > 0;
        _next.Enabled = _start + _tiles.Length < Count;
        for (int i = 0; i < _tiles.Length; i++)
        {
            var tile = _tiles[i];
            tile.Visible = _start + i < Count;
            if (_start + i < Count)
            {
                var genre = _genres[_start + i];
                tile.Tint = FrostyTheme.CategoryTints[i];
                tile.Active = genre.Genre == _selected;
                tile.Bind(genre.Genre, genre.Cover, _cache);
            }
        }
    }

    internal int Fit(int left, int width)
    {
        if (Count == 0) return Height = 0;
        int Px(int n) => FrostyTheme.StorePixels(n, DeviceDpi);
        int gap = Px(12), y = Px(50), count = Math.Min(Count, _tiles.Length);
        int usable = width - gap * (count - 1), height = Math.Min(Px(144), width / 9);
        _title.Font = FrostyTheme.StoreText(DeviceDpi).Price;
        _title.SetBounds(left, Px(14), width - Px(90), Px(32));
        _prev.SetBounds(left + width - Px(70), Px(10), Px(32), Px(32));
        _next.SetBounds(left + width - Px(32), Px(10), Px(32), Px(32));
        for (int i = 0; i < count; i++)
            _tiles[i].SetBounds(left + i * usable / count + i * gap, y,
                (i + 1) * usable / count - i * usable / count, height);
        int step = Math.Min(Px(22), width / Math.Max(1, _dots.Count));
        for (int i = 0; i < _dots.Count; i++)
            _dots[i].SetBounds(left + (width - step * _dots.Count) / 2 + step * i,
                y + height + gap, Math.Max(2, step - Px(5)), Px(8));
        return Height = y + height + gap + (_dots.Count > 0 ? Px(24) : 0);
    }

    private sealed class GenreTile : Button
    {
        internal Color Tint;
        internal bool Active;
        private Image? _art;
        private int _request;
        private bool _highlight;
        public GenreTile()
        {
            Cursor = Cursors.Hand;
            DoubleBuffered = true;
            MouseEnter += (_, _) => { _highlight = true; Invalidate(); };
            MouseLeave += (_, _) => { _highlight = false; Invalidate(); };
        }

        public async void Bind(string genre, string? cover, ImageCache cache)
        {
            int request = ++_request;
            Text = genre;
            AccessibleName = genre;
            _art?.Dispose();
            _art = null;
            Invalidate();
            var image = await cache.GetCopyAsync(DealsGridControl.CapsulePath(cover));
            if (IsDisposed || request != _request) { image?.Dispose(); return; }
            _art = image;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            if (Width < 20 || Height < 10) return;
            g.Clear(FrostyTheme.Panel);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var outline = FrostyTheme.RoundedRect(new Rectangle(1, 1, Width - 2, Height - 2), 9);
            var state = g.Save();
            g.SetClip(outline, CombineMode.Intersect);
            g.Clear(FrostyTheme.StoreTab);
            if (_art != null) FrostyTheme.DrawStoreImage(g, _art, ClientRectangle);
            using var shade = new LinearGradientBrush(ClientRectangle,
                Color.FromArgb(_highlight ? 22 : 70, Tint), Color.FromArgb(222, Tint), 65f);
            g.FillRectangle(shade, ClientRectangle);
            g.Restore(state);
            var fonts = FrostyTheme.StoreText(DeviceDpi);
            var font = Width < 190 ? fonts.SmallBold : fonts.Section;
            string name = Text.ToUpperInvariant();
            const TextFormatFlags flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix |
                TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis;
            int maxW = Width - 32;
            var measured = TextRenderer.MeasureText(g, name, font, new Size(maxW, 0), flags);
            int w = Math.Min(Width - 12, measured.Width + 20);
            int h = Math.Min(Height - 8, measured.Height + 12);
            var label = new Rectangle((Width - w) / 2, (Height - h) / 2, w, h);
            using var bg = new SolidBrush(_highlight || Active ? FrostyTheme.Ice : FrostyTheme.StoreWhite);
            using var plate = FrostyTheme.RoundedRect(label, 4);
            g.FillPath(bg, plate);
            label.Inflate(-4, -5);
            TextRenderer.DrawText(g, name, font, label, FrostyTheme.StorePrice, flags);
            if (Active || Focused)
            {
                using var edge = new Pen(FrostyTheme.StoreAction, 2);
                g.DrawPath(edge, outline);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _art?.Dispose();
            base.Dispose(disposing);
        }
    }
}
