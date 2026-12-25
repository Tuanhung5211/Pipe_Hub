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
public class CheckoutProfileWalletTests : IAsyncLifetime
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
            ctx.Roles.Add(playerRole);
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
                RoleId = playerRole.Id,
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
