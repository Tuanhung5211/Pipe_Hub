using Microsoft.EntityFrameworkCore;
using Pipe_Hub.BLL.Common;
using Pipe_Hub.BLL.Services;
using Pipe_Hub.DAL.Entities;
using Pipe_Hub.DAL.Enums;
using Xunit;

namespace Pipe_Hub.Tests.Services;

public partial class CheckoutProfileWalletTests
{
    private MarketService Market() => new(_factory, _currentUser);
    private InGameItemService Items() => new(_factory, _currentUser, _logService);

    private async Task<(int Item, int Other)> PrepareMarket(bool otherOwns = true)
    {
        await PublisherBuildsAsync();
        var item = (await Items().CreateItemAsync(_gameIds[0], "Huy hiệu", 12500, "Vật phẩm thử")).Data!;
        Buyer();
        var cart = CreateCartService();
        Assert.True((await cart.AddAsync(_gameIds[0])).IsSuccess);
        Assert.True((await cart.CheckoutAsync("wallet", true)).IsSuccess);
        Assert.True((await Items().PurchaseAsync(item.Id, 12500)).IsSuccess);

        await using var db = _factory.CreateDbContext();
        var other = new User
        {
            Username = "other", Email = "other@test.local", FullName = "Other", PasswordHash = "ignored",
            RoleId = await db.Roles.Where(r => r.Name == "Player").Select(r => r.Id).SingleAsync(),
            Wallet = new Wallet { Balance = 200000 }
        };
        db.Users.Add(other);
        await db.SaveChangesAsync();
        if (otherOwns)
        {
            Other(other.Id);
            Assert.True((await cart.AddAsync(_gameIds[0])).IsSuccess);
            Assert.True((await cart.CheckoutAsync("wallet", true)).IsSuccess);
            Buyer();
        }
        return (item.Id, other.Id);
    }

    private void Other(int id) => _currentUser.SetUser(id, "other", "Other", "Player");

    [Fact]
    public async Task Market_TransferOnce_CreditsSeller_PreservesPrimarySales_AndAllowsResale()
    {
        var (item, other) = await PrepareMarket();
        var service = Market();
        Assert.True((await service.ListAsync(item, 17000)).IsSuccess);
        var snapshot = await service.ReadAsync();
        var listing = Assert.Single(snapshot.Listings);
        Assert.Equal(1, Assert.Single(snapshot.Items).ListedQuantity);
        Assert.False((await service.ListAsync(item, 15000)).IsSuccess);
        Assert.False((await service.BuyAsync(listing.Id, listing.Price)).IsSuccess);
        Other(other);
        Assert.False((await service.CancelAsync(listing.Id)).IsSuccess);
        Assert.False((await service.BuyAsync(listing.Id, 1)).IsSuccess);
        Assert.True((await service.BuyAsync(listing.Id, listing.Price)).IsSuccess);
        Assert.False((await service.BuyAsync(listing.Id, listing.Price)).IsSuccess);
        Assert.Equal(83000, (await service.ReadAsync()).Balance);
        Assert.Equal(1, Assert.Single(await Items().GetStoreItemsAsync(_gameIds[0])).OwnedQuantity);
        Assert.True((await service.ListAsync(item, 18000)).IsSuccess);
        Buyer();
        Assert.Equal(904500, (await service.ReadAsync()).Balance);
        Assert.Equal(0, Assert.Single(await Items().GetStoreItemsAsync(_gameIds[0])).OwnedQuantity);
        Assert.False((await service.CancelAsync(listing.Id)).IsSuccess);
        await using var db = _factory.CreateDbContext();
        Assert.Single(await db.InGameItemSales.ToListAsync());
        var records = await db.Transactions.Where(t => t.Type == TransactionType.MarketPurchase ||
            t.Type == TransactionType.MarketSale).ToListAsync();
        Assert.Equal(2, records.Count);
        Assert.Equal(0m, records.Sum(r => r.Amount));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Market_InsufficientBalanceOrMissingGame_RollsBackAndSellerCanCancel(bool owns)
    {
        var (item, other) = await PrepareMarket(owns);
        var service = Market();
        var price = owns ? 100001 : 1000;
        Assert.True((await service.ListAsync(item, price)).IsSuccess);
        Other(other);
        var listing = Assert.Single((await service.ReadAsync()).Listings);
        Assert.Equal(owns, listing.OwnGame);
        Assert.Equal(!owns, Assert.Single((await service.ReadAsync()).Items).RequiresGame);
        if (!owns) Assert.False((await Items().PurchaseAsync(item, 12500)).IsSuccess);
        Assert.False((await service.BuyAsync(listing.Id, price)).IsSuccess);
        Assert.Equal(owns ? 100000 : 200000, (await service.ReadAsync()).Balance);
        Buyer();
        Assert.True((await service.CancelAsync(listing.Id)).IsSuccess);
        Assert.False((await service.CancelAsync(listing.Id)).IsSuccess);
        Assert.Equal(0, Assert.Single((await service.ReadAsync()).Items).ListedQuantity);
        Assert.True((await service.ListAsync(item, 29000)).IsSuccess);
        Other(other);
        Assert.False((await service.BuyAsync(listing.Id, price)).IsSuccess);
        Assert.Single((await service.ReadAsync()).Listings);
    }

    [Fact]
    public async Task Market_RejectsInvalidOffersAndRemovedItems()
    {
        var (item, other) = await PrepareMarket();
        var service = Market();
        foreach (var price in new[] { -1m, 0m, 1.5m, 1000000001m })
            Assert.False((await service.ListAsync(item, price)).IsSuccess);
        Other(other);
        Assert.False((await service.ListAsync(item, 500)).IsSuccess);
        Buyer();
        Assert.True((await service.ListAsync(item, 2500)).IsSuccess);
        var id = Assert.Single((await service.ReadAsync()).Listings).Id;
        await PublisherBuildsAsync();
        Assert.True((await Items().DeleteItemAsync(item)).IsSuccess);
        Other(other);
        Assert.Empty((await service.ReadAsync()).Listings);
        Assert.False((await service.BuyAsync(id, 2500)).IsSuccess);
        Buyer();
        Assert.True((await service.CancelAsync(id)).IsSuccess);
        Assert.False((await service.ListAsync(item, 10)).IsSuccess);
        _currentUser.SetUser(_userId, "admin", "Admin", "Admin");
        await Assert.ThrowsAsync<AppException>(() => service.ReadAsync());
    }
}
