using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Pipe_Hub.BLL.Common;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.BLL.Security;
using Pipe_Hub.BLL.Services;
using Pipe_Hub.DAL.Data;
using Pipe_Hub.DAL.Entities;
using Pipe_Hub.DAL.Enums;
using Xunit;

namespace Pipe_Hub.Tests.Services;

/// <summary>
/// Test T11 Bước 3 trên DB SQLite tạm (không đụng DB mẫu):
/// thanh toán giỏ 3 game (số dư giảm đúng tổng, game vào Thư viện qua đơn Completed),
/// không đủ số dư, tạo yêu cầu nạp Pending, lưu hồ sơ người dùng.
/// </summary>
public partial class CheckoutProfileWalletTests : IAsyncLifetime
{
    private SqliteConnection _connection = null!;
    private IDbContextFactory<PipeHubDbContext> _factory = null!;
    private CurrentUserContext _currentUser = null!;
    private ILogService _logService = null!;

    private int _userId;
    private readonly List<int> _gameIds = new();

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        await _connection.OpenAsync();

        var options = new DbContextOptionsBuilder<PipeHubDbContext>()
            .UseSqlite(_connection)
            .Options;
        _factory = new TestDbContextFactory(options);

        await using (var ctx = _factory.CreateDbContext())
        {
            await ctx.Database.EnsureCreatedAsync();

            var playerRole = new Role { Name = "Player" };
            var publisherRole = new Role { Name = "Publisher" };
            ctx.Roles.AddRange(playerRole, publisherRole);
            await ctx.SaveChangesAsync();

            var user = new User
            {
                Username = "checkoutuser",
                Email = "checkout@test.local",
                PasswordHash = PasswordHasher.Hash("User@123"),
                FullName = "Checkout User",
                Country = "Vietnam",
                RoleId = playerRole.Id,
                IsActive = true
            };
            ctx.Users.Add(user);
            await ctx.SaveChangesAsync();
            _userId = user.Id;

            ctx.Wallets.Add(new Wallet { UserId = user.Id, Balance = 1_000_000m });

            var publisher = new User
            {
                Username = "checkoutpub",
                Email = "checkoutpub@test.local",
                PasswordHash = "ignored",
                FullName = "Checkout Publisher",
                RoleId = publisherRole.Id,
                IsActive = true
            };
            ctx.Users.Add(publisher);
            await ctx.SaveChangesAsync();

            var prices = new[] { 100_000m, 200_000m, 300_000m };
            for (var i = 0; i < prices.Length; i++)
            {
                var game = new Game
                {
                    Title = $"Checkout Game {i + 1}",
                    Description = "Game for checkout test",
                    Price = prices[i],
                    Status = GameStatus.Approved,
                    PublisherId = publisher.Id,
                    IsDeleted = false
                };
                ctx.Games.Add(game);
                await ctx.SaveChangesAsync();
                _gameIds.Add(game.Id);

                ctx.GameKeys.Add(new GameKey
                {
                    Key = $"CHECKOUT-{i + 1:0000}-KEY",
                    Status = KeyStatus.Available,
                    GameId = game.Id
                });
                await ctx.SaveChangesAsync();
            }
        }

