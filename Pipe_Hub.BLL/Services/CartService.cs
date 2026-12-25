using Microsoft.EntityFrameworkCore;
using Pipe_Hub.BLL.Common;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.BLL.Security;
using Pipe_Hub.DAL.Data;
using Pipe_Hub.DAL.Entities;
using Pipe_Hub.DAL.Enums;

namespace Pipe_Hub.BLL.Services;

/// <summary>
/// Giỏ hàng + thanh toán: ví (Completed ngay) hoặc VietQR (Pending, chờ chuyển khoản).
/// Mọi thay đổi nằm trong 1 transaction; xóa giỏ cùng transaction để tránh checkout trùng.
/// </summary>
public class CartService : ICartService
{
    private readonly IDbContextFactory<PipeHubDbContext> _contextFactory;
    private readonly CurrentUserContext _currentUser;
    private readonly ILogService _logService;

    public CartService(
        IDbContextFactory<PipeHubDbContext> contextFactory,
        CurrentUserContext currentUser,
        ILogService logService)
    {
        _contextFactory = contextFactory;
        _currentUser = currentUser;
        _logService = logService;
    }

    public async Task<Result> AddAsync(int gameId)
    {
        if (!_currentUser.UserId.HasValue)
        {
            throw new AppException("Bạn chưa đăng nhập.");
        }

        var userId = _currentUser.UserId.Value;
        await using var context = await _contextFactory.CreateDbContextAsync();

        var game = await context.Games.FirstOrDefaultAsync(g => g.Id == gameId);
        if (game is null || game.IsDeleted)
        {
            return Result.Failure("Không tìm thấy game này trong cửa hàng.");
        }

        if (game.Status != GameStatus.Approved)
        {
            return Result.Failure("Game chưa được duyệt hoặc đã bị ẩn.");
        }

        var alreadyOwned = await context.GameKeys
            .AnyAsync(k => k.GameId == gameId
                        && k.Status == KeyStatus.Activated
                        && k.Order != null
                        && k.Order.UserId == userId);
        if (alreadyOwned)
        {
            return Result.Failure("Bạn đã sở hữu game này rồi.");
        }

        if (await context.CartItems.AnyAsync(c => c.UserId == userId && c.GameId == gameId))
        {
            return Result.Failure("Game này đã có trong giỏ hàng.");
        }

        context.CartItems.Add(new CartItem
        {
            UserId = userId,
            GameId = gameId,
            Quantity = 1,
            UnitPrice = EffectivePrice(game)
        });
        await context.SaveChangesAsync();

        _ = _logService.WriteAsync(
            action: "AddToCart",
            details: $"User {_currentUser.Username} thêm '{game.Title}' vào giỏ hàng",
            userId: userId,
            entityName: nameof(CartItem),
            entityId: gameId);

        return Result.Success($"Đã thêm '{game.Title}' vào giỏ hàng.");
    }

    public async Task<IReadOnlyList<CartItemDto>> GetAsync()
    {
        if (!_currentUser.UserId.HasValue)
        {
            throw new AppException("Bạn chưa đăng nhập.");
        }

        await using var context = await _contextFactory.CreateDbContextAsync();
        var items = await context.CartItems
            .AsNoTracking()
            .Include(c => c.Game)
            .Where(c => c.UserId == _currentUser.UserId.Value)
            .OrderBy(c => c.Id)
            .ToListAsync();

        return items.Select(c => new CartItemDto
        {
            GameId = c.GameId,
            Title = c.Game?.Title ?? string.Empty,
            UnitPrice = c.UnitPrice > 0 ? c.UnitPrice : (c.Game is null ? 0 : EffectivePrice(c.Game)),
            CoverImagePath = string.IsNullOrWhiteSpace(c.Game?.CoverImagePath) ? null : c.Game!.CoverImagePath
        }).ToList();
    }

    public async Task<Result> RemoveAsync(int gameId)
    {
        if (!_currentUser.UserId.HasValue)
        {
            throw new AppException("Bạn chưa đăng nhập.");
        }

        await using var context = await _contextFactory.CreateDbContextAsync();
        var item = await context.CartItems
            .FirstOrDefaultAsync(c => c.UserId == _currentUser.UserId.Value && c.GameId == gameId);

        if (item is null)
        {
            return Result.Failure("Game này không có trong giỏ hàng.");
        }

        context.CartItems.Remove(item);
        await context.SaveChangesAsync();

        _ = _logService.WriteAsync(
            action: "RemoveFromCart",
            details: $"User {_currentUser.Username} xóa game Id={gameId} khỏi giỏ hàng",
            userId: _currentUser.UserId,
            entityName: nameof(CartItem),
            entityId: gameId);

        return Result.Success("Đã xóa game khỏi giỏ hàng.");
    }

