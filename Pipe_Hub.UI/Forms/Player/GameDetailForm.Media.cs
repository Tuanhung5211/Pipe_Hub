using System.Drawing.Drawing2D;
using Microsoft.Web.WebView2.WinForms;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

public partial class GameDetailForm
{
    private WebView2? _inlineTrailer;
    private BufferedPanel? _gallery;
    private readonly BufferedPanel _stripTrack = new() { BackColor = FrostyTheme.DetailBackdrop };
    private Button _stripPrev = null!, _stripNext = null!;
    private bool _hasTrailer;
    private int _stripStart;
    private int MediaCount => _shots.Count + (_hasTrailer ? 1 : 0);
    private int CurrentTile => _mediaIndex + (_hasTrailer ? 1 : 0);

    private void CreateMediaStrip()
    {
        _stripPrev = DetailButton("‹", FrostyTheme.StoreWishlist, FrostyTheme.Text, () => StepMedia(-1));
        _stripNext = DetailButton("›", FrostyTheme.StoreWishlist, FrostyTheme.Text, () => StepMedia(1));
        _stripPrev.AccessibleName = "Mục trước";
        _stripNext.AccessibleName = "Mục tiếp theo";
        _stripPrev.Font = _stripNext.Font = Fonts.Glyph;
        _stripPrev.Text = "\uE76B";
        _stripNext.Text = "\uE76C";
        _stripTrack.Controls.AddRange([_stripPrev, _stripNext]);
        _stripTrack.Paint += (_, e) =>
        {
            int span = _stripNext.Left - _stripPrev.Right;
            if (span <= 0 || MediaCount == 0) return;
            int w = Math.Max(1, span / MediaCount);
            using var fill = new SolidBrush(FrostyTheme.StoreWishlist);
            e.Graphics.FillRectangle(fill, _stripPrev.Right + CurrentTile * w, 0, w, _stripTrack.Height);
        };
        _stripTrack.MouseClick += (_, e) =>
        {
            int span = _stripNext.Left - _stripPrev.Right;
            if (MediaCount <= 1 || span <= 0) return;
            int tile = Math.Clamp((e.X - _stripPrev.Right) * MediaCount / span, 0, MediaCount - 1);
            ShowMedia(tile - (_hasTrailer ? 1 : 0));
        };
        _page.Controls.Add(_stripTrack);
    }

    private void LayoutMediaStrip(int width)
    {
        bool multiple = MediaCount > 1;
        _stripTrack.Visible = multiple;
        _stripTrack.SetBounds(0, _thumbFlow.Bottom + Px(5), width, multiple ? Px(22) : 0);
        _stripPrev.SetBounds(0, 0, Px(48), _stripTrack.Height);
        _stripNext.SetBounds(width - Px(48), 0, Px(48), _stripTrack.Height);
        _stripTrack.Invalidate();
    }

    private void SelectThumbnail()
    {
        if (CurrentTile < _stripStart) _stripStart = CurrentTile;
        if (CurrentTile >= _stripStart + 7) _stripStart = CurrentTile - 6;
        for (int i = 0; i < _thumbFlow.Controls.Count; ++i)
            _thumbFlow.Controls[i].Visible = i >= _stripStart && i < _stripStart + 7;
        _thumbFlow.Invalidate(true);
        _stripTrack.Invalidate();
        _mediaBox.AccessibleName = _mediaIndex == -1 ? "Phát trailer" : "Xem ảnh lớn";
    }

    private static void DrawPlay(Graphics graphics, Rectangle bounds, int diameter)
    {
        int cx = bounds.Width / 2, cy = bounds.Height / 2, radius = diameter / 2;
        using var shade = new SolidBrush(FrostyTheme.StoreOverlay);
        using var play = new SolidBrush(FrostyTheme.StoreWhite);
        var state = graphics.Save();
        graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        graphics.FillEllipse(shade, cx - radius, cy - radius, diameter, diameter);
        Point[] triangle = [new(cx - radius / 3, cy - radius / 2),
            new(cx + radius / 2, cy), new(cx - radius / 3, cy + radius / 2)];
        graphics.FillPolygon(play, triangle);
        graphics.Restore(state);
    }

    private void CloseInlineTrailer()
    {
        var player = _inlineTrailer;
        _inlineTrailer = null;
        if (player != null && !Disposing) _thumbFlow.Invalidate(true);
        player?.Dispose();
    }

