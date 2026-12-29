using Microsoft.Extensions.DependencyInjection;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

public partial class GameDetailForm
{
    private async void BtnBuy_Click(object? sender, EventArgs e)
    {
        var confirm = MessageBox.Show(
            _displayedPrice == 0
                ? "Thêm game miễn phí này vào thư viện?" : $"Mua game này với giá {_displayedPrice:N0} đ bằng ví?",
            "Xác nhận mua",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);

        if (confirm != DialogResult.Yes) return;

        await this.RunSafeAsync(async () =>
        {
            try
            {
                _btnBuy.Enabled = false;
                _btnBuy.Text = "Đang xử lý...";

                var result = await _orderService.PurchaseAsync(_gameId, expectedPrice: _displayedPrice);
                if (IsDisposed) return;

                if (!result.IsSuccess)
                {
                    MessageBox.Show(
                        result.ErrorMessage ?? "Mua game thất bại.",
                        "Mua game",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    await LoadDataAsync();
                    return;
                }

                var order = result.Data!;
                var key = order.GameKeys.FirstOrDefault() ?? "(không có key)";

                MessageBox.Show(
                    $"Mua game thành công!\n\n" +
                    $"Mã đơn: {order.OrderCode}\n" +
                    $"Tổng tiền: {order.TotalAmount:N0} đ\n\n" +
                    $"Key của bạn:\n{key}\n\n" +
                    $"Key đã được lưu vào thư viện của bạn.",
                    "Mua thành công",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);

                if (Shell is { } main) await main.LoadWalletBalanceAsync();
                if (IsDisposed) return;
                _btnBuy.Text = "Đã mua";
                _btnBuy.Enabled = false;

                await LoadDataAsync();
            }
            finally
            {
                if (_btnBuy.Enabled == false && _btnBuy.Text == "Đang xử lý...")
                {
                    _btnBuy.Text = "Mua ngay";
                    _btnBuy.Enabled = true;
                }
            }
        });
    }

    private void BtnAiCheck_Click(object? sender, EventArgs e)
    {
        using var aiForm = ActivatorUtilities.CreateInstance<Pipe_Hub.UI.Forms.Shared.AiSpecsForm>(_serviceProvider);
        aiForm.GameIdToCheck = _gameId;
        aiForm.ShowDialog(this);
    }

    private void BtnTrailer_Click(object? sender, EventArgs e)
    {
        CloseInlineTrailer();
        using var trailerForm = new TrailerForm(
            _currentGame?.Title ?? Text,
            _currentGame?.TrailerUrl,
            _currentGame?.CoverImagePath);
        trailerForm.ShowDialog(this);
    }

    private void UpdateWishlistButton()
    {
        _wishlistLink.SetCount(_wishlistCount);
        _btnWishlist.Text = _isWishlisted ? "♥ Đã yêu thích" : "♡ Yêu thích";
    }

    private async void BtnWishlist_Click(object? sender, EventArgs e) => await ToggleWishlistAsync(_gameId);

    private async Task ToggleWishlistAsync(int id)
    {
        if (_changingWishlist) return;
        _changingWishlist = true;
        try
        {
            await this.RunSafeAsync(async () =>
            {
                bool remove = _wishedIds.Contains(id);
                var result = remove ? await _wishlistService.RemoveAsync(id) : await _wishlistService.AddAsync(id);
                if (IsDisposed || Disposing) return;
                if (!result.IsSuccess)
                {
                    MessageBox.Show(result.ErrorMessage ?? "Không cập nhật được danh sách yêu thích.",
                        "Yêu thích", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (remove) _wishedIds.Remove(id);
                else _wishedIds.Add(id);
                _isWishlisted = _wishedIds.Contains(_gameId);
                _wishlistCount = _wishedIds.Count;
                _previewInfo.SetWished(id, !remove);
                UpdateWishlistButton();
            });
        }
        finally { _changingWishlist = false; }
    }

    private async void BtnAddCart_Click(object? sender, EventArgs e)
    {
        if (_currentGame is not { } game) return;
        if (game.HasPendingOrder) { Shell?.OpenOrderHistoryPage(); return; }
        _btnAddCart.Enabled = false;
        try
        {
            await this.RunSafeAsync(async () =>
            {
                using var cart = ActivatorUtilities.CreateInstance<CartForm>(_serviceProvider);
                if (!_inCart && !await cart.AddGameAsync(game)) return;
                if (IsDisposed) return;
                if (Shell is { } main) { main.OpenCartPage(); return; }
                cart.ShowDialog(this);
                if (!IsDisposed) await LoadDataAsync();
            });
        }
        finally
        {
            if (!IsDisposed && !_hasPurchased && ReferenceEquals(game, _currentGame))
                _btnAddCart.Enabled = true;
        }
    }
}
