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

public class SupportServiceRefundTests : IAsyncLifetime
{
    private SqliteConnection _connection = null!;
    private IDbContextFactory<PipeHubDbContext> _factory = null!;

    private int _adminId;
    private int _playerId;
    private int _gameId;
    private int _keyId;
    private int _orderId;
    private int _ticketId;

    private const string OrderCode = "ORD-REFUND-001";

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        await _connection.OpenAsync();

        var options = new DbContextOptionsBuilder<PipeHubDbContext>()
            .UseSqlite(_connection)
            .Options;
        _factory = new TestDbContextFactory(options);

        await using var ctx = _factory.CreateDbContext();
        await ctx.Database.EnsureCreatedAsync();

        var adminRole = new Role { Name = "Admin" };
        var playerRole = new Role { Name = "Player" };
        var publisherRole = new Role { Name = "Publisher" };
        ctx.Roles.AddRange(adminRole, playerRole, publisherRole);
        await ctx.SaveChangesAsync();

        var admin = new User
        {
            Username = "refundadmin", Email = "refundadmin@test.local",
            PasswordHash = "ignored", FullName = "Refund Admin",
            RoleId = adminRole.Id, IsActive = true
        };
        var player = new User
        {
            Username = "refundplayer", Email = "refundplayer@test.local",
            PasswordHash = "ignored", FullName = "Refund Player",
            RoleId = playerRole.Id, IsActive = true
        };
        var publisher = new User
        {
            Username = "refundpub", Email = "refundpub@test.local",
            PasswordHash = "ignored", FullName = "Refund Publisher",
            RoleId = publisherRole.Id, IsActive = true
        };
        ctx.Users.AddRange(admin, player, publisher);
        await ctx.SaveChangesAsync();
        _adminId = admin.Id;
        _playerId = player.Id;

        ctx.Wallets.Add(new Wallet { UserId = player.Id, Balance = 50_000m });
        await ctx.SaveChangesAsync();

        var game = new Game
        {
            Title = "Refund Test Game",
            Price = 199_000m,
            Status = GameStatus.Approved,
            PublisherId = publisher.Id,
            IsDeleted = false
        };
        ctx.Games.Add(game);
        await ctx.SaveChangesAsync();
        _gameId = game.Id;

        var order = new Order
        {
            OrderCode = OrderCode,
            UserId = player.Id,
            TotalAmount = 199_000m,
            Status = OrderStatus.Completed
        };
        ctx.Orders.Add(order);
        await ctx.SaveChangesAsync();
        _orderId = order.Id;

        var key = new GameKey
        {
            Key = "REFUND-KEY-001",
            Status = KeyStatus.Activated,
            GameId = game.Id,
            OrderId = order.Id,
            ActivatedAt = DateTime.UtcNow
        };
        ctx.GameKeys.Add(key);
        await ctx.SaveChangesAsync();
        _keyId = key.Id;

        var ticket = new SupportTicket
        {
            Title = "Yêu cầu hoàn tiền",
            Category = "RefundRequest",
            Description = "Game lỗi, xin hoàn tiền",
            OrderCode = OrderCode,
            Status = "Open",
            Priority = "Normal",
            UserId = player.Id
        };
        ctx.SupportTickets.Add(ticket);
        await ctx.SaveChangesAsync();
        _ticketId = ticket.Id;
    }

    public async Task DisposeAsync()
    {
        await _connection.DisposeAsync();
    }

    private SupportService CreateServiceAsAdmin()
    {
        var currentUser = new CurrentUserContext();
        currentUser.SetUser(_adminId, "refundadmin", "Refund Admin", "Admin");
        return new SupportService(
            _factory,
            currentUser,
            Substitute.For<INotificationService>(),
            Substitute.For<ILogService>());
    }

    [Fact]
    public async Task QuickRefundAsync_SimulatedPaymentCannotCreditWallet()
    {
        await using var db = _factory.CreateDbContext();
        var order = await db.Orders.SingleAsync(o => o.Id == _orderId);
        order.PaymentMethod = DemoPayments.Method;
        await db.SaveChangesAsync();
        Assert.False((await CreateServiceAsAdmin().QuickRefundAsync(_ticketId)).IsSuccess);
        Assert.Empty(await db.Transactions.ToListAsync());
        Assert.Equal(KeyStatus.Activated, (await db.GameKeys.SingleAsync(k => k.Id == _keyId)).Status);
    }

    [Fact]
    public async Task QuickRefundAsync_CompletedOrder_RefundsWalletRevokesKeyResolvesTicket()
    {
        var service = CreateServiceAsAdmin();

        var result = await service.QuickRefundAsync(_ticketId);

        Assert.True(result.IsSuccess);

        await using var ctx = _factory.CreateDbContext();
        var wallet = await ctx.Wallets.FirstAsync(w => w.UserId == _playerId);
        Assert.Equal(50_000m + 199_000m, wallet.Balance);

        var order = await ctx.Orders.FirstAsync(o => o.Id == _orderId);
        Assert.Equal(OrderStatus.Refunded, order.Status);

        var key = await ctx.GameKeys.FirstAsync(k => k.Id == _keyId);
        Assert.Equal(KeyStatus.Revoked, key.Status);

        var ticket = await ctx.SupportTickets.FirstAsync(t => t.Id == _ticketId);
        Assert.Equal("Resolved", ticket.Status);

        var refundTx = await ctx.Transactions
            .FirstOrDefaultAsync(t => t.Type == TransactionType.Refund && t.UserId == _playerId);
        Assert.NotNull(refundTx);
        Assert.Equal(199_000m, refundTx!.Amount);
    }

    [Fact]
    public async Task QuickRefundAsync_AlreadyRefunded_ReturnsFailure()
    {
        var service = CreateServiceAsAdmin();

        var first = await service.QuickRefundAsync(_ticketId);
        Assert.True(first.IsSuccess);

        var second = await service.QuickRefundAsync(_ticketId);
        Assert.False(second.IsSuccess);
        Assert.Contains("đã được hoàn tiền", second.ErrorMessage, StringComparison.OrdinalIgnoreCase);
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
