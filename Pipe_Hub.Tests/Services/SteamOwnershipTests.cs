using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.BLL.Security;
using Pipe_Hub.BLL.Services;
using Pipe_Hub.DAL.Data;
using Pipe_Hub.DAL.Entities;
using Pipe_Hub.DAL.Enums;
using Xunit;

namespace Pipe_Hub.Tests.Services;

/// <summary>
/// Quyền sở hữu kiểu Steam: mua game trả phí không cần mã key Available;
/// mã key chỉ là phụ, ví và Thư viện/Đánh giá dùng OrderItem + Completed.
/// </summary>
public class SteamOwnershipTests : IAsyncLifetime
{
    private SqliteConnection _connection = null!;
    private IDbContextFactory<PipeHubDbContext> _factory = null!;
    private CurrentUserContext _currentUser = null!;
    private ILogService _log = null!;
    private IEmailService _email = null!;
    private int _userId;
    private int _gameId;

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        await _connection.OpenAsync();
        var options = new DbContextOptionsBuilder<PipeHubDbContext>().UseSqlite(_connection).Options;
        _factory = new TestDbContextFactory(options);
        _log = Substitute.For<ILogService>();
        _email = Substitute.For<IEmailService>();
        _currentUser = new CurrentUserContext();

        await using var ctx = _factory.CreateDbContext();
        await ctx.Database.EnsureCreatedAsync();

        var role = new Role { Name = "Player" };
        ctx.Roles.Add(role);
        await ctx.SaveChangesAsync();

        var user = new User
        {
            Username = "steambuyer", Email = "buyer@test.local", PasswordHash = "x",
            FullName = "Steam Buyer", RoleId = role.Id, IsActive = true
        };
        ctx.Users.Add(user);
        await ctx.SaveChangesAsync();
        _userId = user.Id;
        ctx.Wallets.Add(new Wallet { UserId = user.Id, Balance = 1_000_000m });

        var pub = new User
        {
            Username = "indie", Email = "indie@test.local", PasswordHash = "x",
            FullName = "Indie Dev", RoleId = role.Id, IsActive = true, CanPublish = true
        };
        ctx.Users.Add(pub);
        await ctx.SaveChangesAsync();

        // Game trả tiền, KHÔNG có bất kỳ GameKey nào.
        var game = new Game
        {
            Title = "No Key Indie Game", Price = 120_000m,
            Status = GameStatus.Approved, PublisherId = pub.Id
        };
        ctx.Games.Add(game);
        await ctx.SaveChangesAsync();
        _gameId = game.Id;
    }

    public async Task DisposeAsync() => await _connection.DisposeAsync();

    private CartService Cart() => new(_factory, _currentUser, _log);
    private OrderService Orders() => new(_factory, _currentUser, _log, _email);
    private LibraryService Library() => new(_factory, _currentUser);
    private ReviewService Reviews() => new(_factory, _currentUser, _log);

    [Fact]
    public async Task Mua_game_khong_co_key_van_vao_thu_vien_va_danh_gia_duoc()
    {
        _currentUser.SetUser(_userId, "steambuyer", "Steam Buyer", "Player");

        Assert.True((await Cart().AddAsync(_gameId)).IsSuccess);
        var checkout = await Cart().CheckoutAsync("wallet", true);
        Assert.True(checkout.IsSuccess, checkout.ErrorMessage);

        await using (var db = _factory.CreateDbContext())
        {
            Assert.Equal(0, await db.GameKeys.CountAsync(k => k.GameId == _gameId));
            Assert.Equal(880_000m, (await db.Wallets.SingleAsync()).Balance);
            Assert.Equal(1, await db.Transactions.CountAsync(t => t.Type == TransactionType.Purchase));
        }

        var library = await Library().GetMyLibraryAsync();
        Assert.Single(library);
        Assert.Equal(_gameId, library[0].GameId);

        Assert.True(await Reviews().HasPurchasedGameAsync(_gameId));
        Assert.True((await Reviews().CreateAsync(_gameId, 5, "Hay!")).IsSuccess);

        // Chặn mua trùng dù không có key.
        Assert.False((await Cart().AddAsync(_gameId)).IsSuccess);
        Assert.False((await Orders().PurchaseAsync(_gameId)).IsSuccess);
    }

    private sealed class TestDbContextFactory : IDbContextFactory<PipeHubDbContext>
    {
        private readonly DbContextOptions<PipeHubDbContext> _options;
        public TestDbContextFactory(DbContextOptions<PipeHubDbContext> options) => _options = options;
        public PipeHubDbContext CreateDbContext() => new(_options);
        public Task<PipeHubDbContext> CreateDbContextAsync(CancellationToken ct = default) => Task.FromResult(new PipeHubDbContext(_options));
    }
}
