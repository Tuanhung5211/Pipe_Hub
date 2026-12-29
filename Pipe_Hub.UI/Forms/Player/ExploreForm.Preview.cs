using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

public partial class ExploreForm
{
    private void ConfigurePreviews()
    {
        _hoverWatch.Tick += (_, _) =>
        {
            if (!StillHovering()) HideHoverPreview();
        };
        _hoverInfoTimer.Tick += (_, _) =>
        {
            _hoverInfoTimer.Stop();
            if (!StillHovering() || _hoverCard is not { } card)
            {
                HideHoverPreview();
                return;
            }
            _hoverInfo.ShowBeside(card.Game, card.RectangleToScreen(card.ClientRectangle));
            _ = _trailer.PlayAsync(card.CoverBox, card.CoverBox.ClientRectangle, card.Game, () =>
            {
                if (_hoverCard == card && !card.IsDisposed) ShowSlideshowPreview(card);
            });
        };
        Controls.Add(_hoverInfo);
        _hoverInfo.Visible = false;

        _pageContent.LocationChanged += (_, _) => HideHoverPreview();
        VisibleChanged += (_, _) => { if (!Visible) HideHoverPreview(); };
        SizeChanged += (_, _) => HideHoverPreview();

        _hoverSlideshow = new PictureBox
        {
            Visible = false,
            BackColor = FrostyTheme.StorePrice,
            SizeMode = PictureBoxSizeMode.Normal
        };
        _hoverSlideshow.Paint += HoverSlideshow_Paint;
        _hoverSlideshow.Cursor = Cursors.Hand;
        _hoverSlideshow.Click += (_, _) => { if (_hoverCard is { } card) OpenDetail(card.Game.Id); };
        Controls.Add(_hoverSlideshow);
        _slideTimer.Tick += (s, e) =>
        {
            _slideProgress += 0.12;
            if (_slideProgress >= 1.0)
            {
                _slideProgress = 0;
                if (_slideImages.Count > 0) _slideIndex = (_slideIndex + 1) % _slideImages.Count;
            }
            _hoverSlideshow?.Invalidate();
        };
    }

    // ===== Hover preview (chuyển từ StorefrontForm) =====

    private void OnCardHoverStarted(object? sender, EventArgs e)
    {
        if (sender is not SteamGameCard card || _hoverCard == card) return;
        HideHoverPreview();
        _hoverCard = card;
        _hoverOrigin = card.RectangleToScreen(card.ClientRectangle).Location;
        _hoverWatch.Start();
        _hoverInfoTimer.Stop();
        _hoverInfoTimer.Start();
    }

    private bool StillHovering()
    {
        if (_hoverCard is not { IsDisposed: false, Visible: true } card ||
            TopLevelControl is not Form { ContainsFocus: true }) return false;
        var bounds = card.RectangleToScreen(card.ClientRectangle);
        return bounds.Location == _hoverOrigin && bounds.Contains(Cursor.Position) &&
            _pageScroll.RectangleToScreen(_pageScroll.ClientRectangle).Contains(Cursor.Position);
    }

    private void OnCardHoverEnded(object? sender, EventArgs e)
    {
        if (_hoverCard == sender && !StillHovering()) HideHoverPreview();
    }

    private void PositionHoverControl(Control control, SteamGameCard card)
    {
        var screenTopLeft = card.CoverBox.PointToScreen(Point.Empty);
        control.Location = PointToClient(screenTopLeft);
        control.Size = card.CoverBox.Bounds.Size;
        control.BringToFront();
        control.Visible = true;
    }

    private void ShowSlideshowPreview(SteamGameCard card)
    {
        if (_hoverSlideshow is null || IsDisposed) return;
        if (!LoadSlideImages(card)) return;

        _slideIndex = 0;
        _slideProgress = 0;
        PositionHoverControl(_hoverSlideshow, card);
        _slideTimer.Start();
    }

    private bool LoadSlideImages(SteamGameCard card)
    {
        foreach (var img in _slideImages) img.Dispose();
        _slideImages.Clear();

        var paths = GameMetadata.ReadStrings(card.Game.ScreenshotsJson);
        if (!string.IsNullOrWhiteSpace(card.Game.CoverImagePath))
            paths.Add(card.Game.CoverImagePath);

        foreach (var path in paths)
        {
            var resolved = SteamGameCard.ResolveImagePath(path);
            if (resolved is null) continue;
            try { _slideImages.Add(Image.FromFile(resolved)); } catch { /* ảnh lỗi thì bỏ qua */ }
        }

        return _slideImages.Count > 0;
    }

    private void HoverSlideshow_Paint(object? sender, PaintEventArgs e)
    {
        if (_hoverSlideshow is null || _slideImages.Count == 0) return;

        var img = _slideImages[_slideIndex % _slideImages.Count];
        var bounds = _hoverSlideshow.ClientRectangle;
        if (img.Width <= 0 || img.Height <= 0 || bounds.Width <= 0 || bounds.Height <= 0) return;

        var zoom = 1.0 + 0.08 * _slideProgress;
        var scale = Math.Min(1.2, Math.Max((double)bounds.Width / img.Width, (double)bounds.Height / img.Height) * zoom);
        var w = (int)(img.Width * scale);
        var h = (int)(img.Height * scale);
        var x = (bounds.Width - w) / 2;
        var y = (bounds.Height - h) / 2;
        e.Graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
        e.Graphics.DrawImage(img, x, y, w, h);
    }

    private void HideHoverPreview()
    {
        if (_hoverCard is null) return;
        _hoverWatch.Stop();
        _hoverInfoTimer.Stop();
        _hoverInfo.Visible = false;
        _slideTimer.Stop();
        _trailer.Stop();
        if (_hoverSlideshow is not null) _hoverSlideshow.Visible = false;
        _hoverCard = null;
    }
}
