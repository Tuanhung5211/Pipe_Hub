using System.Drawing.Drawing2D;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

public partial class GameDetailForm
{
    private async Task LoadBackdropAsync(string? cover)
    {
        var folder = Path.GetDirectoryName(SteamGameCard.ResolveImagePath(cover));
        if (string.IsNullOrEmpty(folder)) return;
        var path = Path.Combine(folder, "library_hero.jpg");
        if (!File.Exists(path)) return;
        var art = await _cache.GetCopyAsync(path);
        if (art is null) return;
        if (IsDisposed || Disposing) { art.Dispose(); return; }
        _backdrop?.Dispose();
        _backdrop = art;
        _canvas.Invalidate(true);
    }

    private void PaintBackdrop(object? sender, PaintEventArgs e)
    {
        if (_backdrop is null || _actions.Top <= 0 || e.ClipRectangle.Top >= _actions.Top) return;
        int x = sender == _page ? -_page.Left : 0;
        var area = new Rectangle(x, 0, _canvas.Width, _actions.Top);
        if (area.Width <= 0) return;
        FrostyTheme.DrawStoreImage(e.Graphics, _backdrop, area, alignTop: true);
        using var shade = new LinearGradientBrush(area, FrostyTheme.DetailShade,
            FrostyTheme.Panel, LinearGradientMode.Vertical);
        e.Graphics.FillRectangle(shade, area);
        int fade = Math.Max(Px(36), _page.Left + Px(45));
        var edge = new Rectangle(x, 0, fade, area.Height);
        using var leftFade = new LinearGradientBrush(edge, FrostyTheme.Panel,
            Color.Transparent, LinearGradientMode.Horizontal);
        e.Graphics.FillRectangle(leftFade, edge);
        edge.X = area.Right - fade;
        using var rightFade = new LinearGradientBrush(edge, Color.Transparent,
            FrostyTheme.Panel, LinearGradientMode.Horizontal);
        e.Graphics.FillRectangle(rightFade, edge);
    }

    private static int Wrapped(Label label, int x, int y, int width)
    {
        int h = label.Text.Length == 0 ? 0 : label.GetPreferredSize(new Size(Math.Max(1, width - 4), 0)).Height + 3;
        label.SetBounds(x, y, width, h);
        return label.Bottom;
    }

    private int LayoutSummary(int width, int minHeight)
    {
        int pad = Px(10), inner = width - pad;
        _coverBox.SetBounds(0, 0, width, width * 215 / 460);
        int y = Wrapped(_lblShortDesc, 0, _coverBox.Bottom + Px(16), inner) + Px(22);
        void Field(Label key, Label value)
        {
            if (value.Text.Length == 0)
            {
                key.Visible = false;
                value.Height = 0;
                return;
            }
            key.Visible = true;
            int keyWidth = Math.Min(Px(174), inner * 42 / 100);
            int keyBottom = Wrapped(key, 0, y + 2, keyWidth);
            int valueBottom = value is ReviewBadge badge && badge.MeasureWidth() > inner - keyWidth
                ? Wrapped(value, 0, keyBottom, inner)
                : Wrapped(value, keyWidth, y, inner - keyWidth);
            y = Math.Max(keyBottom, valueBottom) + Px(6);
        }
        Field(_reviewKey, _badgeSummary);
        Field(_sampleKey, _sampleValue);
        y += Px(8);
        Field(_releaseKey, _lblRelease);
        y += Px(8);
        Field(_developerKey, _lblDeveloper);
        Field(_publisherKey, _lblPublisher);
        if (_tags.Controls.Count == 0) return Math.Max(y + pad, minHeight);
        _tags.Width = inner;
        int tagsH = _tags.GetPreferredSize(new Size(inner, 0)).Height;
        int captionH = Fonts.ProductCaption.Height + Px(6);
        y = Math.Max(y + pad, minHeight - pad - tagsH - captionH);
        _lblTags.SetBounds(0, y, inner, captionH);
        _tags.SetBounds(0, _lblTags.Bottom, inner, tagsH);
        return _tags.Bottom + pad;
    }

