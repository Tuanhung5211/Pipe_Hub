using Microsoft.EntityFrameworkCore;
using Pipe_Hub.BLL.Common;
using Xunit;
using Pipe_Hub.BLL.Reports;
using Pipe_Hub.BLL.Services;
using Pipe_Hub.DAL.Enums;

namespace Pipe_Hub.Tests.Services;

public partial class CheckoutProfileWalletTests
{
    private void Buyer() => _currentUser.SetUser(_userId, "checkoutuser", "Checkout User", "Player");

    [Fact]
    public async Task ItemPurchase_DebitsOnce_SeparatesRevenue_AndRetainsOwnedItemsAfterRemoval()
    {
        var items = new InGameItemService(_factory, _currentUser, _logService);
        var reports = new ReportService(_factory, _currentUser);
        var game = _gameIds[0];
        await PublisherBuildsAsync();
        var skin = (await items.CreateItemAsync(game, "Sao", 12500, "Áo xanh")).Data!;
        Buyer();
        Assert.Empty(await items.GetStoreItemsAsync(game));
        Assert.False((await items.PurchaseAsync(skin.Id, skin.Price)).IsSuccess);
        var cart = CreateCartService();
        Assert.True((await cart.AddAsync(game)).IsSuccess);
        Assert.True((await cart.CheckoutAsync("wallet", true)).IsSuccess);
        Assert.False((await items.PurchaseAsync(skin.Id, 1)).IsSuccess);
        Assert.True((await items.PurchaseAsync(skin.Id, skin.Price)).IsSuccess);
        await using var db = _factory.CreateDbContext();
        Assert.Equal(887500, (await db.Wallets.SingleAsync()).Balance);
        Assert.Equal(2, await db.Transactions.CountAsync(t => t.Type == TransactionType.Purchase));
        Assert.Equal(1, Assert.Single(await items.GetStoreItemsAsync(game)).OwnedQuantity);
        await Assert.ThrowsAsync<AppException>(() => items.GetSalesAsync());
        await PublisherBuildsAsync();
        Assert.True((await items.UpdateItemAsync(skin.Id, skin.Name, 950000, null)).IsSuccess);
        Buyer();
        Assert.False((await items.PurchaseAsync(skin.Id, 950000)).IsSuccess);
        await PublisherBuildsAsync();
        Assert.True((await items.DeleteItemAsync(skin.Id)).IsSuccess);
        var sale = Assert.Single(await items.GetSalesAsync());
        Assert.Equal(12500, sale.Subtotal);
        Assert.Empty(await items.GetSalesAsync(to: sale.SoldAt.AddSeconds(-1)));
        Assert.Empty(await items.GetSalesAsync(from: sale.SoldAt.AddSeconds(1)));
        var row = RevenueRow.FromInGameItemSale(sale);
        Assert.Equal("Vật phẩm", row.Kind);
        Assert.Contains(skin.Name, row.GameTitle);
        var monthly = await reports.GetRevenueByMonthAsync();
        Assert.Equal(100000, monthly.Sum(r => r.GameRevenue));
        Assert.Equal(12500, monthly.Sum(r => r.ItemRevenue));
        Admin();
        Assert.Equal(112500, (await reports.GetRevenueByMonthAsync()).Sum(r => r.TotalRevenue));
        Assert.Single(await items.GetSalesAsync());
        Buyer();
        Assert.False((await items.PurchaseAsync(skin.Id, 950000)).IsSuccess);
        Assert.True(Assert.Single(await items.GetStoreItemsAsync(game)).IsDeleted);
        Assert.Equal(1, await db.InGameItemSales.CountAsync());
    }

    [Fact]
    public async Task Items_RequireOwner_AndRestrictOtherPublishersReports()
    {
        var items = new InGameItemService(_factory, _currentUser, _logService);
        await Assert.ThrowsAsync<AppException>(() => items.GetItemsAsync());
        await PublisherBuildsAsync();
        int game = _gameIds[0];
        Assert.False((await items.CreateItemAsync(game, "Vé", 0.25m, null)).IsSuccess);
        var item = (await items.CreateItemAsync(game, "Vé", 20000, null)).Data!;
        Buyer();
        var cart = CreateCartService();
        await cart.AddAsync(game);
        await cart.CheckoutAsync("wallet", true);
        Assert.True((await items.PurchaseAsync(item.Id, item.Price)).IsSuccess);
        _currentUser.SetUser(999, "other", "Other", "Publisher");
        Assert.Empty(await items.GetItemsAsync(game));
        Assert.Empty(await items.GetSalesAsync());
        Assert.Empty(await new ReportService(_factory, _currentUser).GetRevenueByMonthAsync());
        Assert.False((await items.CreateItemAsync(game, "Giáp", 1, null)).IsSuccess);
        Assert.False((await items.UpdateItemAsync(item.Id, "Giáp", 1, null)).IsSuccess);
        Assert.False((await items.DeleteItemAsync(item.Id)).IsSuccess);
    }

    [Fact]
    public async Task RevokedPublisher_CannotReleaseUsingOldSessionOrSchedule()
    {
        var builds = await PublisherBuildsAsync();
        int game = _gameIds[0];
        int publisher = _currentUser.UserId!.Value;
        var draft = (await builds.CreateBuildAsync(game, "1", "Stable", "Notes", null)).Data!;
        await using var db = _factory.CreateDbContext();
        var playerRole = await db.Roles.SingleAsync(r => r.Name == "Player");
        await db.Users.Where(u => u.Id == publisher).ExecuteUpdateAsync(s => s.SetProperty(u => u.RoleId, playerRole.Id));
        Assert.False((await builds.PublishAsync(draft.Id, draft.UpdatedAt)).IsSuccess);
        await db.GameBuilds.Where(b => b.Id == draft.Id).ExecuteUpdateAsync(s => s.SetProperty(b => b.ScheduledAt, DateTime.UtcNow.AddDays(-1)));
        await builds.ReleaseDueAsync();
        Assert.Empty(await builds.GetPublicReleasesAsync(game));
    }

    [Fact]
    public async Task AdminManagement_HasStockAndDoesNotDiscloseOtherGamesToPublisher()
    {
        var games = new GameService(_factory, _currentUser, _logService);
        Admin();
        var rows = await games.GetManagedGamesAsync();
        Assert.Equal(_gameIds.Count, rows.Count);
        Assert.All(rows, r => Assert.Equal(1, r.AvailableKeys));
        await PublisherBuildsAsync();
        await Assert.ThrowsAsync<AppException>(() => games.GetManagedGamesAsync());
    }

    [Theory]
    [InlineData("Admin")]
    [InlineData("Player")]
    public async Task OnlyPublisherRoleMaySubmitOrPublish(string role)
    {
        var builds = await PublisherBuildsAsync();
        _currentUser.SetUser(_currentUser.UserId!.Value, "other", "Other", role, true);
        var games = new GameService(_factory, _currentUser, _logService);
        await Assert.ThrowsAsync<AppException>(() => games.CreateAsync("Demo", 50000, "Test"));
        await Assert.ThrowsAsync<AppException>(() => games.SubmitForApprovalAsync(_gameIds[0]));
        await Assert.ThrowsAsync<AppException>(() => builds.CreateBuildAsync(_gameIds[0], "1", "Stable", "Notes", null));
        Assert.False(_currentUser.HasPublisherAccess);
    }
}