    private async void PlayTrailerHere(GameDto game)
    {
        if (_inlineTrailer != null) return;
        if (!Uri.TryCreate(game.TrailerUrl, UriKind.Absolute, out var url) || url.Scheme is not ("http" or "https"))
            return;
        var player = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = FrostyTheme.StorePrice };
        _inlineTrailer = player;
        _thumbFlow.Invalidate(true);
        _mediaBox.Controls.Add(player);
        player.BringToFront();
        void Failed()
        {
            if (IsDisposed || player != _inlineTrailer) return;
            CloseInlineTrailer();
            MessageBox.Show(this, "Không phát được trailer. Bạn có thể thử lại bằng nút Xem trailer.",
                "Trailer", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        try
        {
            await player.EnsureCoreWebView2Async();
            if (IsDisposed || player != _inlineTrailer) return;
            player.WebMessageReceived += (_, e) =>
            {
                if (!IsDisposed && player == _inlineTrailer && e.WebMessageAsJson == "\"failed\"")
                    BeginInvoke(Failed);
            };
            player.NavigateToString(TrailerForm.BuildPlayerHtml(url.AbsoluteUri));
        }
        catch (Exception ex)
        {
            Serilog.Log.Warning(ex, "Không thể mở trailer {GameId}", game.Id);
            Failed();
        }
    }

    private void OpenGallery()
    {
        if (_mediaBox.Image == null || _gallery != null) return;
        _hint.Dismiss();
        StopPreview();
        var panel = new BufferedPanel { Dock = DockStyle.Fill, BackColor = FrostyTheme.StorePrice };
        _gallery = panel;
        var close = new FrostyButton(secondary: true) { Text = "Đóng  (Esc)", Font = Fonts.Body };
        var prev = new StoreArrowButton(false) { AccessibleName = "Ảnh trước", Visible = _shots.Count > 1 };
        var next = new StoreArrowButton(true) { AccessibleName = "Ảnh kế tiếp", Visible = _shots.Count > 1 };
        panel.Controls.AddRange([prev, next, close]);
        close.Click += (_, _) => CloseGallery();
        prev.Click += (_, _) => StepMedia(-1);
        next.Click += (_, _) => StepMedia(1);
        panel.Resize += (_, _) =>
        {
            close.SetBounds(panel.Width - Px(144), Px(8), Px(128), Px(34));
            prev.SetBounds(0, (panel.Height - Px(80)) / 2, Px(44), Px(80));
            next.SetBounds(panel.Width - Px(44), prev.Top, prev.Width, prev.Height);
            panel.Invalidate();
        };
        panel.Paint += (_, e) =>
        {
            var image = _mediaBox.Image;
            if (image == null || panel.Width <= Px(96) || panel.Height <= Px(96)) return;
            double scale = Math.Min(1.2, Math.Min((panel.Width - Px(96)) / (double)image.Width,
                (panel.Height - Px(96)) / (double)image.Height));
            int w = (int)(image.Width * scale), h = (int)(image.Height * scale);
            e.Graphics.DrawImage(image, (panel.Width - w) / 2, (panel.Height - h) / 2, w, h);
            TextRenderer.DrawText(e.Graphics, $"{_currentGame?.Title}    {_mediaIndex + 1} / {Math.Max(1, _shots.Count)}",
                Fonts.Nav, new Rectangle(Px(16), close.Top, Math.Max(1, close.Left - Px(24)), close.Height),
                FrostyTheme.StoreWhite, TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        };
        Controls.Add(panel);
        panel.BringToFront();
        close.Focus();
    }

    private void CloseGallery()
    {
        _gallery?.Dispose();
        _gallery = null;
        _scroller.Focus();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape && (_hint.Visible || _previewInfo.Visible))
        {
            _hint.Dismiss();
            StopPreview();
            return true;
        }
        if (_gallery != null)
        {
            if (keyData == Keys.Escape) { CloseGallery(); return true; }
            if (keyData is Keys.Left or Keys.Right) { StepMedia(keyData == Keys.Left ? -1 : 1); return true; }
        }
        if (keyData == Keys.Escape && _inlineTrailer != null) { CloseInlineTrailer(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private string? _posterPath;
    private void SetMedia(GameDto game)
    {
        _shots.Clear();
        foreach (var path in GameMetadata.ReadStrings(game.ScreenshotsJson))
            if (SteamGameCard.ResolveImagePath(path) is { } resolved)
                _shots.Add(resolved);

        _ = _cache.LoadIntoAsync(_coverBox, game.CoverImagePath);
        var folder = Path.GetDirectoryName(SteamGameCard.ResolveImagePath(game.CoverImagePath));
        _posterPath = folder == null ? null : Path.Combine(folder, "library_hero.jpg");
        if (!File.Exists(_posterPath)) _posterPath = null;
        _description.Bind(game, _cache, _shots.Take(3).Select(shot =>
        {
            string large = HdVariant(shot);
            return File.Exists(large) ? large : shot;
        }).ToArray());
        while (_thumbFlow.Controls.Count > 0) _thumbFlow.Controls[0].Dispose();
        _stripStart = 0;
        _hasTrailer = Uri.TryCreate(game.TrailerUrl, UriKind.Absolute, out var url) && url.Scheme is "http" or "https";
        _btnTrailer.Visible = _hasTrailer;
        for (int i = _hasTrailer ? -1 : 0; i < _shots.Count; i++)
        {
            var thumb = MediaBox();
            int index = i;
            thumb.Tag = index;
            thumb.AccessibleName = i < 0 ? "Trailer" : $"Ảnh {i + 1}";
            _hint.Bind(thumb, () => index < 0 ? "Phát trailer tại đây" : $"Xem ảnh {index + 1} / {_shots.Count}");
            thumb.Click += (_, _) =>
            {
                ShowMedia(index);
                if (index == -1) PlayTrailerHere(game);
            };
            _thumbFlow.Controls.Add(thumb);
            _ = _cache.LoadIntoAsync(thumb, i < 0 ? _posterPath ?? game.CoverImagePath : _shots[i]);
        }
        _btnPrevMedia.Visible = _btnNextMedia.Visible = MediaCount > 1;
        ShowMedia(_hasTrailer ? -1 : 0);
        LayoutPage();
    }

    private int _mediaVersion;
    private static string HdVariant(string path) => Path.Combine(Path.GetDirectoryName(path)!,
        Path.GetFileNameWithoutExtension(path) + "_hd.jpg");

    private async void ShowMedia(int index) => await LoadMediaAsync(index);

    private async Task LoadMediaAsync(int index)
    {
        CloseInlineTrailer();
        int version = ++_mediaVersion;
        _mediaIndex = _hasTrailer && index == -1 ? -1 : _shots.Count == 0 ? 0 :
            ((index % _shots.Count) + _shots.Count) % _shots.Count;
        SelectThumbnail();
        var path = _mediaIndex == -1 || _shots.Count == 0
            ? SteamGameCard.ResolveImagePath(_currentGame?.CoverImagePath) : _shots[_mediaIndex];
        if (path is null) return;
        if (_mediaIndex < 0 || _shots.Count == 0)
        {
            var folder = Path.GetDirectoryName(path)!;
            path = new[] { "capsule_616x353_2x.jpg", "capsule_616x353.jpg", "library_hero.jpg" }
                .Select(file => Path.Combine(folder, file)).FirstOrDefault(File.Exists) ?? path;
        }
        if (_mediaIndex < 0 && _posterPath != null) path = _posterPath;
        var hd = HdVariant(path);
        var image = File.Exists(hd) ? await _cache.GetCopyAsync(hd) : null;
        image ??= await _cache.GetCopyAsync(path);
        if (IsDisposed || version != _mediaVersion)
        {
            image?.Dispose();
            return;
        }
        var previous = _mediaBox.Image;
        _mediaBox.Image = image;
        previous?.Dispose();
        _mediaBox.Invalidate(true);
        _gallery?.Invalidate();
        _thumbFlow.Invalidate(true);
    }

    private void StepMedia(int direction)
    {
        if (_gallery != null)
        {
            if (_shots.Count > 0) ShowMedia((_mediaIndex + direction + _shots.Count) % _shots.Count);
            return;
        }
        if (MediaCount < 2) return;
        ShowMedia((CurrentTile + direction + MediaCount) % MediaCount - (_hasTrailer ? 1 : 0));
    }

    private void Media_Paint(object? sender, PaintEventArgs e)
    {
        if (sender is not PictureBox pic || pic.Width <= 0 || pic.Height <= 0) return;
        var bounds = pic.ClientRectangle;
        e.Graphics.Clear(pic.BackColor);
        if (pic.Image is { } image) FrostyTheme.DrawStoreImage(e.Graphics, image, bounds);
        else if (_currentGame is { } game) GeneratedCover.Draw(e.Graphics, bounds, game.Title);
        if (pic.Tag is -1 || (pic == _mediaBox && _mediaIndex == -1))
            DrawPlay(e.Graphics, bounds, Math.Min(bounds.Height, Px(pic == _mediaBox ? 92 : 48)));
        if (pic.Tag is int i && i == _mediaIndex)
        {
            using var outline = new Pen(FrostyTheme.StoreWhite, Px(2)) { Alignment = PenAlignment.Inset };
            e.Graphics.DrawRectangle(outline, 0, 0, bounds.Width - 1, bounds.Height - 1);
        }
    }
}
