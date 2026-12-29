using Microsoft.EntityFrameworkCore;
using Pipe_Hub.BLL.Common;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.BLL.Security;
using Pipe_Hub.DAL.Data;
using Pipe_Hub.DAL.Entities;
using Pipe_Hub.DAL.Enums;

namespace Pipe_Hub.BLL.Services;

// Một tin tương ứng một đơn vị. Không sửa lịch sử bán gốc của nhà phát hành.
public sealed class MarketService(IDbContextFactory<PipeHubDbContext> factory, CurrentUserContext user) : IMarketService
{
    private int PlayerId => user.HasPlayerAccess && user.UserId is int id
        ? id : throw new AppException("Hãy đăng nhập bằng tài khoản người chơi.");

    private static IQueryable<User> Players(PipeHubDbContext db) =>
        db.Users.Where(u => u.IsActive && u.DeletedAt == null && (u.Role.Name == "Player" || u.Role.Name == "Publisher")
            && u.Wallet != null);

    private static IQueryable<MarketListing> Available(PipeHubDbContext db)
    {
        var players = Players(db);
        return db.MarketListings.Where(l => l.ClosedAt == null && !l.Item.IsDeleted && !l.Item.Game.IsDeleted
            && l.Item.Game.Status == GameStatus.Approved && players.Any(p => p.Id == l.SellerId)
            && db.OrderItems.Any(o => o.GameId == l.Item.GameId && o.Order.UserId == l.SellerId
                && o.Order.Status == OrderStatus.Completed));
    }

    public async Task<MarketSnapshot> ReadAsync()
    {
        var id = PlayerId;
        await using var db = await factory.CreateDbContextAsync();
        var balance = await Players(db).Where(p => p.Id == id).Select(p => (decimal?)p.Wallet!.Balance)
            .SingleOrDefaultAsync() ?? throw new AppException("Tài khoản hoặc ví không khả dụng.");
        var items = await InGameItemService.Inventory(db, id).ToListAsync();
        var games = await db.OrderItems.Where(o => o.Order.UserId == id && o.Order.Status == OrderStatus.Completed)
            .Select(o => o.GameId).Distinct().ToListAsync();
        items.AddRange(await db.InGameItems.AsNoTracking()
            .Where(i => !i.IsDeleted && !i.Game.IsDeleted && i.Game.Status == GameStatus.Approved
                && !games.Contains(i.GameId))
            .Select(i => new InGameItemDto
            {
                Id = i.Id, GameId = i.GameId, GameTitle = i.Game.Title, Name = i.Name,
                Price = i.Price, Description = i.Description, RequiresGame = true
            }).ToListAsync());
        var available = Available(db);
        // Chỉ trả lịch sử của chính người xem. Tin bị ẩn vẫn cho phép chủ tin hủy.
        var rows = await db.MarketListings.AsNoTracking()
            .Where(l => l.SellerId == id || l.BuyerId == id || available.Any(a => a.Id == l.Id))
            .Select(l => new MarketOffer(l.Id, l.ItemId, l.Item.GameId, l.Item.Game.Title, l.Item.Name,
                l.Item.Description, l.Price, l.CreatedAt, l.ClosedAt, l.SellerId == id, l.BuyerId != null,
                games.Contains(l.Item.GameId), available.Any(a => a.Id == l.Id))).ToListAsync();
        return new MarketSnapshot(balance, items, rows);
    }

    public async Task<Result> ListAsync(int itemId, decimal price)
    {
        var id = PlayerId;
        if (price is < 1 or > 1_000_000_000m || decimal.Truncate(price) != price)
            return Result.Failure("Nhập giá nguyên từ 1 đến 1.000.000.000 đ.");
        await using var db = await factory.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        if (!await Players(db).AnyAsync(u => u.Id == id)) return Result.Failure("Tài khoản hoặc ví không khả dụng.");
        var item = await InGameItemService.Inventory(db, id).SingleOrDefaultAsync(i => i.Id == itemId);
        if (item == null || item.IsDeleted || item.OwnedQuantity <= item.ListedQuantity)
            return Result.Failure("Không còn vật phẩm có thể rao bán.");
        db.MarketListings.Add(new MarketListing { ItemId = itemId, SellerId = id, Price = price });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return Result.Success();
    }

    public async Task<Result> CancelAsync(int listingId)
    {
        var id = PlayerId;
        await using var db = await factory.CreateDbContextAsync();
        var now = DateTime.UtcNow;
        var changed = await db.MarketListings.Where(l => l.Id == listingId && l.SellerId == id && l.ClosedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(l => l.ClosedAt, now).SetProperty(l => l.UpdatedAt, now));
        return changed == 1 ? Result.Success() : Result.Failure("Tin đã đóng hoặc không thuộc tài khoản này.");
    }

    public async Task<Result> BuyAsync(int listingId, decimal expectedPrice)
    {
        var id = PlayerId;
        await using var db = await factory.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var now = DateTime.UtcNow;
        // Giành quyền xử lý đúng một tin. Bất kỳ lỗi nào bên dưới đều hoàn tác cả bước này.
        var changed = await Available(db).Where(l => l.Id == listingId && l.SellerId != id
                && l.Price == expectedPrice && l.Price > 0)
            .ExecuteUpdateAsync(s => s.SetProperty(l => l.BuyerId, id)
                .SetProperty(l => l.ClosedAt, now).SetProperty(l => l.UpdatedAt, now));
        if (changed != 1) return Result.Failure("Tin không còn khả dụng, giá đã đổi hoặc bạn là người bán.");
        var listing = await db.MarketListings.Include(l => l.Item).SingleAsync(l => l.Id == listingId);
        if (!await Players(db).AnyAsync(p => p.Id == id) ||
            !await db.OrderItems.AnyAsync(o => o.GameId == listing.Item.GameId && o.Order.UserId == id
                && o.Order.Status == OrderStatus.Completed))
            return Result.Failure("Bạn cần sở hữu game để mua vật phẩm.");
        var wallets = await db.Wallets.Where(w => w.UserId == id || w.UserId == listing.SellerId)
            .ToDictionaryAsync(w => w.UserId);
        if (!wallets.TryGetValue(id, out var buyer) || !wallets.TryGetValue(listing.SellerId, out var seller))
            return Result.Failure("Không tìm thấy ví giao dịch.");
        if (buyer.Balance < listing.Price) return Result.Failure("Số dư ví không đủ.");

        void Record(Wallet wallet, decimal amount, TransactionType type)
        {
            wallet.Balance += amount;
            wallet.UpdatedAt = now;
            db.Transactions.Add(new Transaction
            {
                UserId = wallet.UserId, WalletId = wallet.Id, Amount = amount, Type = type,
                Status = TransactionStatus.Success, CreatedAt = now,
                Description = $"Chợ #{listing.Id} · {listing.Item.Name}"
            });
        }
        Record(buyer, -listing.Price, TransactionType.MarketPurchase);
        Record(seller, listing.Price, TransactionType.MarketSale);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return Result.Success();
    }
}
