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

    private readonly IEmailService? _emailService;
    public bool DemoPaymentsEnabled { get; }

    public CartService(
        IDbContextFactory<PipeHubDbContext> contextFactory,
        CurrentUserContext currentUser,
        ILogService logService, IEmailService? emailService = null, DemoPayments? demo = null)
    {
        _contextFactory = contextFactory;
        _currentUser = currentUser;
        _logService = logService;
        _emailService = emailService;
        DemoPaymentsEnabled = demo is not null;
    }

    public async Task<Result> AddAsync(int gameId)
    {
        if (!_currentUser.UserId.HasValue)
        {
            throw new AppException("Bạn chưa đăng nhập.");
        }

        var userId = _currentUser.UserId.Value;
        await using var context = await _contextFactory.CreateDbContextAsync();

        if (!_currentUser.HasPlayerAccess) return Result.Failure("Chỉ người chơi có thể thêm game vào giỏ.");
        if (await context.OrderItems.AnyAsync(i => i.GameId == gameId && i.Order.UserId == userId
            && i.Order.Status == OrderStatus.Pending))
            return Result.Failure("Game đã có trong đơn chờ thanh toán. Hãy xem Lịch sử đơn hàng.");

        var game = await context.Games.FirstOrDefaultAsync(g => g.Id == gameId);
        if (game is null || game.IsDeleted)
        {
            return Result.Failure("Không tìm thấy game này trong cửa hàng.");
        }

        if (game.Status != GameStatus.Approved)
        {
            return Result.Failure("Game chưa được duyệt hoặc đã bị ẩn.");
        }

        var alreadyOwned = await Ownership.OwnsAsync(context, gameId, userId);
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
            UnitPrice = c.Game == null ? 0 : EffectivePrice(c.Game),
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

    public async Task<Result<CheckoutResultDto>> CheckoutAsync(string paymentMethod, bool useWallet,
        IReadOnlyList<CartItemDto>? expectedItems = null)
    {
        if (!_currentUser.UserId.HasValue)
        {
            throw new AppException("Bạn chưa đăng nhập.");
        }

        if (!_currentUser.HasPlayerAccess) return Result<CheckoutResultDto>.Failure("Chỉ người chơi có thể thanh toán.");
        var method = (paymentMethod ?? string.Empty).Trim().ToLowerInvariant();
        bool simulated = method == DemoPayments.Method && DemoPaymentsEnabled;
        if (!simulated && method is not ("vietqr" or "wallet"))
        {
            return Result<CheckoutResultDto>.Failure("Phương thức thanh toán không hợp lệ. Chọn ví hoặc VietQR.");
        }

        if (simulated && expectedItems is not { Count: > 0 })
            return Result<CheckoutResultDto>.Failure("Cần xác nhận giỏ hàng trước khi giả lập.");
        if (method != "wallet" && useWallet)
            return Result<CheckoutResultDto>.Failure("Hãy chọn một phương thức thanh toán duy nhất.");

        var userId = _currentUser.UserId.Value;
        var now = DateTime.UtcNow;

        await using var context = await _contextFactory.CreateDbContextAsync();
        await using var transaction = await context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);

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

                var owned = await Ownership.OwnsAsync(context, item.GameId, userId);
                if (owned)
                {
                    return Result<CheckoutResultDto>.Failure($"Bạn đã sở hữu '{game.Title}'. Vui lòng xóa khỏi giỏ hàng.");
                }

                // Luôn tính lại giá theo giá/sale hiện tại để tránh giá cũ trong giỏ.
                item.UnitPrice = EffectivePrice(game);
            }

            if (items.Any(c => c.Quantity != 1 || c.UnitPrice < 0))
                return Result<CheckoutResultDto>.Failure("Giá hoặc số lượng game không hợp lệ.");

            if (expectedItems != null && !items.OrderBy(i => i.GameId).Select(i => (i.GameId, i.UnitPrice))
                .SequenceEqual(expectedItems.OrderBy(i => i.GameId).Select(i => (i.GameId, i.UnitPrice))))
                return Result<CheckoutResultDto>.Failure("Giỏ hàng hoặc giá đã thay đổi. Quay lại giỏ để kiểm tra và xác nhận lại.");

            var ids = items.Select(i => i.GameId).ToArray();
            if (await context.OrderItems.AnyAsync(i => ids.Contains(i.GameId) && i.Order.UserId == userId
                    && i.Order.Status == OrderStatus.Pending))
                return Result<CheckoutResultDto>.Failure("Một game đã có trong đơn chờ thanh toán. Hãy xem Lịch sử đơn hàng.");

            var total = items.Sum(c => c.UnitPrice);
            if ((method == "vietqr" || simulated) && total == 0)
                return Result<CheckoutResultDto>.Failure("Game miễn phí không cần chuyển khoản.");

            var wallet = await context.Wallets.FirstOrDefaultAsync(w => w.UserId == userId);
            if (wallet is null)
            {
                return Result<CheckoutResultDto>.Failure("Không tìm thấy ví của bạn. Vui lòng liên hệ Admin.");
            }

            var walletApplied = method == "wallet" ? total : 0m;
            var remaining = simulated ? 0m : total - walletApplied;

            if (walletApplied > wallet.Balance)
            {
                return Result<CheckoutResultDto>.Failure(
                    $"Số dư ví không đủ. Cần {walletApplied:N0}đ, hiện có {wallet.Balance:N0}đ.");
            }

            var isCompleted = method == "wallet" || simulated;
            var orderCode = $"ORD-{now:yyyyMMddHHmmss}-{Random.Shared.Next(1000, 9999)}";
            var note = simulated ? "VietQR · Giả lập thanh toán, không phát sinh chuyển tiền." : isCompleted
                ? total == 0 ? "Nhận game miễn phí" : $"Thanh toán bằng ví — {items.Count} game"
                : $"VietQR — đã dùng ví {walletApplied:N0}đ, còn lại {remaining:N0}đ. Chờ chuyển khoản.";

            var order = new Order
            {
                OrderCode = orderCode,
                UserId = userId,
                TotalAmount = total,
                PaymentMethod = method,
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
                var allocation = await OrderKeys.AssignAsync(context, order, now);
                if (!allocation.IsSuccess) return Result<CheckoutResultDto>.Failure(allocation.ErrorMessage!);
            }

            if (walletApplied > 0)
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
            var email = isCompleted && !simulated && _emailService != null
                ? await context.Users.Where(u => u.Id == userId).Select(u => u.Email).SingleAsync()
                : null;
            await transaction.CommitAsync();
            if (!string.IsNullOrWhiteSpace(email))
                _ = _emailService!.SendEmailAsync(email, "Xác nhận đơn hàng - Pipe Hub",
                    $"<p>Đơn {orderCode} gồm {items.Count} game đã hoàn tất. Tổng tiền {total:N0} đ.</p>");

            _ = _logService.WriteAsync(
                action: "CheckoutCart",
                details: $"User {_currentUser.Username} thanh toán giỏ hàng {method} - đơn {orderCode} ({total:N0}đ)",
                userId: userId,
                entityName: nameof(Order),
                entityId: order.Id);

            return Result<CheckoutResultDto>.Success(new CheckoutResultDto
            {
                Success = true,
                Message = simulated ? $"Đã giả lập thanh toán đơn {orderCode}." : isCompleted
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
