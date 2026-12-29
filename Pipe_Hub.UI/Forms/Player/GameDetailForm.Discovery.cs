using Microsoft.Extensions.DependencyInjection;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

public partial class GameDetailForm
{
    private void FindMore(string keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword)) return;
        if (Shell is { } main) { main.OpenSearchPage(keyword); return; }
        using var search = ActivatorUtilities.CreateInstance<SearchForm>(_serviceProvider);
        search.Restore(new SearchView(keyword));
        search.ShowDialog(this);
    }

    private void BindTags(string[] tags, bool expanded = false)
    {
        _tags.SuspendLayout();
        while (_tags.Controls.Count > 0) _tags.Controls[0].Dispose();
        void Chip(string text, string hint, Action click)
        {
            var label = PageLabel(text, Fonts.SmallBold, FrostyTheme.Accent);
            label.BackColor = FrostyTheme.StoreWishlist;
            label.Cursor = Cursors.Hand;
            label.AutoSize = true;
            label.MaximumSize = new Size(Px(232), 0);
            label.Padding = new Padding(Px(6), Px(2), Px(6), Px(2));
            label.Margin = new Padding(0, 0, Px(4), Px(4));
            label.Click += (_, _) => click();
            _hint.Bind(label, () => hint);
            label.AccessibleDescription = hint;
            label.MouseEnter += (_, _) => { label.BackColor = FrostyTheme.StoreAction; label.ForeColor = FrostyTheme.StorePrice; };
            label.MouseLeave += (_, _) => { label.BackColor = FrostyTheme.StoreWishlist; label.ForeColor = FrostyTheme.Accent; };
            _tags.Controls.Add(label);
        }
        int remaining = Math.Max(Px(160), ProductWidth(_scroller.ClientSize.Width) * 375 / 1200 - Px(66));
        int limit = 0;
        foreach (string tag in tags)
        {
            int size = Math.Min(Px(232), TextRenderer.MeasureText(StoreCharts.DisplayTag(tag), Fonts.SmallBold).Width + Px(16));
            if (limit > 0 && size > remaining) break;
            remaining -= size;
            ++limit;
        }
        foreach (var tag in tags.Take(expanded ? tags.Length : limit))
            Chip(StoreCharts.DisplayTag(tag), $"Tìm trò chơi có nhãn “{StoreCharts.DisplayTag(tag)}”", () => FindMore(tag));
        if (tags.Length > limit)
            Chip(expanded ? "Thu gọn" : $"+{tags.Length - limit}",
                expanded ? "Chỉ hiện các nhãn đầu tiên" : $"Xem tất cả {tags.Length} nhãn của trò chơi", () =>
            {
                BindTags(tags, !expanded);
                LayoutPage();
            });
        _lblTags.Visible = tags.Length > 0;
        _tags.ResumeLayout();
    }

    private async Task RefreshPurchaseAsync(GameDto game)
    {
        _hasPurchased = await _reviewService.HasPurchasedGameAsync(game.Id);
        if (IsDisposed) return;
        var cart = await _serviceProvider.GetRequiredService<ICartService>().GetAsync();
        if (IsDisposed) return;
        _cartLink.SetCount(cart.Count);
        _inCart = cart.Any(item => item.GameId == game.Id);
        _lblOwned.Visible = _btnLibrary.Visible = _hasPurchased;
        _checkout.Visible = _lblBalance.Visible = _lblSaleNote.Visible = !_hasPurchased;
        if (_hasPurchased)
        {
            _lblBuyTitle.Text = game.Title;
            return;
        }

        var free = StoreCharts.IsFree(game, DateTime.UtcNow);
        var unavailable = game.Status != "Approved" ? "Chưa mở bán" :
            game.HasPendingOrder ? "Chờ duyệt đơn" : null;
        _lblBuyTitle.Text = unavailable != null ? game.Title : free ? $"Nhận miễn phí {game.Title}" : $"Mua {game.Title}";
        if (unavailable != null)
            _lblSaleNote.Text = game.HasPendingOrder ? "Đơn hàng đang chờ xác nhận thanh toán."
                : "Trò chơi chưa mở bán.";
        else if (free)
            _lblSaleNote.Text = "Thêm trò chơi vào thư viện miễn phí.";
        _lblBalance.Visible = !free && unavailable == null;
        _btnBuy.Enabled = unavailable == null;
        _btnBuy.Text = unavailable ?? (free ? "Nhận game" : "Mua ngay");
        _btnAddCart.Text = game.HasPendingOrder ? "Xem đơn hàng" : _inCart ? "Xem giỏ hàng" : "Thêm vào giỏ";
        _btnAddCart.Enabled = unavailable == null || _inCart || (game.HasPendingOrder && Shell != null);
    }

    private void OpenLibrary()
    {
        if (Shell is { } main) { main.OpenLibraryPage(_gameId); return; }
        using var library = ActivatorUtilities.CreateInstance<LibraryForm>(_serviceProvider);
        library.InitialGameId = _gameId;
        library.ShowDialog(this);
    }

    private readonly HoverTrailerPlayer _preview = new();
    private readonly RelatedGamePreview _previewInfo = new() { Visible = false };
    private readonly System.Windows.Forms.Timer _previewWatch = new() { Interval = 100 };
    private string[] _previewShots = [];
    private int _shotIndex;
    private bool _rotatePreviewShots;
    private long _nextShot;
    private readonly System.Windows.Forms.Timer _previewTimer = new() { Interval = 350 };
    private GameDto? _hovered;
    private Rectangle _hoverBounds;

    private void ConfigureRelated()
    {
        Controls.Add(_previewInfo);
        void OpenRelated(GameDto game)
        {
            StopPreview();
            if (Shell is { } main) { main.OpenGameDetailPage(game.Id); return; }
            using var detail = ActivatorUtilities.CreateInstance<GameDetailForm>(_serviceProvider, game.Id);
            detail.ShowDialog(this);
        }
        _related.GameClicked += OpenRelated;
        _previewInfo.OpenGame += OpenRelated;
        _previewInfo.ToggleWish += async id => await ToggleWishlistAsync(id);
        _related.CellHovered += (game, rect) =>
        {
            if (game == null && _previewInfo.Visible && StillOnCard()) return;
            if (_hovered == game && _hoverBounds == rect) return;
            StopPreview();
            if (game is null) return;
            _hoverBounds = rect;
            _hovered = game;
            _previewTimer.Start();
        };
        _previewTimer.Tick += (_, _) =>
        {
            _previewTimer.Stop();
            if (_hovered is not { } game || !StillOnCard()) { StopPreview(); return; }
            _hint.Dismiss();
            _previewShots = GameMetadata.ReadStrings(game.ScreenshotsJson)
                .Select(SteamGameCard.ResolveImagePath).OfType<string>().Distinct().Take(5).ToArray();
            _previewInfo.ShowCard(game, _hoverBounds, _scroller.RectangleToScreen(_scroller.ClientRectangle),
                _wishedIds.Contains(game.Id), _cache);
            if (!_previewInfo.Visible) { StopPreview(); return; }
            _shotIndex = 0;
            NextPreviewShot();
            _previewWatch.Start();
            _rotatePreviewShots = false;
            _ = _preview.PlayAsync(_previewInfo, _previewInfo.MediaBounds, game, () => _rotatePreviewShots = true);
        };
        _previewWatch.Tick += (_, _) =>
        {
            if (!StillOnCard()) StopPreview();
            else if (_rotatePreviewShots && _previewShots.Length > 1 && Environment.TickCount64 >= _nextShot) NextPreviewShot();
        };
        VisibleChanged += (_, _) => StopPreview();
        _canvas.LocationChanged += (_, _) => StopPreview();
        _scroller.Scroll += (_, _) => StopPreview();
        _related.SizeChanged += (_, _) => StopPreview();
        _related.LocationChanged += (_, _) => StopPreview();
    }

    private bool StillOnCard() => Visible && _gallery == null &&
        (_previewInfo.Visible ? _previewInfo.RectangleToScreen(_previewInfo.ClientRectangle) : _hoverBounds).Contains(Cursor.Position)
        && _scroller.RectangleToScreen(_scroller.ClientRectangle).Contains(Cursor.Position)
        && TopLevelControl == ActiveForm;

    private void NextPreviewShot()
    {
        if (!_previewInfo.Visible || _previewShots.Length == 0) return;
        _ = _previewInfo.ShowPictureAsync(_cache, _previewShots[_shotIndex]);
        _shotIndex = (_shotIndex + 1) % _previewShots.Length;
        _nextShot = Environment.TickCount64 + 1800;
    }

    private void StopPreview()
    {
        if (_hovered == null) return;
        _previewTimer.Stop();
        _previewWatch.Stop();
        _previewInfo.Visible = false;
        _previewInfo.ClearPicture();
        _previewShots = [];
        _preview.Stop();
        _hovered = null;
    }
}
