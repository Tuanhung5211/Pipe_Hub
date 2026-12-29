using Microsoft.EntityFrameworkCore;
using Pipe_Hub.BLL.Common;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.BLL.Security;
using Pipe_Hub.DAL.Data;
using Pipe_Hub.DAL.Entities;
using Pipe_Hub.DAL.Enums;

namespace Pipe_Hub.BLL.Services;

public class InGameItemService : IInGameItemService
{
    private readonly IDbContextFactory<PipeHubDbContext> _factory;
    private readonly CurrentUserContext _currentUser;
    private readonly ILogService _log;

    public InGameItemService(IDbContextFactory<PipeHubDbContext> factory, CurrentUserContext currentUser, ILogService log)
    {
        _factory = factory;
        _currentUser = currentUser;
        _log = log;
    }

    private void EnsureCanManage()
    {
        if (!_currentUser.UserId.HasValue || (!_currentUser.HasPublisherAccess && !_currentUser.IsAdmin))
            throw new AppException("Chỉ Admin hoặc Publisher mới được quản lý vật phẩm trong game.");
    }

    public async Task<IReadOnlyList<InGameItemDto>> GetItemsAsync(int? gameId = null, bool includeDeleted = false)
    {
        EnsureCanManage();
        await using var db = await _factory.CreateDbContextAsync();
        var query = db.InGameItems.AsNoTracking().Include(i => i.Game).Where(i => includeDeleted || !i.IsDeleted);
        if (gameId.HasValue) query = query.Where(i => i.GameId == gameId.Value);
        if (_currentUser.HasPublisherAccess && _currentUser.UserId.HasValue && !_currentUser.IsAdmin)
        {
            var uid = _currentUser.UserId.Value;
            query = query.Where(i => i.Game.PublisherId == uid);
        }
        var rows = await query.OrderBy(i => i.Game.Title).ThenBy(i => i.Name).ToListAsync();
        return rows.Select(i => new InGameItemDto
        {
            Id = i.Id, GameId = i.GameId, GameTitle = i.Game.Title, Name = i.Name,
            Description = i.Description, Price = i.Price, IsDeleted = i.IsDeleted
        }).ToList();
    }

    public async Task<Result<InGameItemDto>> CreateItemAsync(int gameId, string name, decimal price, string? description)
    {
        EnsureCanManage();
        name = (name ?? "").Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 120)
            return Result<InGameItemDto>.Failure("Tên vật phẩm phải từ 1 đến 120 ký tự.");
        if (price < 0 || price > 1_000_000_000m || price != decimal.Truncate(price))
            return Result<InGameItemDto>.Failure("Giá phải là số nguyên từ 0 đến 1.000.000.000 đ.");
        if (description?.Trim().Length > 500) return Result<InGameItemDto>.Failure("Mô tả tối đa 500 ký tự.");

        await using var db = await _factory.CreateDbContextAsync();
        var game = await db.Games.FirstOrDefaultAsync(g => g.Id == gameId && !g.IsDeleted);
        if (game is null) return Result<InGameItemDto>.Failure("Không tìm thấy game.");
        if (_currentUser.HasPublisherAccess && _currentUser.UserId != game.PublisherId)
            return Result<InGameItemDto>.Failure("Bạn không có quyền quản lý vật phẩm của game này.");