    private bool _layingOut;
    private void LayoutPage()
    {
        if (_layingOut || IsDisposed || _scroller.Width < 100) return;
        _layingOut = true;
        _page.SuspendLayout();
        try
        {
            int width = ProductWidth(_scroller.ClientSize.Width);
            int left = Math.Max(0, (_scroller.ClientSize.Width - width) / 2);
            int gutter = Px(20), pad = Px(14);
            int right = Math.Max(Px(260), width * 375 / 1200);
            int main = width - right - gutter;
            int returnW = _returnLabel == null ? 0 : Math.Min(width / 3,
                TextRenderer.MeasureText(_returnButton.Text, _returnButton.Font).Width + Px(30));
            bool shortWindow = _scroller.ClientSize.Height < Px(700);
            _lblBreadcrumb.SetBounds(0, Px(shortWindow ? 8 : 22), width - returnW, Math.Max(Px(21), Fonts.ProductCaption.Height + 2));
            int latestW = _releases.Count == 0 ? 0 : Math.Min(width / 4,
                TextRenderer.MeasureText(_latestLink.Text, _latestLink.Font).Width + Px(28));
            _lblTitle.SetBounds(0, _lblBreadcrumb.Bottom, width - returnW - latestW - 2 * pad, Math.Max(Fonts.ProductTitle.Height + 4, Px(44)));
            _latestLink.SetBounds(width - returnW - (returnW > 0 ? pad : 0) - latestW, _lblTitle.Top, latestW, Px(40));
            _returnButton.SetBounds(width - returnW, _lblTitle.Top, returnW, Px(40));
            int top = _lblTitle.Bottom + Px(shortWindow ? 5 : 14);
            int arrow = Px(52);
            _mediaBox.SetBounds(0, top, main, main * 9 / 16);
            _btnPrevMedia.SetBounds(0, (_mediaBox.Height - 2 * arrow) / 2, arrow, 2 * arrow);
            _btnNextMedia.SetBounds(main - arrow, _btnPrevMedia.Top, arrow, 2 * arrow);

            int gap = Px(4);
            int count = Math.Clamp(_thumbFlow.Controls.Count, 5, 7);
            int thumbW = (main + gap) / count - gap;
            int thumbH = Math.Min(Px(shortWindow ? 64 : 88), thumbW * 9 / 16);
            _thumbFlow.SetBounds(0, _mediaBox.Bottom + gap, main, thumbH);
            foreach (Control tile in _thumbFlow.Controls)
            {
                tile.Margin = new Padding(0, 0, gap, 0);
                tile.Size = new Size(thumbW, thumbH);
            }
            LayoutMediaStrip(main);
            var summaryHeight = LayoutSummary(right, _stripTrack.Bottom - top);
            _rightPanel.SetBounds(main + gutter, top, right, summaryHeight);
            _actions.SetBounds(0, Math.Max(_stripTrack.Bottom, _rightPanel.Bottom) + pad, width, Px(60));
            int bx = pad;
            foreach (var button in new[] { _btnWishlist, _btnAiCheck, _btnTrailer })
            {
                int bw = Math.Min(Px(168), (width - 2 * pad - 2 * gap) / 3);
                button.SetBounds(bx, Px(14), bw, Px(32));
                bx += bw + gap;
            }

            int links = _releases.Count > 0 ? 4 : 3;
            bool wrapLinks = width - pad - bx < links * Px(96);
            int linkWidth = Math.Min(Px(108), (width - pad - (wrapLinks ? pad : bx)) / links);
            int linkX = width - pad - links * linkWidth;
            _actions.Height = Px(wrapLinks ? 96 : 60);
            foreach (var link in _sectionLinks)
            {
                if (link == _updatesLink && _releases.Count == 0) continue;
                link.SetBounds(linkX, Px(wrapLinks ? 50 : 14), linkWidth, Px(32));
                linkX += linkWidth;
            }

            int y = _actions.Bottom + Px(26);
            int buyW = width * 65 / 100;
            _buyPanel.SetBounds(0, y, buyW, Px(102));
            _lblBuyTitle.SetBounds(pad, pad, buyW - 2 * pad, Px(28));
            _lblSaleNote.SetBounds(pad, _lblBuyTitle.Bottom, buyW - 2 * pad, Px(24));
            _lblBalance.SetBounds(pad, _lblSaleNote.Bottom, buyW - 2 * pad, Px(21));
            _btnLibrary.SetBounds(buyW - pad - Px(164), _lblBuyTitle.Bottom + gap, Px(164), Px(36));
            _lblOwned.SetBounds(pad, _btnLibrary.Top, _btnLibrary.Left - 2 * pad, Px(36));
            int buttonH = Math.Max(Px(32), Fonts.Caption.Height + Fonts.Nav.Height);
            _priceBlock.LayoutCheckout(buttonH);
            int buttonW = Math.Min(Px(114), (buyW - _priceBlock.Width - pad - 12) * 4 / 9);
            _btnBuy.SetBounds(_priceBlock.Right + 2, 2, buttonW, buttonH);
            _btnAddCart.SetBounds(_btnBuy.Right + 2, 2, buttonW * 5 / 4, buttonH);
            int checkoutW = _btnAddCart.Right + 2;
            _checkout.SetBounds(buyW - pad - checkoutW, _buyPanel.Bottom - buttonH / 2, checkoutW, buttonH + 4);

            int factsW = width - buyW - gutter;
            int fy = pad;
            foreach (var label in new[] { _factsHeading, _lblGenres, _lblPlatform, _lblLanguages, _factsDetail })
            {
                if (label.Text.Length > 0) fy = Wrapped(label, pad, fy, factsW - 2 * pad) + Px(8);
            }
            _facts.SetBounds(buyW + gutter, y, factsW, Math.Max(fy + gap, _buyPanel.Height));
            y = ArrangeUpdate(_buyPanel.Bottom + Px(48), buyW, pad);
            _lblDescTitle.SetBounds(0, y, buyW, Px(26));
            _description.Arrange(_lblDescTitle.Bottom + Px(12), buyW, _expanded);
            y = _description.Bottom;
            _expandDescription.Visible = _description.CanExpand;
            if (_description.CanExpand)
            {
                _expandDescription.Text = _expanded ? "THU GỌN  ▴" : "ĐỌC THÊM  ▾";
                _expandDescription.SetBounds(0, y, buyW, Px(32));
                y = _expandDescription.Bottom;
            }
            y += Px(30);
            _lblReqTitle.SetBounds(0, y, buyW, Px(26));
            int colW = (buyW - gutter) / 2;
            _commentReqMin.SetBounds(0, 0, colW, Px(24));
            _commentReqRec.SetBounds(colW + gutter, 0, colW, Px(24));
            int minimum = Wrapped(_lblReqMin, 0, _commentReqMin.Bottom, colW);
            int recommended = Wrapped(_lblReqRec, colW + gutter, _commentReqRec.Bottom, colW);
            _reqPanel.SetBounds(0, _lblReqTitle.Bottom + Px(14), buyW, Math.Max(minimum, recommended));

            y = Math.Max(_reqPanel.Bottom, _facts.Bottom) + Px(36);
            if (_related.GameCount > 0)
            {
                // Chừa khoảng trống khi thẻ xem trước mở rộng lên trên dải ảnh.
                _related.SetBounds(0, y + Px(36), width, _related.PreferredHeightForWidth(width));
                y = _related.Bottom + Px(24);
            }
            _lblReviewsTitle.SetBounds(0, y, width, Px(26));
            int ratingsWidth = Math.Min(width, Px(900));
            _ratings.SetBounds((width - ratingsWidth) / 2, _lblReviewsTitle.Bottom + gap, ratingsWidth, Px(90));
            _reviewPanel.SetBounds(0, _ratings.Bottom + Px(22), width, _reviewPanel.ContentHeight);
            _page.SetBounds(left, 0, width, _reviewPanel.Bottom + Px(40));
            _canvas.Height = _page.Height;
        }
        finally
        {
            _page.ResumeLayout(true);
            _layingOut = false;
        }
    }
}