        _currentUser = new CurrentUserContext();
        _currentUser.SetUser(_userId, "checkoutuser", "Checkout User", "Player");
        _logService = Substitute.For<ILogService>();
    }

    public async Task DisposeAsync()
    {
        await _connection.DisposeAsync();
    }

    private OrderService Orders() => new(_factory, _currentUser, _logService, Substitute.For<IEmailService>());
    private void Admin() => _currentUser.SetUser(99, "manager", "Manager", "Admin");

    private CartService DemoCart() => new(_factory, _currentUser, _logService, demo:
        DemoPayments.ForLocalDatabase(@"Server=(localdb)\MSSQLLocalDB;Database=PipeHubDemoDb;Trusted_Connection=True"));

    [Theory]
    [InlineData(@"Server=(localdb)\MSSQLLocalDB;Database=PipeHubDb;Trusted_Connection=True")]
    [InlineData("Server=sql.example;Database=PipeHubDemoDb;Trusted_Connection=True")]
    [InlineData(@"Server=(localdb)\MSSQLLocalDB;Database=PipeHubDemoDb;Trusted_Connection=True;AttachDbFilename=C:\other.mdf")]
    public void DemoPayments_RejectsOtherDatabases(string connection) =>
        Assert.Throws<InvalidOperationException>(() => DemoPayments.ForLocalDatabase(connection));

    [Fact]
    public async Task DemoQr_RequiresDemoAndConfirmedCart_GrantsEachGameOnceWithoutCharging()
    {
        var cart = DemoCart();
        foreach (int id in _gameIds.Take(2)) Assert.True((await cart.AddAsync(id)).IsSuccess);
        var expected = await cart.GetAsync();
        Assert.False((await CreateCartService().CheckoutAsync(DemoPayments.Method, false, expected)).IsSuccess);
        Assert.False((await cart.CheckoutAsync(DemoPayments.Method, true, expected)).IsSuccess);
        Assert.False((await cart.CheckoutAsync(DemoPayments.Method, false)).IsSuccess);
        var result = await cart.CheckoutAsync(DemoPayments.Method, false, expected);
        Assert.True(result.IsSuccess, result.ErrorMessage);
        Assert.True(result.Data!.IsCompleted);
        Assert.Equal(0m, result.Data.WalletApplied);
        Assert.Equal(0m, result.Data.Remaining);
        Assert.False((await cart.CheckoutAsync(DemoPayments.Method, false, expected)).IsSuccess);
        await using var db = _factory.CreateDbContext();
        var order = await db.Orders.SingleAsync();
        Assert.Equal(DemoPayments.Method, order.PaymentMethod);
        Assert.Equal(OrderStatus.Completed, order.Status);
        Assert.Equal(_userId, order.UserId);
        Assert.Equal(2, await db.GameKeys.CountAsync(k => k.OrderId == order.Id && k.Status == KeyStatus.Activated));
        Assert.Empty(await db.Transactions.ToListAsync());
        Assert.Equal(1_000_000m, (await db.Wallets.SingleAsync()).Balance);
        Assert.Empty(await cart.GetAsync());
    }

    [Fact]
    public async Task DemoQr_DoesNotGrantAfterPriceChange_ButGrantsWithoutKeyStock()
    {
        var cart = DemoCart();
        foreach (int id in _gameIds.Take(2)) Assert.True((await cart.AddAsync(id)).IsSuccess);
        var expected = await cart.GetAsync();
        await using var db = _factory.CreateDbContext();
        await db.Games.Where(x => x.Id == _gameIds[1]).ExecuteUpdateAsync(s => s.SetProperty(x => x.Price, 7m));
        Assert.False((await cart.CheckoutAsync(DemoPayments.Method, false, expected)).IsSuccess);
        await db.Games.Where(x => x.Id == _gameIds[1]).ExecuteUpdateAsync(s => s.SetProperty(x => x.Price, 200_000m));
        // Không còn mã key nhưng vẫn mua được như Steam (chỉ 1 mã được gắn cho game còn mã).
        await db.GameKeys.Where(x => x.GameId == _gameIds[1]).ExecuteDeleteAsync();
        var result = await cart.CheckoutAsync(DemoPayments.Method, false, expected);
        Assert.True(result.IsSuccess, result.ErrorMessage);
        Assert.Single(await db.GameKeys.Where(x => x.OrderId != null).ToListAsync());
        Assert.Empty(await cart.GetAsync());
    }

    private async Task<int> PendingOrder()
    {
        var cart = CreateCartService();
        foreach (int id in _gameIds.Take(2)) Assert.True((await cart.AddAsync(id)).IsSuccess);
        var result = await cart.CheckoutAsync("vietqr", false);
        Assert.True(result.IsSuccess, result.ErrorMessage);
        return Assert.Single(await Orders().GetMyOrdersAsync()).Id;
    }

    [Fact]
    public async Task VietQr_OnlyAdminConfirmsOnce_KeysButNoWalletDebit()
    {
        var id = await PendingOrder();
        var service = Orders();
        Assert.False((await service.ResolveVietQrAsync(id, VietQrDecision.Confirm)).IsSuccess);
        Admin();
        var result = await service.ResolveVietQrAsync(id, VietQrDecision.Confirm);
        Assert.True(result.IsSuccess, result.ErrorMessage);
        Assert.False((await service.ResolveVietQrAsync(id, VietQrDecision.Confirm)).IsSuccess);
        await using var db = _factory.CreateDbContext();
        Assert.Equal(OrderStatus.Completed, (await db.Orders.SingleAsync()).Status);
        Assert.Equal(2, await db.GameKeys.CountAsync(k => k.OrderId == id && k.Status == KeyStatus.Activated));
        Assert.Equal(1_000_000m, (await db.Wallets.SingleAsync()).Balance);
        var payment = await db.Transactions.SingleAsync();
        Assert.Null(payment.WalletId);
        Assert.Equal(-300_000m, payment.Amount);
    }

    [Fact]
    public async Task VietQr_WhenSecondGameHasNoKey_StillCompletesOrder()
    {
        var id = await PendingOrder();
        Admin();
        await using var db = _factory.CreateDbContext();
        await db.GameKeys.Where(k => k.GameId == _gameIds[1]).ExecuteDeleteAsync();
        var result = await Orders().ResolveVietQrAsync(id, VietQrDecision.Confirm);
        Assert.True(result.IsSuccess, result.ErrorMessage);
        Assert.Equal(OrderStatus.Completed, (await db.Orders.SingleAsync()).Status);
        Assert.Single(await db.GameKeys.Where(k => k.OrderId == id).ToListAsync());
        Assert.Single(await db.Transactions.ToListAsync());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task VietQr_OnlyOwnerCancels_OnlyAdminRejectsWithReason(bool cancel)
    {
        var id = await PendingOrder();
        var service = Orders();
        _currentUser.SetUser(45, "other", "Other", "Player");
        Assert.False((await service.ResolveVietQrAsync(id, VietQrDecision.Cancel)).IsSuccess);
        Assert.False((await service.ResolveVietQrAsync(id, VietQrDecision.Reject, "Sai số tiền")).IsSuccess);
        if (cancel)
        {
            _currentUser.SetUser(_userId, "checkoutuser", "Checkout User", "Player");
            Assert.True((await service.ResolveVietQrAsync(id, VietQrDecision.Cancel)).IsSuccess);
        }
        else
        {
            Admin();
            Assert.False((await service.ResolveVietQrAsync(id, VietQrDecision.Reject)).IsSuccess);
            Assert.True((await service.ResolveVietQrAsync(id, VietQrDecision.Reject, "Sai số tiền")).IsSuccess);
        }
        Admin();
        Assert.False((await service.ResolveVietQrAsync(id, VietQrDecision.Confirm)).IsSuccess);
        var order = Assert.Single(await service.GetAllOrdersAsync());
        Assert.Equal(cancel ? "Cancelled" : "Rejected", order.Status);
        if (!cancel) Assert.Contains("Sai số tiền", order.Note);
        Assert.Empty(order.GameKeys);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Archive_RestoresPreviousLockAndPreservesOrders(bool active)
    {
        await PendingOrder();
        var service = new UserManagementService(_factory, _currentUser, _logService);
        await Assert.ThrowsAsync<AppException>(() => service.SetDeletedAsync(_userId, true));
        Admin();
        Assert.False((await service.SetDeletedAsync(99, true)).IsSuccess);
        if (!active) Assert.True((await service.SetActiveStatusAsync(_userId, false)).IsSuccess);
        Assert.True((await service.SetDeletedAsync(_userId, true)).IsSuccess);
        Assert.False((await service.SetDeletedAsync(_userId, true)).IsSuccess);
        Assert.DoesNotContain(await service.GetAllUsersAsync(), u => u.Id == _userId);
        Assert.Equal(_userId, Assert.Single(await service.GetAllUsersAsync(true)).Id);
        var auth = new AuthService(_factory, _logService, _currentUser);
        var login = new LoginRequestDto { Username = "checkoutuser", Password = "User@123" };
        Assert.False((await auth.LoginAsync(login)).IsSuccess);
        Assert.True((await service.SetDeletedAsync(_userId, false)).IsSuccess);
        Assert.Equal(active, (await auth.LoginAsync(login)).IsSuccess);
        await using var db = _factory.CreateDbContext();
        Assert.Equal(1_000_000m, (await db.Wallets.SingleAsync()).Balance);
        Assert.Equal(_userId, (await db.Orders.SingleAsync()).UserId);
    }

    private async Task<BuildService> PublisherBuildsAsync()
    {
        await using var db = _factory.CreateDbContext();
        var publisherId = await db.Users.Where(u => u.Username == "checkoutpub").Select(u => u.Id).SingleAsync();
        _currentUser.SetUser(publisherId, "checkoutpub", "Publisher", "Publisher");
        return new BuildService(_factory, _currentUser, _logService);
    }

    [Fact]
    public async Task Release_RequiresApprovalAndNeverExposesDraftBetaOrInternalPath()
    {
        var builds = await PublisherBuildsAsync();
        var games = new GameService(_factory, _currentUser, _logService);
        int id = (await games.CreateAsync("Demo release", 0, "Demo")).Data!.Id;
        var draft = (await builds.CreateBuildAsync(id, "1.0", "Stable", "First release", "internal.zip")).Data!;
        Assert.Null(draft.ReleasedAt);
        Assert.Empty(await builds.GetPublicReleasesAsync(id));
        Assert.False((await builds.PublishAsync(draft.Id, null)).IsSuccess);
        Assert.True((await games.SubmitForApprovalAsync(id)).IsSuccess);
        Assert.False((await builds.PublishAsync(draft.Id, null)).IsSuccess);
        Admin();
        Assert.True((await games.ApproveAsync(id)).IsSuccess);
        await PublisherBuildsAsync();
        var beta = (await builds.CreateBuildAsync(id, "1.0", "Beta", "Private", null)).Data!;
        Assert.False((await builds.PublishAsync(beta.Id, null)).IsSuccess);
        Assert.True((await builds.PublishAsync(draft.Id, draft.UpdatedAt)).IsSuccess);
        Assert.False((await builds.PublishAsync(draft.Id, null)).IsSuccess);
        Assert.False((await builds.UpdateBuildAsync(draft.Id, "changed", "Beta", null, null)).IsSuccess);
        Assert.False((await builds.DeleteBuildAsync(draft.Id)).IsSuccess);
        _currentUser.SetUser(_userId, "checkoutuser", "Checkout User", "Player");
        var release = Assert.Single(await builds.GetPublicReleasesAsync(id));
        Assert.Equal("First release", release.PatchNotes);
        Assert.Null(release.FilePath);
        Assert.NotNull(release.ReleasedAt);
        Assert.False(string.IsNullOrWhiteSpace((await games.GetByIdAsync(id)).ReleaseDate));
        await Assert.ThrowsAsync<AppException>(() => builds.GetBuildsByGameAsync(id));
    }

    [Fact]
    public async Task Release_RejectsStaleOrForeignDraftAndInvalidFields()
    {
        var builds = await PublisherBuildsAsync();
        int game = _gameIds[0];
        Assert.False((await builds.CreateBuildAsync(game, "1", "99", null, null)).IsSuccess);
        Assert.False((await builds.CreateBuildAsync(game, "1", "Stable", new string('a', 4001), null)).IsSuccess);
        var draft = (await builds.CreateBuildAsync(game, "1A", "Stable", "", null)).Data!;
        Assert.False((await builds.CreateBuildAsync(game, " 1a ", "Stable", null, null)).IsSuccess);
        Assert.False((await builds.PublishAsync(draft.Id, null)).IsSuccess);
        Assert.True((await builds.UpdateBuildAsync(draft.Id, "1A", "Stable", "New", null)).IsSuccess);
        Assert.False((await builds.PublishAsync(draft.Id, null)).IsSuccess);
        var current = Assert.Single(await builds.GetBuildsByGameAsync(game));
        _currentUser.SetUser(_userId, "checkoutuser", "Checkout User", "Player");
        await Assert.ThrowsAsync<AppException>(() => builds.PublishAsync(current.Id, current.UpdatedAt));
        _currentUser.SetUser(999, "otherpub", "Other", "Publisher");
        await Assert.ThrowsAsync<AppException>(() => builds.PublishAsync(current.Id, current.UpdatedAt));
        await Assert.ThrowsAsync<AppException>(() => builds.DeleteBuildAsync(current.Id));
        await PublisherBuildsAsync();
        Assert.True((await builds.PublishAsync(current.Id, current.UpdatedAt)).IsSuccess);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Release_LatestFirstAndOneNotificationPerInterestedPlayer(bool owned, bool wished)
    {
        int game = _gameIds[0];
        await using var db = _factory.CreateDbContext();
        if (owned) Assert.True((await Orders().PurchaseAsync(game)).IsSuccess);
        if (wished) db.Wishlists.Add(new Wishlist { GameId = game, UserId = _userId });
        await db.SaveChangesAsync();
        var builds = await PublisherBuildsAsync();
        foreach (var version in new[] { "1", "2" })
        {
            var draft = (await builds.CreateBuildAsync(game, version, "Stable", "Notes", null)).Data!;
            Assert.True((await builds.PublishAsync(draft.Id, null)).IsSuccess);
        }
        Assert.Equal(new[] { "2", "1" }, (await builds.GetPublicReleasesAsync(game)).Select(b => b.Version));
        Assert.Equal(owned || wished ? 2 : 0, await db.LogEntries.CountAsync(l =>
            l.UserId == _userId && l.EntityId == game && l.Action == "Notification:GameRelease"));
        await db.Games.Where(g => g.Id == game).ExecuteUpdateAsync(s => s.SetProperty(g => g.IsDeleted, true));
        Assert.Empty(await builds.GetPublicReleasesAsync(game));
        await Assert.ThrowsAsync<AppException>(() => builds.CreateBuildAsync(game, "3", "Stable", "Notes", null));
    }

    [Fact]
    public async Task ReviewLoop_ProtectsPendingDraftAndSendsFeedbackThenAllowsPurchase()
    {
        await using var db = _factory.CreateDbContext();
        var publisherId = await db.Users.Where(u => u.Username == "checkoutpub").Select(u => u.Id).SingleAsync();
        void Publisher() => _currentUser.SetUser(publisherId, "checkoutpub", "Publisher", "Publisher");
        var games = new GameService(_factory, _currentUser, _logService);
        var alerts = new NotificationService(new LogService(_factory), _currentUser);
        await Assert.ThrowsAsync<AppException>(() => games.GetPendingAsync());
        Publisher();
        var created = await games.CreateAsync("Valley", 120000, "Demo");
        var id = created.Data!.Id;
        Assert.True((await games.SubmitForApprovalAsync(id)).IsSuccess);
        Assert.False((await games.UpdateAsync(id, "Changed", 100000, null)).IsSuccess);
        Assert.False((await games.UpdatePricingAsync(id, 100000, null, null, null)).IsSuccess);
        await Assert.ThrowsAsync<AppException>(() => games.ApproveAsync(id));

        Admin();
        Assert.Equal(id, Assert.Single(await games.GetPendingAsync()).Id);
        Assert.False((await games.RejectAsync(id, " ")).IsSuccess);
        Assert.False((await games.RejectAsync(id, new string('X', 301))).IsSuccess);
        Assert.True((await games.RejectAsync(id, "Bổ sung mô tả")).IsSuccess);
        Assert.False((await games.ApproveAsync(id)).IsSuccess);
        Publisher();
        var rejected = (await games.GetByPublisherAsync(publisherId)).Single(g => g.Id == id);
        Assert.Contains("Bổ sung mô tả", rejected.ReviewFeedback);
        Assert.True((await games.UpdateAsync(id, "Valley", 120000, "Adventure")).IsSuccess);
        Assert.True((await games.SubmitForApprovalAsync(id)).IsSuccess);
        var keys = new KeyService(_factory, _currentUser, _logService);
        Assert.True((await keys.GenerateKeysAsync(id, 1)).IsSuccess);

        Admin();
        Assert.Equal(1, Assert.Single(await games.GetPendingAsync()).AvailableKeys);
        Assert.True((await games.ApproveAsync(id)).IsSuccess);
        Assert.Empty(await games.GetPendingAsync());
        Publisher();
        Assert.Equal(2, (await alerts.GetForUserAsync()).Count);
        _currentUser.SetUser(_userId, "checkoutuser", "Checkout User", "Player");
        Assert.Empty(await alerts.GetForUserAsync());
        Assert.Null((await games.GetByIdAsync(id)).ReviewFeedback);
        Assert.True((await Orders().PurchaseAsync(id)).IsSuccess);
        Publisher();
        var published = (await games.GetByPublisherAsync(publisherId)).Single(g => g.Id == id);
        Assert.Equal(0, published.AvailableKeys);
        Assert.Null(published.ReviewFeedback);
    }

    [Theory]
    [InlineData("wallet")]
    [InlineData("vietqr")]
    public async Task Checkout_ChangedPrice_LeavesEverythingIntact(string method)
    {
        var cart = CreateCartService();
        await cart.AddAsync(_gameIds[0]);
        await cart.AddAsync(_gameIds[1]);
        var shown = await cart.GetAsync();
        await using var db = _factory.CreateDbContext();
        await db.Games.Where(g => g.Id == _gameIds[1]).ExecuteUpdateAsync(s => s.SetProperty(g => g.Price, 250000m));
        Assert.False((await cart.CheckoutAsync(method, false, shown)).IsSuccess);
        Assert.False((await Orders().PurchaseAsync(_gameIds[1], expectedPrice: 200000m)).IsSuccess);
        var updated = await cart.GetAsync();
        Assert.Equal(350000m, updated.Sum(i => i.UnitPrice));
        Assert.Equal(2, (await cart.GetAsync()).Count);
        Assert.Equal(KeyStatus.Available, (await db.GameKeys.SingleAsync(k => k.GameId == _gameIds[0])).Status);
        Assert.Equal(1000000m, (await db.Wallets.SingleAsync()).Balance);
        Assert.Empty(await db.Orders.ToListAsync());
        Assert.Empty(await db.Transactions.ToListAsync());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FreeGame_NoStock_GrantedOnceWithoutDebit(bool direct)
    {
        await using var db = _factory.CreateDbContext();
        int id = _gameIds[0];
        await db.Games.Where(g => g.Id == id).ExecuteUpdateAsync(s => s.SetProperty(g => g.Price, 0m));
        await db.GameKeys.Where(k => k.GameId == id).ExecuteDeleteAsync();
        var cart = CreateCartService();
        await cart.AddAsync(id);
        Assert.False((await cart.CheckoutAsync("vietqr", false)).IsSuccess);
        if (direct) Assert.True((await Orders().PurchaseAsync(id)).IsSuccess);
        else Assert.True((await cart.CheckoutAsync("wallet", true)).IsSuccess);
        Assert.False((await Orders().PurchaseAsync(id)).IsSuccess);
        Assert.Empty(await cart.GetAsync());
        Assert.Empty(await db.Transactions.ToListAsync());
        Assert.StartsWith("PIPE-FREE-", Assert.Single(Assert.Single(await Orders().GetMyOrdersAsync()).GameKeys));
    }

    [Fact]
    public async Task PendingOrder_BlocksDuplicateAndNotifiesBuyerEvenAfterOtherActivity()
    {
        int id = await PendingOrder();
        var games = new GameService(_factory, _currentUser, _logService);
        Assert.True((await games.GetByIdAsync(_gameIds[0])).HasPendingOrder);
        Assert.False((await Orders().PurchaseAsync(_gameIds[0])).IsSuccess);
        Assert.False((await CreateCartService().AddAsync(_gameIds[0])).IsSuccess);
        Admin();
        Assert.True((await Orders().ResolveVietQrAsync(id, VietQrDecision.Reject, "Sai nội dung")).IsSuccess);
        _currentUser.SetUser(_userId, "checkoutuser", "Checkout User", "Player");
        var logs = new LogService(_factory);
        await logs.WriteAsync("Other", "Activity", _userId);
        var alert = Assert.Single(await new NotificationService(logs, _currentUser).GetForUserAsync(1));
        Assert.Equal(id, alert.EntityId);
        Assert.Contains("Sai nội dung", alert.Details);
        Assert.False((await games.GetByIdAsync(_gameIds[0])).HasPendingOrder);
        Assert.True((await CreateCartService().AddAsync(_gameIds[0])).IsSuccess);
    }

    [Fact]
    public async Task Publisher_OnlySeesOwnLinesAndKeysOfMixedOrder()
    {
        await using var db = _factory.CreateDbContext();
        int pub = await db.Games.Select(g => g.PublisherId).FirstAsync();
        await db.Games.Where(g => g.Id == _gameIds[1]).ExecuteUpdateAsync(s => s.SetProperty(g => g.PublisherId, _userId));
        var cart = CreateCartService();
        foreach (int id in _gameIds.Take(2)) await cart.AddAsync(id);
        Assert.True((await cart.CheckoutAsync("wallet", true)).IsSuccess);
        var order = Assert.Single(await Orders().GetMyOrdersAsync());
        Assert.Equal(2, order.Items.Count);
        _currentUser.SetUser(pub, "checkoutpub", "Publisher", "Publisher");
        var view = await Orders().GetByIdAsync(order.Id);
        Assert.Equal(_gameIds[0], Assert.Single(view.Items).GameId);
        Assert.Equal("CHECKOUT-0001-KEY", Assert.Single(view.GameKeys));
        Assert.Equal(100000m, view.TotalAmount);
        Assert.Null(view.Note);
    }

    private CartService CreateCartService() => new(_factory, _currentUser, _logService);

    [Fact]
    public async Task CheckoutAsync_WalletThreeGames_DeductsExactTotalAndAddsToLibrary()
    {
        // Arrange: thêm 3 game vào giỏ (tổng 600.000đ)
        var cart = CreateCartService();
        foreach (var gameId in _gameIds)
        {
            var add = await cart.AddAsync(gameId);
            Assert.True(add.IsSuccess, add.ErrorMessage);
        }

        var before = await cart.GetAsync();
        Assert.Equal(3, before.Count);
        Assert.Equal(600_000m, before.Sum(c => c.UnitPrice));

        // Act: thanh toán bằng ví
        var result = await cart.CheckoutAsync("wallet", useWallet: true);

        // Assert
        Assert.True(result.IsSuccess, result.ErrorMessage);
        Assert.True(result.Data!.Success);
        Assert.True(result.Data.IsCompleted);
        Assert.Equal(600_000m, result.Data.Total);
        Assert.Equal(600_000m, result.Data.WalletApplied);
        Assert.Equal(0m, result.Data.Remaining);

        await using var ctx = _factory.CreateDbContext();

        // Số dư giảm đúng tổng
        var wallet = await ctx.Wallets.FirstAsync(w => w.UserId == _userId);
        Assert.Equal(400_000m, wallet.Balance);

        // Đơn Completed gồm đủ 3 game
        var order = await ctx.Orders
            .Include(o => o.Items)
            .FirstAsync(o => o.Id == ctx.Orders
                .Where(x => x.UserId == _userId && x.Status == OrderStatus.Completed)
                .Select(x => x.Id)
                .First());
        Assert.Equal(600_000m, order.TotalAmount);
        Assert.Equal(3, order.Items.Count);

        // Game vào Thư viện: LibraryService.GetMyLibraryAsync thấy đủ 3 game
        var libraryService = new LibraryService(_factory, _currentUser);
        var library = await libraryService.GetMyLibraryAsync();
        Assert.Equal(3, library.Count);
        Assert.Equal(600_000m, library.Sum(g => g.PurchasePrice));

        // Giỏ trống sau thanh toán + có Transaction Purchase âm đúng tổng
        Assert.Empty(await ctx.CartItems.Where(c => c.UserId == _userId).ToListAsync());
        var txn = await ctx.Transactions.FirstAsync(t => t.UserId == _userId && t.Type == TransactionType.Purchase);
        Assert.Equal(-600_000m, txn.Amount);
    }

    [Fact]
    public async Task CheckoutAsync_InsufficientBalance_ReturnsFailureAndKeepsCartAndBalance()
    {
        // Arrange: số dư thấp hơn tổng giỏ (600.000đ)
        await using (var ctx = _factory.CreateDbContext())
        {
            var wallet = await ctx.Wallets.FirstAsync(w => w.UserId == _userId);
            wallet.Balance = 100_000m;
            await ctx.SaveChangesAsync();
        }

        var cart = CreateCartService();
        foreach (var gameId in _gameIds)
            Assert.True((await cart.AddAsync(gameId)).IsSuccess);

        // Act
        var result = await cart.CheckoutAsync("wallet", useWallet: true);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Contains("không đủ", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);

        await using var verify = _factory.CreateDbContext();
        var walletAfter = await verify.Wallets.FirstAsync(w => w.UserId == _userId);
        Assert.Equal(100_000m, walletAfter.Balance);
        Assert.Equal(3, await verify.CartItems.CountAsync(c => c.UserId == _userId));
        Assert.Equal(0, await verify.Orders.CountAsync(o => o.UserId == _userId));
    }

    [Fact]
    public async Task CreateTopUpRequest_CreatesPendingRequest()
    {
        // Arrange
        var walletService = new WalletService(_factory, _currentUser, _logService);

        // Act
        var result = await walletService.CreateTopUpRequestAsync(200_000m, "VNPay", null);

        // Assert
        Assert.True(result.IsSuccess, result.ErrorMessage);
        Assert.Equal(200_000m, result.Data!.Amount);
        Assert.Equal("Pending", result.Data.Status);

        await using var ctx = _factory.CreateDbContext();
        var saved = await ctx.TopUpRequests.FirstAsync(t => t.Id == result.Data.Id);
        Assert.Equal(TopUpStatus.Pending, saved.Status);
        Assert.Equal(200_000m, saved.Amount);
        Assert.Equal(_userId, saved.UserId);

        var list = await walletService.GetMyTopUpRequestsAsync();
        Assert.Contains(list, r => r.Id == result.Data.Id && r.Status == "Pending");
    }

    [Fact]
    public async Task UpdateProfile_ValidData_PersistsAndGetProfileReflects()
    {
        // Arrange
        var userService = new UserService(_factory, _currentUser, _logService);

        // Act
        var result = await userService.UpdateProfileAsync(new UpdateProfileDto
        {
            Email = "newmail@test.local",
            FullName = "Ten Moi",
            Country = "Viet Nam"
        });

        // Assert
        Assert.True(result.IsSuccess, result.ErrorMessage);
        Assert.Equal("newmail@test.local", result.Data!.Email);
        Assert.Equal("Ten Moi", result.Data.FullName);
        Assert.Equal("Viet Nam", result.Data.Country);

        await using var ctx = _factory.CreateDbContext();
        var saved = await ctx.Users.FirstAsync(u => u.Id == _userId);
        Assert.Equal("newmail@test.local", saved.Email);
        Assert.Equal("Ten Moi", saved.FullName);
        Assert.Equal("Viet Nam", saved.Country);

        var profile = await userService.GetMyProfileAsync();
        Assert.Equal("Ten Moi", profile.FullName);
    }

    private class TestDbContextFactory : IDbContextFactory<PipeHubDbContext>
    {
        private readonly DbContextOptions<PipeHubDbContext> _options;

        public TestDbContextFactory(DbContextOptions<PipeHubDbContext> options)
        {
            _options = options;
        }

        public PipeHubDbContext CreateDbContext() => new(_options);

        public Task<PipeHubDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(CreateDbContext());
    }
}
