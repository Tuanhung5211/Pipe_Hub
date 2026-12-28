using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Pipe_Hub.BLL.Common;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.BLL.Security;
using Pipe_Hub.BLL.Services;
using Pipe_Hub.DAL.Data;
using Pipe_Hub.DAL.Entities;
using Pipe_Hub.DAL.Enums;
using Xunit;

namespace Pipe_Hub.Tests.Services;

/// <summary>
/// Tài khoản Player được Admin cấp quyền phát hành bổ sung (CanPublish) phải giữ nguyên
/// toàn bộ chức năng Player và có thêm chức năng Publisher cho chính game mình sở hữu.
/// </summary>
public class PublisherCapabilityTests : IAsyncLifetime
{
    private SqliteConnection _connection = null!;
    private IDbContextFactory<PipeHubDbContext> _factory = null!;
    private CurrentUserContext _currentUser = null!;
    private ILogService _log = null!;
    private IEmailService _email = null!;

    private int _playerId;
    private int _adminId;
    private int _otherPubId;
    private int _ownedGameId;
    private int _otherGameId;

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

        var playerRole = new Role { Name = "Player" };
        var adminRole = new Role { Name = "Admin" };
        var publisherRole = new Role { Name = "Publisher" };
        ctx.Roles.AddRange(playerRole, adminRole, publisherRole);
        await ctx.SaveChangesAsync();

        var player = new User
        {
            Username = "dualuser", Email = "dual@test.local", PasswordHash = "x",
            FullName = "Dual User", RoleId = playerRole.Id, IsActive = true
        };
        var admin = new User
        {
            Username = "admin", Email = "admin@test.local", PasswordHash = "x",
            FullName = "Admin", RoleId = adminRole.Id, IsActive = true
        };
        var otherPub = new User
        {
            Username = "otherpub", Email = "other@test.local", PasswordHash = "x",
            FullName = "Other Publisher", RoleId = playerRole.Id, IsActive = true, CanPublish = true
        };
        ctx.Users.AddRange(player, admin, otherPub);
        await ctx.SaveChangesAsync();
        _playerId = player.Id;
        _adminId = admin.Id;
        _otherPubId = otherPub.Id;

        ctx.Wallets.Add(new Wallet { UserId = player.Id, Balance = 1_000_000m });
        var otherGame = new Game { Title = "Other Studio Game", Price = 100_000m, Status = GameStatus.Approved, PublisherId = otherPub.Id };
        var otherGame2 = new Game { Title = "Other Studio Game 2", Price = 90_000m, Status = GameStatus.Approved, PublisherId = otherPub.Id };
        var ownDraft = new Game { Title = "My Draft", Price = 150_000m, Status = GameStatus.Draft, PublisherId = player.Id };
        ctx.Games.AddRange(otherGame, otherGame2, ownDraft);
        await ctx.SaveChangesAsync();
        ctx.GameKeys.Add(new GameKey { Key = "OTHER-KEY-1", GameId = otherGame.Id, Status = KeyStatus.Available });
        await ctx.SaveChangesAsync();
        _otherGameId = otherGame.Id;
        _ownedGameId = ownDraft.Id;
    }

    public async Task DisposeAsync() => await _connection.DisposeAsync();

    private UserManagementService Users() => new(_factory, _currentUser, _log);
    private GameService Games() => new(_factory, _currentUser, _log);
    private CartService Carts() => new(_factory, _currentUser, _log);
    private OrderService Orders() => new(_factory, _currentUser, _log, _email);

    [Fact]
    public async Task Admin_nang_cap_len_Role_Publisher_va_thu_hoi_ve_Player_giu_nguyen_vi()
    {
        _currentUser.SetUser(_adminId, "admin", "Admin", "Admin");

        var grant = await Users().SetPublishAccessAsync(_playerId, true);
        Assert.True(grant.IsSuccess);
        await using (var ctx = _factory.CreateDbContext())
        {
            var u = await ctx.Users.Include(x => x.Role).FirstAsync(x => x.Id == _playerId);
            Assert.Equal("Publisher", u.Role.Name);
            Assert.True(u.CanPublish);
            Assert.Equal(1, await ctx.Wallets.CountAsync(w => w.UserId == _playerId));
        }

        var revoke = await Users().SetPublishAccessAsync(_playerId, false);
        Assert.True(revoke.IsSuccess);
        await using (var ctx = _factory.CreateDbContext())
            {
                var back = await ctx.Users.Include(x => x.Role).FirstAsync(x => x.Id == _playerId);
                Assert.False(back.CanPublish);
                Assert.Equal("Player", back.Role.Name);
            }
    }

    [Fact]
    public async Task Tai_khoan_nang_cap_van_mua_duoc_va_xem_du_don_cua_minh()
    {
        _currentUser.SetUser(_playerId, "dualuser", "Dual User", "Publisher", canPublish: true);

        // Luồng Player: thêm giỏ + mua game của hãng khác vẫn hoạt động.
        Assert.True((await Carts().AddAsync(_otherGameId)).IsSuccess);
        var order = await Orders().PurchaseAsync(_otherGameId);
        Assert.True(order.IsSuccess);

        // Đơn của mình không bị cắt theo chế độ nhà phát hành.
        var detail = await Orders().GetByIdAsync(order.Data!.Id);
        Assert.Single(detail.Items);
        Assert.Equal(_otherGameId, detail.Items[0].GameId);
    }

    [Fact]
    public async Task Tai_khoan_nang_cap_tao_quan_ly_game_cua_minh_nhung_khong_sua_game_cua_hang_khac()
    {
        _currentUser.SetUser(_playerId, "dualuser", "Dual User", "Publisher", canPublish: true);

        var created = await Games().CreateAsync("My Indie Game", 200_000m, "Desc");
        Assert.True(created.IsSuccess);
        Assert.Equal(_playerId, created.Data!.PublisherId);

        var renown = await Games().UpdateAsync(created.Data.Id, "My Indie Game v2", 210_000m, null);
        Assert.True(renown.IsSuccess);

        // Không được sửa game của publisher khác.
        await Assert.ThrowsAsync<AppException>(() => Games().UpdateAsync(_otherGameId, "Hijack", 1m, null));
        await Assert.ThrowsAsync<AppException>(() => Games().GetByPublisherAsync(_otherPubId));
    }

    [Fact]
    public async Task Danh_sach_cong_khai_khong_lo_game_Draft_cua_chinh_minh()
    {
        _currentUser.SetUser(_playerId, "dualuser", "Dual User", "Publisher", canPublish: true);

        var visible = await Games().GetAllVisibleAsync();
        Assert.DoesNotContain(visible, g => g.Id == _ownedGameId);
        Assert.Contains(visible, g => g.Id == _otherGameId);

        // Quản lý (GetByPublisherAsync) thì vẫn thấy game Draft của mình.
        var mine = await Games().GetByPublisherAsync(_playerId);
        Assert.Contains(mine, g => g.Id == _ownedGameId);
    }

    private sealed class TestDbContextFactory : IDbContextFactory<PipeHubDbContext>
    {
        private readonly DbContextOptions<PipeHubDbContext> _options;
        public TestDbContextFactory(DbContextOptions<PipeHubDbContext> options) => _options = options;
        public PipeHubDbContext CreateDbContext() => new(_options);
        public Task<PipeHubDbContext> CreateDbContextAsync(CancellationToken ct = default) => Task.FromResult(new PipeHubDbContext(_options));
    }
}
