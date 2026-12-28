using Microsoft.EntityFrameworkCore;
using Pipe_Hub.BLL.Common;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.DAL.Data;
using Pipe_Hub.DAL.Entities;
using Pipe_Hub.DAL.Enums;

namespace Pipe_Hub.BLL.Services;

public partial class OrderService
{
    public async Task<Result> ResolveVietQrAsync(int orderId, VietQrDecision decision, string? reason = null)
    {
        if (_currentUser.UserId is not int actorId || !Enum.IsDefined(decision))
            return Result.Failure("Yêu cầu không hợp lệ.");
        bool cancel = decision == VietQrDecision.Cancel;
        if (cancel ? !_currentUser.HasPlayerAccess : !_currentUser.IsAdmin)
            return Result.Failure("Bạn không có quyền xử lý đơn này.");
        if (decision == VietQrDecision.Reject && (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 300))
            return Result.Failure("Vui lòng nhập lý do từ chối (tối đa 300 ký tự).");

        await using var db = await _contextFactory.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var now = DateTime.UtcNow;
        var status = decision switch
        {
            VietQrDecision.Confirm => OrderStatus.Completed,
            VietQrDecision.Reject => OrderStatus.Rejected,
            _ => OrderStatus.Cancelled
        };
        string note = decision switch
        {
            VietQrDecision.Confirm => "VietQR · Đã xác nhận chuyển khoản.",
            VietQrDecision.Reject => $"VietQR · Từ chối: {reason!.Trim()}",
            _ => "VietQR · Người mua đã hủy đơn."
        };

        // Chỉ một người có thể chuyển trạng thái. Mọi thay đổi bị hoàn tác nếu thiếu mã.
        var changed = await db.Orders.Where(o => o.Id == orderId && o.Status == OrderStatus.Pending
                && o.PaymentMethod == "vietqr" && (!cancel || o.UserId == actorId))
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, status)
                .SetProperty(o => o.Note, note).SetProperty(o => o.UpdatedAt, now));
        if (changed != 1) return Result.Failure("Không tìm thấy đơn VietQR đang chờ xử lý hoặc đơn đã thay đổi.");

        var order = await db.Orders.Include(o => o.Items).Include(o => o.User).SingleAsync(o => o.Id == orderId);
        if (decision == VietQrDecision.Confirm)
        {
            if (order.User.DeletedAt != null || !order.User.IsActive)
                return Result.Failure("Tài khoản mua hàng đang bị khóa hoặc đã xóa.");
            var allocation = await OrderKeys.AssignAsync(db, order, now);
            if (!allocation.IsSuccess) return allocation;

            // Thanh toán ngoài ví. Không thay đổi số dư của người mua.
            db.Transactions.Add(new Transaction
            {
                UserId = order.UserId, Type = TransactionType.Purchase, Status = TransactionStatus.Success,
                Amount = -order.TotalAmount, Description = $"Chuyển khoản VietQR - đơn {order.OrderCode}", CreatedAt = now
            });
        }
        if (!cancel)
        {
            db.LogEntries.Add(new LogEntry
            {
                Action = $"Notification:Order{status}", EntityName = nameof(Order), EntityId = order.Id,
                UserId = order.UserId, Details = $"Đơn {order.OrderCode} · {note}", CreatedAt = now
            });
            await db.SaveChangesAsync();
        }
        await tx.CommitAsync();
        _ = _logService.WriteAsync($"VietQR{decision}", note, actorId, nameof(Order), orderId);
        return Result.Success(note);
    }
}

/// <summary>
/// Bằng chứng sở hữu duy nhất: có OrderItem trong đơn Completed của user
/// (khớp LibraryService và GamePackageService). GameKey chỉ là mã phụ, không bắt buộc.
/// </summary>
internal static class Ownership
{
    internal static Task<bool> OwnsAsync(PipeHubDbContext db, int gameId, int userId,
        int? excludeOrderId = null, CancellationToken ct = default) =>
        db.OrderItems.AnyAsync(i => i.GameId == gameId
            && i.Order.UserId == userId
            && i.Order.Status == OrderStatus.Completed
            && (!excludeOrderId.HasValue || i.OrderId != excludeOrderId.Value), ct);
}

internal static class OrderKeys
{
    // Gọi trong giao dịch của đơn hàng. GameKey là tuỳ chọn: nếu còn mã Available thì gắn 1 mã
    // vào đơn (để xem/xuất), nếu hết mã thì đơn vẫn hoàn tất và game vào Thư viện như Steam.
    internal static async Task<Result> AssignAsync(PipeHubDbContext db, Order order, DateTime now)
    {
        if (order.Items.Count == 0 || order.Items.Any(i => i.Quantity != 1 || i.UnitPrice < 0)
            || order.Items.Select(i => i.GameId).Distinct().Count() != order.Items.Count
            || order.Items.Sum(i => i.UnitPrice) != order.TotalAmount)
            return Result.Failure("Chi tiết đơn không hợp lệ. Vui lòng kiểm tra số lượng và tổng tiền.");

        foreach (var item in order.Items.OrderBy(i => i.GameId))
        {
            var gameId = item.GameId;
            if (await Ownership.OwnsAsync(db, gameId, order.UserId, excludeOrderId: order.Id))
                return Result.Failure("Người mua đã sở hữu một trò chơi trong đơn. Vui lòng đối soát lại.");
            if (!await db.Games.AnyAsync(g => g.Id == gameId && !g.IsDeleted && g.Status == GameStatus.Approved))
                return Result.Failure($"Game #{gameId} hiện không còn trên cửa hàng.");

            // Giá đã chốt trong đơn. Game miễn phí vẫn tạo mã nội bộ để có biên lai trong đơn.
            if (item.UnitPrice == 0)
            {
                db.GameKeys.Add(new GameKey
                {
                    GameId = gameId, OrderId = order.Id, Status = KeyStatus.Activated,
                    Key = $"PIPE-FREE-{Guid.NewGuid():N}", ActivatedAt = now
                });
                continue;
            }

            var id = await db.GameKeys.Where(k => k.GameId == gameId && k.Status == KeyStatus.Available
                    && k.OrderId == null && !k.Game.IsDeleted && k.Game.Status == GameStatus.Approved)
                .OrderBy(k => k.Id).Select(k => (int?)k.Id).FirstOrDefaultAsync();
            if (id is null) continue; // Hết mã key → không sao, quyền sở hữu vẫn có từ đơn Completed.

            var assigned = await db.GameKeys.Where(k => k.Id == id && k.Status == KeyStatus.Available && k.OrderId == null)
                .ExecuteUpdateAsync(s => s.SetProperty(k => k.Status, KeyStatus.Activated)
                    .SetProperty(k => k.OrderId, order.Id).SetProperty(k => k.ActivatedAt, now));
            if (assigned != 1) continue; // Mã vừa bị đơn khác lấy → bỏ qua, không chặn đơn.
        }
        return Result.Success();
    }
}
