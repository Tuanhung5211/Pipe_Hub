using Microsoft.Extensions.DependencyInjection;
using Pipe_Hub.BLL.Common;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;

namespace Pipe_Hub.UI.Forms.Player;

public partial class CartForm
{
    public async Task<bool> AddGameAsync(GameDto game)
    {
        if (game.HasPendingOrder)
        {
            MessageBox.Show("Game đã có trong đơn chờ thanh toán.",
                "Giỏ hàng", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return false;
        }
        var result = await _cartService.AddAsync(game.Id);
        if (result.IsSuccess) return true;
        MessageBox.Show(result.ErrorMessage ?? "Không thể thêm game vào giỏ.", "Giỏ hàng",
            MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return false;
    }

    private async Task RemoveAsync(int id, bool save)
    {
        if (save)
        {
            var wishlist = _services.GetRequiredService<IWishlistService>();
            if (!await wishlist.IsInWishlistAsync(id))
            {
                var added = await wishlist.AddAsync(id);
                if (!added.IsSuccess) throw new AppException(added.ErrorMessage ?? "Không thể lưu game vào Yêu thích.");
            }
        }
        var result = await _cartService.RemoveAsync(id);
        if (IsDisposed) return;
        await ReloadAsync();
        if (!result.IsSuccess) throw new AppException(result.ErrorMessage ?? "Không thể xóa game khỏi giỏ.");
    }

    private async Task ClearCartAsync()
    {
        if (_items.Count == 0 || MessageBox.Show(this, $"Xóa tất cả {_items.Count} game khỏi giỏ hàng?",
                "Xác nhận xóa", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        try
        {
            foreach (var item in _items)
            {
                var result = await _cartService.RemoveAsync(item.GameId);
                if (!result.IsSuccess) throw new AppException(result.ErrorMessage ?? "Không thể xóa game khỏi giỏ.");
            }
        }
        finally { if (!IsDisposed) await ReloadAsync(); }
    }

    private async Task CheckoutAsync()
    {
        var previous = _items.ToArray();
        await ReloadAsync();
        if (IsDisposed || _items.Count == 0 || _issues.Count > 0) return;
        if (!_items.SequenceEqual(previous))
        {
            _notice.Text = "Giỏ hàng hoặc giá bán đã thay đổi. Vui lòng kiểm tra lại trước khi thanh toán.";
            _notice.Visible = true;
            Fit();
            return;
        }

        using var checkout = ActivatorUtilities.CreateInstance<CheckoutForm>(_services, _items.ToList());
        bool completed = checkout.ShowDialog(this) == DialogResult.OK;
        if (IsDisposed) return;
        if (completed && Shell is { } main)
        {
            await main.LoadWalletBalanceAsync();
            if (IsDisposed) return;
            if (checkout.Receipt?.IsCompleted == true) main.OpenLibraryPage(previous[0].GameId);
            else main.OpenOrderHistoryPage();
            return;
        }
        await ReloadAsync();
        if (completed && !IsDisposed) await LoadSuggestionsAsync();
    }

    private void OpenDetail(int id)
    {
        if (_busy || (_items.Any(i => i.GameId == id) && !_details.ContainsKey(id))) return;
        ShowPage<GameDetailForm>(id);
    }

    private void Store()
    {
        if (Shell is { } main) main.OpenStorefrontPage();
        else Close();
    }

    private void OpenWallet()
    {
        if (Shell is { } main) main.OpenWalletPage();
        else ShowPage<WalletForm>();
    }

    private void OpenOrders()
    {
        if (Shell is { } main) main.OpenOrderHistoryPage();
        else ShowPage<OrderHistoryForm>();
    }

    private void OpenWishlist()
    {
        if (Shell is { } main) main.OpenWishlistPage();
        else ShowPage<WishlistForm>();
    }

    private void ShowPage<TForm>(params object[] args) where TForm : Form
    {
        using var page = ActivatorUtilities.CreateInstance<TForm>(_services, args);
        page.ShowDialog(this);
        if (!IsDisposed) _ = RunAsync(ReloadAsync);
    }
}