        var item = new InGameItem
        {
            GameId = gameId, Name = name, Description = description?.Trim(), Price = price,
            CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow
        };
        db.InGameItems.Add(item);
        await db.SaveChangesAsync();
        _ = _log.WriteAsync("CreateInGameItem", $"Tạo vật phẩm '{name}' cho game '{game.Title}'",
            _currentUser.UserId, nameof(InGameItem), item.Id);
        return Result<InGameItemDto>.Success(new InGameItemDto
        {
            Id = item.Id, GameId = gameId, GameTitle = game.Title, Name = name,
            Description = item.Description, Price = price
        });
    }

    public async Task<Result<InGameItemDto>> UpdateItemAsync(int itemId, string name, decimal price, string? description)
    {
        EnsureCanManage();
        name = (name ?? "").Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 120)
            return Result<InGameItemDto>.Failure("Tên vật phẩm phải từ 1 đến 120 ký tự.");
        if (price < 0 || price > 1_000_000_000m || price != decimal.Truncate(price))
            return Result<InGameItemDto>.Failure("Giá phải là số nguyên từ 0 đến 1.000.000.000 đ.");
        if (description?.Trim().Length > 500) return Result<InGameItemDto>.Failure("Mô tả tối đa 500 ký tự.");

        await using var db = await _factory.CreateDbContextAsync();
        var item = await db.InGameItems.Include(i => i.Game).FirstOrDefaultAsync(i => i.Id == itemId);
        if (item is null || item.IsDeleted) return Result<InGameItemDto>.Failure("Không tìm thấy vật phẩm.");
        if (_currentUser.HasPublisherAccess && _currentUser.UserId != item.Game.PublisherId)
            return Result<InGameItemDto>.Failure("Bạn không có quyền quản lý vật phẩm của game này.");

        item.Name = name;
        item.Price = price;
        item.Description = description?.Trim();
        item.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return Result<InGameItemDto>.Success(new InGameItemDto
        {
            Id = item.Id, GameId = item.GameId, GameTitle = item.Game.Title,
            Name = name, Description = item.Description, Price = price
        });
    }

    public async Task<Result> DeleteItemAsync(int itemId)
    {
        EnsureCanManage();
        await using var db = await _factory.CreateDbContextAsync();
        var item = await db.InGameItems.Include(i => i.Game).FirstOrDefaultAsync(i => i.Id == itemId && !i.IsDeleted);
        if (item is null) return Result.Failure("Không tìm thấy vật phẩm.");
        if (_currentUser.HasPublisherAccess && _currentUser.UserId != item.Game.PublisherId)
            return Result.Failure("Bạn không có quyền quản lý vật phẩm của game này.");
        item.IsDeleted = true;
        item.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return Result.Success();
    }

    public async Task<IReadOnlyList<InGameItemSaleDto>> GetSalesAsync(DateTime? from = null, DateTime? to = null, int? gameId = null)
    {
        EnsureCanManage();
        await using var db = await _factory.CreateDbContextAsync();
        var query = db.InGameItemSales.AsNoTracking()
            .Include(s => s.Item).ThenInclude(i => i.Game)
            .Include(s => s.Buyer)
            .AsQueryable();
        if (from.HasValue) query = query.Where(s => s.SoldAt >= from.Value.ToUniversalTime());
        if (to.HasValue) query = query.Where(s => s.SoldAt <= to.Value.ToUniversalTime());
        if (gameId.HasValue) query = query.Where(s => s.Item.GameId == gameId.Value);
        if (_currentUser.HasPublisherAccess && _currentUser.UserId.HasValue && !_currentUser.IsAdmin)
        {
            var uid = _currentUser.UserId.Value;
            query = query.Where(s => s.Item.Game.PublisherId == uid);
        }
        var rows = await query.OrderByDescending(s => s.SoldAt).ToListAsync();
        return rows.Select(s => new InGameItemSaleDto
        {
            Id = s.Id, InGameItemId = s.InGameItemId, ItemName = s.Item.Name,
            GameId = s.Item.GameId, GameTitle = s.Item.Game.Title,
            BuyerUsername = s.Buyer.Username, Quantity = s.Quantity,
            UnitPrice = s.UnitPrice, SoldAt = s.SoldAt.ToLocalTime()
        }).ToList();
    }

    private int BuyerId() => _currentUser.HasPlayerAccess && _currentUser.UserId is int id
        ? id : throw new AppException("Bạn cần đăng nhập tài khoản người chơi.");

    private static IQueryable<InGameItem> Store(PipeHubDbContext db, int userId) =>
        db.InGameItems.Where(i => !i.Game.IsDeleted && i.Game.Status == GameStatus.Approved
            && db.OrderItems.Any(o => o.GameId == i.GameId && o.Order.UserId == userId
                && o.Order.Status == OrderStatus.Completed && o.Order.User.IsActive && o.Order.User.DeletedAt == null));

    // Kho thực tế = mua trực tiếp + mua trên chợ − đã bán. Tin mở chỉ giữ chỗ.
    internal static IQueryable<InGameItemDto> Inventory(PipeHubDbContext db, int uid) =>
        Store(db, uid).AsNoTracking()
            .Select(i => new InGameItemDto
            {
                Id = i.Id, GameId = i.GameId, GameTitle = i.Game.Title, Name = i.Name,
                Description = i.Description, Price = i.Price, IsDeleted = i.IsDeleted,
                OwnedQuantity = i.Sales.Where(s => s.BuyerUserId == uid).Sum(s => s.Quantity)
                    + db.MarketListings.Count(l => l.ItemId == i.Id && l.BuyerId == uid)
                    - db.MarketListings.Count(l => l.ItemId == i.Id && l.SellerId == uid && l.BuyerId != null),
                ListedQuantity = db.MarketListings.Count(l => l.ItemId == i.Id && l.SellerId == uid && l.ClosedAt == null)
            })
            .Where(i => !i.IsDeleted || i.OwnedQuantity > 0);

    public async Task<IReadOnlyList<InGameItemDto>> GetStoreItemsAsync(int gameId)
    {
        var uid = BuyerId();
        await using var db = await _factory.CreateDbContextAsync();
        return await Inventory(db, uid).Where(i => i.GameId == gameId)
            .OrderBy(i => i.IsDeleted).ThenBy(i => i.Name).ToListAsync();
    }

    public async Task<Result> PurchaseAsync(int itemId, decimal expectedPrice)
    {
        var uid = BuyerId();
        await using var db = await _factory.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var item = await Store(db, uid).SingleOrDefaultAsync(i => i.Id == itemId && !i.IsDeleted);
        if (item == null) return Result.Failure("Bạn chưa sở hữu game hoặc vật phẩm đã ngừng bán.");
        if (item.Price != expectedPrice || item.Price < 0) return Result.Failure("Giá đã thay đổi. Vui lòng kiểm tra lại.");
        var now = DateTime.UtcNow;
        if (item.Price > 0)
        {
            var wallet = await db.Wallets.SingleOrDefaultAsync(w => w.UserId == uid);
            if (wallet == null || wallet.Balance < item.Price) return Result.Failure("Số dư ví không đủ.");
            wallet.Balance -= item.Price;
            wallet.UpdatedAt = now;
            db.Transactions.Add(new Transaction
            {
                WalletId = wallet.Id, UserId = uid, Amount = -item.Price,
                Type = TransactionType.Purchase, Status = TransactionStatus.Success,
                Description = $"Mua vật phẩm #{item.Id} · {item.Name}", CreatedAt = now
            });
        }
        db.InGameItemSales.Add(new InGameItemSale
        {
            InGameItemId = item.Id, BuyerUserId = uid, Quantity = 1, UnitPrice = item.Price,
            SoldAt = now, CreatedAt = now, UpdatedAt = now
        });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return Result.Success();
    }
}
