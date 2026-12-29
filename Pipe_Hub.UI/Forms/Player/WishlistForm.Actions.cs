using Microsoft.Extensions.DependencyInjection;
using Pipe_Hub.BLL.Common;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

public partial class WishlistForm
{
    private async Task OpenDetailAsync(WishEntry entry)
    {
        if (_busy || entry.Game == null) return;
        SelectGame(entry.Id);
        if (Shell is { } main) main.OpenGameDetailPage(entry.Id);
        else await ShowPageAsync<GameDetailForm>(entry.Id);
    }

    private async Task ShowPageAsync<T>(params object[] args) where T : Form
    {
        using var form = ActivatorUtilities.CreateInstance<T>(_services, args);
        form.ShowDialog(this);
        if (!IsDisposed) await ReloadAsync();
    }

    private async Task OpenCartAsync()
    {
        if (_busy) return;
        if (Shell is { } main) main.OpenCartPage();
        else await ShowPageAsync<CartForm>();
    }

    private async Task ActAsync(WishEntry entry)
    {
        if (_busy) return;
        SelectGame(entry.Id);
        switch (entry.Action(DateTime.UtcNow))
        {
            case WishAction.Library:
                if (Shell is { } main) main.OpenLibraryPage(entry.Id);
                else
                {
                    using var library = ActivatorUtilities.CreateInstance<LibraryForm>(_services);
                    library.InitialGameId = entry.Id;
                    library.ShowDialog(this);
                    if (!IsDisposed) await ReloadAsync();
                }
                return;
            case WishAction.Order:
                if (Shell is { } shell) shell.OpenOrderHistoryPage();
                else await ShowPageAsync<OrderHistoryForm>();
                return;
            case WishAction.Cart:
                await OpenCartAsync();
                return;
            case WishAction.Add:
                break;
            default:
                return;
        }

        bool added = false;
        _busy = true;
        try
        {
            await this.RunSafeAsync(async () =>
            {
                var current = await _games.GetByIdAsync(entry.Id);
                if (IsDisposed) return;
                using var cart = ActivatorUtilities.CreateInstance<CartForm>(_services);
                added = await cart.AddGameAsync(current);
            });
        }
        finally { _busy = false; }
        if (IsDisposed) return;
        if (added) await OpenCartAsync();
        else await ReloadAsync();
    }

    private async Task RemoveAsync(WishEntry entry)
    {
        if (_busy) return;
        _busy = true;
        try
        {
            await this.RunSafeAsync(async () =>
            {
                var result = await _wishlist.RemoveAsync(entry.Id);
                if (IsDisposed) return;
                if (!result.IsSuccess) throw new AppException(result.ErrorMessage ?? "Không thể gỡ game khỏi Yêu thích.");
                int scroll = -_list.AutoScrollPosition.Y;
                _entries.Remove(entry);
                Render(scroll);
            });
        }
        finally { _busy = false; }
    }
}