    public async Task<Result<CheckoutResultDto>> CheckoutAsync(string paymentMethod, bool useWallet)
    {
        if (!_currentUser.UserId.HasValue)
        {
            throw new AppException("Bạn chưa đăng nhập.");
        }

        var method = (paymentMethod ?? string.Empty).Trim().ToLowerInvariant();
        if (method is not ("vietqr" or "wallet"))
        {
            return Result<CheckoutResultDto>.Failure("Phương thức thanh toán không hợp lệ. Chọn ví hoặc VietQR.");
        }

        var userId = _currentUser.UserId.Value;
        var now = DateTime.UtcNow;

        await using var context = await _contextFactory.CreateDbContextAsync();
        await using var transaction = await context.Database.BeginTransactionAsync();

        try
        {
            var items = await context.CartItems
                .Include(c => c.Game)
                .Where(c => c.UserId == userId)
                .OrderBy(c => c.Id)
                .ToListAsync();

            if (items.Count == 0)
            {
                return Result<CheckoutResultDto>.Failure("Giỏ hàng của bạn đang trống.");
            }

            foreach (var item in items)
            {
                var game = item.Game;
                if (game is null || game.IsDeleted || game.Status != GameStatus.Approved)
                {
                    return Result<CheckoutResultDto>.Failure(
                        $"Game '{game?.Title ?? "Id " + item.GameId}' hiện không còn được bán. Vui lòng cập nhật giỏ hàng.");
                }

                var owned = await context.GameKeys
                    .AnyAsync(k => k.GameId == item.GameId
                                && k.Status == KeyStatus.Activated
                                && k.Order != null
                                && k.Order.UserId == userId);
                if (owned)
                {
                    return Result<CheckoutResultDto>.Failure($"Bạn đã sở hữu '{game.Title}'. Vui lòng xóa khỏi giỏ hàng.");
                }

                // Luôn tính lại giá theo giá/sale hiện tại để tránh giá cũ trong giỏ.
                item.UnitPrice = EffectivePrice(game);
            }

            // Game miễn phí vẫn tạo được đơn; chỉ chặn giá âm bất thường.
            if (items.Any(c => c.UnitPrice < 0))
            {
                return Result<CheckoutResultDto>.Failure("Giá game không hợp lệ.");
            }

            var total = items.Sum(c => c.UnitPrice * Math.Max(1, c.Quantity));

            var wallet = await context.Wallets.FirstOrDefaultAsync(w => w.UserId == userId);
            if (wallet is null)
            {
                return Result<CheckoutResultDto>.Failure("Không tìm thấy ví của bạn. Vui lòng liên hệ Admin.");
            }

            var walletApplied = method == "wallet" || useWallet ? total : 0m;
            var remaining = total - walletApplied;

            if (walletApplied > wallet.Balance)
            {
                return Result<CheckoutResultDto>.Failure(
                    $"Số dư ví không đủ. Cần {walletApplied:N0}đ, hiện có {wallet.Balance:N0}đ.");
            }

            var isCompleted = method == "wallet";
            var orderCode = $"ORD-{now:yyyyMMddHHmmss}-{Random.Shared.Next(1000, 9999)}";
            var note = isCompleted
                ? $"Thanh toán bằng ví — {string.Join(", ", items.Select(c => c.Game!.Title))}"
                : $"VietQR — đã dùng ví {walletApplied:N0}đ, còn lại {remaining:N0}đ. Chờ chuyển khoản.";

            var order = new Order
            {
                OrderCode = orderCode,
                UserId = userId,
                TotalAmount = total,
                Status = isCompleted ? OrderStatus.Completed : OrderStatus.Pending,
                Note = note,
                CreatedAt = now
            };
            context.Orders.Add(order);
            await context.SaveChangesAsync(); // Có Order.Id cho OrderItem.

            foreach (var item in items)
            {
                context.OrderItems.Add(new OrderItem
                {
                    OrderId = order.Id,
                    GameId = item.GameId,
                    Quantity = Math.Max(1, item.Quantity),
                    UnitPrice = item.UnitPrice
                });
            }

            if (isCompleted)
            {
                wallet.Balance -= total;
                wallet.UpdatedAt = now;
                context.Transactions.Add(new Transaction
                {
                    UserId = userId,
                    WalletId = wallet.Id,
                    Amount = -total,
                    Type = TransactionType.Purchase,
                    Status = TransactionStatus.Success,
                    Description = $"Thanh toán giỏ hàng - đơn {orderCode}",
                    CreatedAt = now
                });
            }

            context.CartItems.RemoveRange(items);
            await context.SaveChangesAsync();
            await transaction.CommitAsync();

            _ = _logService.WriteAsync(
                action: "CheckoutCart",
                details: $"User {_currentUser.Username} thanh toán giỏ hàng {method} - đơn {orderCode} ({total:N0}đ)",
                userId: userId,
                entityName: nameof(Order),
                entityId: order.Id);

            return Result<CheckoutResultDto>.Success(new CheckoutResultDto
            {
                Success = true,
                Message = isCompleted
                    ? $"Thanh toán thành công. Mã đơn {orderCode}."
                    : $"Đơn {orderCode} đã được tạo. Vui lòng chuyển khoản {remaining:N0}đ với nội dung mã đơn.",
                OrderCode = orderCode,
                Total = total,
                WalletApplied = walletApplied,
                Remaining = remaining,
                PaymentMethod = method,
                IsCompleted = isCompleted
            });
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync();
            return Result<CheckoutResultDto>.Failure(
                "Giao dịch bị xung đột do có thao tác đồng thời. Vui lòng thử lại.");
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    private static decimal EffectivePrice(Game game)
    {
        var now = DateTime.UtcNow;
        return game.SalePrice.HasValue
               && game.SaleStartAt.HasValue
               && game.SaleEndAt.HasValue
               && game.SaleStartAt.Value <= now
               && game.SaleEndAt.Value >= now
            ? game.SalePrice.Value
            : game.Price;
    }
}
