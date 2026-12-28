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
/// Trung tâm hỗ trợ: ticket Open → InProgress → Waiting → Resolved → Closed.
/// Không dùng ASP.NET/HttpContext; mọi ngữ cảnh lấy từ CurrentUserContext.
/// </summary>
public class SupportService : ISupportService
{
    private const int MaxTitleLength = 200;
    private const int MaxDescriptionLength = 2000;
    private const int MaxMessageLength = 2000;
    private const int MaxOrderCodeLength = 30;

    private static readonly Dictionary<string, string> CategoryAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["PaymentIssue"] = "PaymentIssue",
        ["Payment"] = "PaymentIssue",
        ["Thanh toán"] = "PaymentIssue",
        ["Thanh toán / Chưa nhận key"] = "PaymentIssue",
        ["Chưa nhận key"] = "PaymentIssue",
        ["AccountIssue"] = "AccountIssue",
        ["Account"] = "AccountIssue",
        ["Tài khoản"] = "AccountIssue",
        ["Tài khoản / Bảo mật"] = "AccountIssue",
        ["Bảo mật"] = "AccountIssue",
        ["GameTechnical"] = "GameTechnical",
        ["Technical"] = "GameTechnical",
        ["Lỗi game"] = "GameTechnical",
        ["Lỗi game / Cấu hình"] = "GameTechnical",
        ["Cấu hình"] = "GameTechnical",
        ["RefundRequest"] = "RefundRequest",
        ["Refund"] = "RefundRequest",
        ["Hoàn tiền"] = "RefundRequest",
        ["Yêu cầu hoàn tiền"] = "RefundRequest",
        ["Other"] = "Other",
        ["Khác"] = "Other"
    };

    private static readonly Dictionary<string, string> StatusAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Open"] = "Open",
        ["Đang chờ xử lý"] = "Open",
        ["InProgress"] = "InProgress",
        ["In Progress"] = "InProgress",
        ["Đang tiếp nhận"] = "InProgress",
        ["Waiting"] = "Waiting",
        ["WaitingForUser"] = "Waiting",
        ["Waiting For User"] = "Waiting",
        ["Chờ phản hồi"] = "Waiting",
        ["Chờ phản hồi từ khách"] = "Waiting",
        ["Resolved"] = "Resolved",
        ["Đã giải quyết"] = "Resolved",
        ["Closed"] = "Closed",
        ["Đã đóng"] = "Closed"
    };

    private static readonly string[] ValidStatuses = { "Open", "InProgress", "Waiting", "Resolved", "Closed" };

    private readonly IDbContextFactory<PipeHubDbContext> _contextFactory;
    private readonly CurrentUserContext _currentUser;
    private readonly INotificationService _notificationService;
    private readonly ILogService _logService;

    public SupportService(
        IDbContextFactory<PipeHubDbContext> contextFactory,
        CurrentUserContext currentUser,
        INotificationService notificationService,
        ILogService logService)
    {
        _contextFactory = contextFactory;
        _currentUser = currentUser;
        _notificationService = notificationService;
        _logService = logService;
    }

    public async Task<IReadOnlyList<SupportTicketDto>> GetMineAsync()
    {
        if (!_currentUser.UserId.HasValue)
        {
            throw new AppException("Bạn chưa đăng nhập.");
        }

        await using var context = await _contextFactory.CreateDbContextAsync();
        var tickets = await LoadTickets(context)
            .Where(t => t.UserId == _currentUser.UserId.Value)
            .OrderByDescending(t => t.CreatedAt)
            .ThenByDescending(t => t.Id)
            .ToListAsync();

        return tickets.Select(ToDto).ToList();
    }

    public async Task<IReadOnlyList<SupportTicketDto>> GetAllAsync(string? status = null, string? category = null)
    {
        if (!_currentUser.IsAdmin)
        {
            throw new AppException("Chỉ Admin mới xem được tất cả yêu cầu hỗ trợ.");
        }

        await using var context = await _contextFactory.CreateDbContextAsync();
        var query = LoadTickets(context);

        var statusFilter = NormalizeStatus(status);
        if (statusFilter is not null)
        {
            query = query.Where(t => t.Status == statusFilter);
        }
        else if (!string.IsNullOrWhiteSpace(status))
        {
            query = query.Where(t => t.Status == status.Trim());
        }

        var categoryFilter = NormalizeCategory(category);
        if (categoryFilter is not null)
        {
            query = query.Where(t => t.Category == categoryFilter);
        }
        else if (!string.IsNullOrWhiteSpace(category))
        {
            query = query.Where(t => t.Category == category.Trim());
        }

        var tickets = await query
            .OrderByDescending(t => t.CreatedAt)
            .ThenByDescending(t => t.Id)
            .ToListAsync();

        return tickets.Select(ToDto).ToList();
    }

    public async Task<Result<SupportTicketDto>> GetAsync(int id)
    {
        if (!_currentUser.UserId.HasValue)
        {
            throw new AppException("Bạn chưa đăng nhập.");
        }

        await using var context = await _contextFactory.CreateDbContextAsync();
        var ticket = await LoadTickets(context).FirstOrDefaultAsync(t => t.Id == id);

        if (ticket is null)
        {
            return Result<SupportTicketDto>.Failure($"Không tìm thấy yêu cầu hỗ trợ #{id}.");
        }

        if (!_currentUser.IsAdmin && ticket.UserId != _currentUser.UserId.Value)
        {
            return Result<SupportTicketDto>.Failure("Bạn không có quyền xem yêu cầu hỗ trợ này.");
        }

        return Result<SupportTicketDto>.Success(ToDto(ticket));
    }

    public async Task<Result<SupportTicketDto>> CreateAsync(
        string title,
        string category,
        string description,
        string? orderCode = null,
        string? attachmentUrl = null)
    {
        if (!_currentUser.UserId.HasValue)
        {
            throw new AppException("Bạn chưa đăng nhập.");
        }

        var cleanTitle = (title ?? string.Empty).Trim();
        var cleanDescription = (description ?? string.Empty).Trim();

        if (cleanTitle.Length == 0)
        {
            return Result<SupportTicketDto>.Failure("Vui lòng nhập tiêu đề yêu cầu hỗ trợ.");
        }

        if (cleanTitle.Length > MaxTitleLength)
        {
            return Result<SupportTicketDto>.Failure($"Tiêu đề tối đa {MaxTitleLength} ký tự.");
        }

        if (cleanDescription.Length == 0)
        {
            return Result<SupportTicketDto>.Failure("Vui lòng mô tả chi tiết vấn đề của bạn.");
        }

        if (cleanDescription.Length > MaxDescriptionLength)
        {
            return Result<SupportTicketDto>.Failure($"Mô tả tối đa {MaxDescriptionLength} ký tự.");
        }

        var normalizedCategory = NormalizeCategory(category);
        if (normalizedCategory is null)
        {
            return Result<SupportTicketDto>.Failure("Danh mục không hợp lệ. Vui lòng chọn lại.");
        }

        var cleanOrderCode = string.IsNullOrWhiteSpace(orderCode) ? null : orderCode.Trim().ToUpperInvariant();
        if (cleanOrderCode is not null && cleanOrderCode.Length > MaxOrderCodeLength)
        {
            return Result<SupportTicketDto>.Failure("Mã đơn tối đa 30 ký tự.");
        }

        var userId = _currentUser.UserId.Value;
        await using var context = await _contextFactory.CreateDbContextAsync();

        if (cleanOrderCode is not null)
        {
            var ownerId = await context.Orders
                .AsNoTracking()
                .Where(o => o.OrderCode == cleanOrderCode)
                .Select(o => (int?)o.UserId)
                .FirstOrDefaultAsync();

            if (ownerId.HasValue && ownerId.Value != userId)
            {
                return Result<SupportTicketDto>.Failure("Mã đơn không thuộc tài khoản của bạn.");
            }
        }

        var ticket = new SupportTicket
        {
            Title = cleanTitle,
            Category = normalizedCategory,
            Description = cleanDescription,
            OrderCode = cleanOrderCode,
            AttachmentUrl = string.IsNullOrWhiteSpace(attachmentUrl) ? null : attachmentUrl.Trim(),
            Status = "Open",
            Priority = normalizedCategory == "RefundRequest" ? "High" : "Medium",
            UserId = userId,
            CreatedAt = DateTime.UtcNow
        };

        context.SupportTickets.Add(ticket);
        await context.SaveChangesAsync();

        await _notificationService.CreateAsync(
            userId,
            $"Đã gửi yêu cầu hỗ trợ #{ticket.Id}",
            $"Chúng tôi đã tiếp nhận yêu cầu \"{ticket.Title}\" và sẽ phản hồi trong vòng 24 giờ.",
            "Support");

        _ = _logService.WriteAsync(
            action: "CreateSupportTicket",
            details: $"User {_currentUser.Username} gửi ticket #{ticket.Id} ({normalizedCategory})",
            userId: userId,
            entityName: nameof(SupportTicket),
            entityId: ticket.Id);

        var dto = ToDto(ticket) with { UserName = _currentUser.Username ?? string.Empty };
        return Result<SupportTicketDto>.Success(dto);
    }

    public async Task<Result<SupportMessageDto>> ReplyAsync(
        int id,
        string content,
        string? attachmentUrl,
        bool asAdmin)
    {
        if (!_currentUser.UserId.HasValue)
        {
            throw new AppException("Bạn chưa đăng nhập.");
        }

        if (asAdmin && !_currentUser.IsAdmin)
        {
            throw new AppException("Chỉ Admin mới được phản hồi với tư cách quản trị viên.");
        }

        var cleanContent = (content ?? string.Empty).Trim();
        if (cleanContent.Length == 0)
        {
            return Result<SupportMessageDto>.Failure("Vui lòng nhập nội dung phản hồi.");
        }

        if (cleanContent.Length > MaxMessageLength)
        {
            cleanContent = cleanContent[..MaxMessageLength];
        }

        var userId = _currentUser.UserId.Value;
        await using var context = await _contextFactory.CreateDbContextAsync();
        await using var transaction = await context.Database.BeginTransactionAsync();

        try
        {
            var ticket = await LoadTickets(context, asNoTracking: false).FirstOrDefaultAsync(t => t.Id == id);
            if (ticket is null)
            {
                return Result<SupportMessageDto>.Failure($"Không tìm thấy yêu cầu hỗ trợ #{id}.");
            }

            if (!asAdmin && ticket.UserId != userId)
            {
                return Result<SupportMessageDto>.Failure("Bạn không có quyền phản hồi yêu cầu hỗ trợ này.");
            }

            if (string.Equals(ticket.Status, "Closed", StringComparison.OrdinalIgnoreCase))
            {
                return Result<SupportMessageDto>.Failure("Ticket đã đóng, không thể gửi thêm phản hồi.");
            }

            var message = new SupportTicketMessage
            {
                TicketId = ticket.Id,
                SenderId = userId,
                SenderRole = asAdmin ? "Admin" : "User",
                Content = cleanContent,
                AttachmentUrl = string.IsNullOrWhiteSpace(attachmentUrl) ? null : attachmentUrl.Trim(),
                CreatedAt = DateTime.UtcNow
            };
            context.SupportTicketMessages.Add(message);

            if (asAdmin)
            {
                ticket.Status = "Waiting";
            }
            else if (string.Equals(ticket.Status, "Waiting", StringComparison.OrdinalIgnoreCase)
                     || string.Equals(ticket.Status, "Resolved", StringComparison.OrdinalIgnoreCase))
            {
                ticket.Status = "InProgress";
            }

            ticket.UpdatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync();
            await transaction.CommitAsync();

            if (asAdmin)
            {
                await _notificationService.CreateAsync(
                    ticket.UserId,
                    $"Admin đã phản hồi ticket #{ticket.Id}",
                    $"Yêu cầu \"{ticket.Title}\" có phản hồi mới: {cleanContent}",
                    "Support");
            }

            _ = _logService.WriteAsync(
                action: "ReplySupportTicket",
                details: $"Ticket #{ticket.Id} phản hồi bởi {(asAdmin ? "Admin" : "User")} {_currentUser.Username}",
                userId: userId,
                entityName: nameof(SupportTicket),
                entityId: ticket.Id);

            return Result<SupportMessageDto>.Success(new SupportMessageDto
            {
                Id = message.Id,
                SenderName = asAdmin ? "Admin Pipe Hub" : (ticket.User?.Username ?? _currentUser.Username ?? string.Empty),
                SenderRole = message.SenderRole,
                Content = message.Content,
                AttachmentUrl = message.AttachmentUrl,
                CreatedAt = message.CreatedAt
            });
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<Result> SetStatusAsync(int id, string status)
    {
        if (!_currentUser.UserId.HasValue)
        {
            throw new AppException("Bạn chưa đăng nhập.");
        }

        var normalizedStatus = NormalizeStatus(status);
        if (normalizedStatus is null || !ValidStatuses.Contains(normalizedStatus, StringComparer.Ordinal))
        {
            return Result.Failure($"Trạng thái không hợp lệ. Chọn một trong: {string.Join(", ", ValidStatuses)}.");
        }

        await using var context = await _contextFactory.CreateDbContextAsync();
        var ticket = await context.SupportTickets
            .Include(t => t.User)
            .FirstOrDefaultAsync(t => t.Id == id);
        if (ticket is null)
        {
            return Result.Failure($"Không tìm thấy yêu cầu hỗ trợ #{id}.");
        }

        if (!_currentUser.IsAdmin)
        {
            if (ticket.UserId != _currentUser.UserId.Value)
            {
                return Result.Failure("Bạn không có quyền thay đổi yêu cầu hỗ trợ này.");
            }

            if (normalizedStatus is not ("Resolved" or "Closed"))
            {
                return Result.Failure("Bạn chỉ có thể đánh dấu yêu cầu của mình là đã giải quyết hoặc đã đóng.");
            }
        }

        var oldStatus = ticket.Status;
        ticket.Status = normalizedStatus;
        ticket.UpdatedAt = DateTime.UtcNow;
        await context.SaveChangesAsync();

        if (_currentUser.IsAdmin && ticket.UserId != _currentUser.UserId.Value)
        {
            await _notificationService.CreateAsync(
                ticket.UserId,
                $"Cập nhật ticket #{ticket.Id}",
                $"Trạng thái yêu cầu \"{ticket.Title}\" đã đổi từ {oldStatus} sang {normalizedStatus}.",
                "Support");
        }

        _ = _logService.WriteAsync(
            action: "SetSupportTicketStatus",
            details: $"Ticket #{ticket.Id}: {oldStatus} → {normalizedStatus}",
            userId: _currentUser.UserId,
            entityName: nameof(SupportTicket),
            entityId: ticket.Id);

        return Result.Success($"Đã cập nhật trạng thái ticket #{ticket.Id}.");
    }

    public async Task<Result> QuickRefundAsync(int ticketId)
    {
        if (!_currentUser.IsAdmin)
        {
            throw new AppException("Chỉ Admin mới được xử lý hoàn tiền nhanh.");
        }

        await using var context = await _contextFactory.CreateDbContextAsync();
        await using var transaction = await context.Database.BeginTransactionAsync();

        try
        {
            var ticket = await LoadTickets(context, asNoTracking: false).FirstOrDefaultAsync(t => t.Id == ticketId);
            if (ticket is null)
            {
                return Result.Failure($"Không tìm thấy yêu cầu hỗ trợ #{ticketId}.");
            }

            if (string.IsNullOrWhiteSpace(ticket.OrderCode))
            {
                return Result.Failure("Ticket chưa gắn mã đơn hàng nên chưa hoàn tiền tự động được. Hãy bổ sung mã đơn trong nội dung hoặc tạo ticket hoàn tiền kèm mã đơn.");
            }

            var order = await context.Orders
                .Include(o => o.Keys)
                .FirstOrDefaultAsync(o => o.OrderCode == ticket.OrderCode);
            if (order is null)
            {
                return Result.Failure($"Không tìm thấy đơn hàng '{ticket.OrderCode}' trong hệ thống.");
            }

            if (order.PaymentMethod == DemoPayments.Method)
                return Result.Failure("Đơn giả lập không phát sinh thanh toán nên không thể hoàn tiền vào ví.");
            if (order.Status == OrderStatus.Refunded)
            {
                return Result.Failure($"Đơn {order.OrderCode} đã được hoàn tiền trước đó.");
            }

            if (order.Status != OrderStatus.Completed)
            {
                return Result.Failure($"Chỉ hoàn tiền được cho đơn đã thanh toán (Completed). Đơn {order.OrderCode} hiện ở trạng thái {order.Status}.");
            }

            var wallet = await context.Wallets.FirstOrDefaultAsync(w => w.UserId == order.UserId);
            if (wallet is null)
            {
                return Result.Failure($"Không tìm thấy ví của người mua đơn {order.OrderCode}.");
            }

            foreach (var key in order.Keys)
            {
                key.Status = KeyStatus.Revoked;
                key.UpdatedAt = DateTime.UtcNow;
            }

            wallet.Balance += order.TotalAmount;
            wallet.UpdatedAt = DateTime.UtcNow;
            context.Transactions.Add(new Transaction
            {
                UserId = order.UserId,
                WalletId = wallet.Id,
                Amount = order.TotalAmount,
                Type = TransactionType.Refund,
                Status = TransactionStatus.Success,
                Description = $"Hoàn tiền đơn {order.OrderCode} qua ticket #{ticket.Id}",
                CreatedAt = DateTime.UtcNow
            });

            order.Status = OrderStatus.Refunded;
            order.UpdatedAt = DateTime.UtcNow;

            var note = $"Đã hoàn tiền {order.TotalAmount:N0}đ vào ví và thu hồi key của đơn {order.OrderCode}.";

            context.SupportTicketMessages.Add(new SupportTicketMessage
            {
                TicketId = ticket.Id,
                SenderId = _currentUser.UserId ?? 0,
                SenderRole = "System",
                Content = note,
                CreatedAt = DateTime.UtcNow
            });

            ticket.Status = "Resolved";
            ticket.UpdatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync();
            await transaction.CommitAsync();

            await _notificationService.CreateAsync(
                ticket.UserId,
                $"Yêu cầu hoàn tiền #{ticket.Id} đã được xử lý",
                note,
                "Refund");

            _ = _logService.WriteAsync(
                action: "QuickRefund",
                details: $"Admin {_currentUser.Username} xử lý nhanh hoàn tiền ticket #{ticket.Id} (đơn {ticket.OrderCode ?? "—"})",
                userId: _currentUser.UserId,
                entityName: nameof(SupportTicket),
                entityId: ticket.Id);

            return Result.Success($"Đã hoàn tiền {order.TotalAmount:N0}đ cho đơn {order.OrderCode} (ticket #{ticket.Id}). Key đã bị thu hồi, tiền đã cộng vào ví người mua.");
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    private static IQueryable<SupportTicket> LoadTickets(PipeHubDbContext context, bool asNoTracking = true)
    {
        var query = context.SupportTickets
            .Include(t => t.User)
            .Include(t => t.Messages);

        return asNoTracking ? query.AsNoTracking() : query;
    }

    private static string? NormalizeCategory(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return CategoryAliases.TryGetValue(value.Trim(), out var canonical) ? canonical : null;
    }

    private static string? NormalizeStatus(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return StatusAliases.TryGetValue(value.Trim(), out var canonical) ? canonical : null;
    }

    private static SupportTicketDto ToDto(SupportTicket ticket) => new()
    {
        Id = ticket.Id,
        Title = ticket.Title,
        Category = ticket.Category,
        Description = ticket.Description,
        OrderCode = ticket.OrderCode,
        AttachmentUrl = ticket.AttachmentUrl,
        Status = ticket.Status,
        Priority = ticket.Priority,
        CreatedAt = ticket.CreatedAt,
        UpdatedAt = ticket.UpdatedAt,
        UserName = ticket.User?.Username ?? string.Empty,
        Messages = ticket.Messages
            .OrderBy(m => m.CreatedAt)
            .ThenBy(m => m.Id)
            .Select(m => new SupportMessageDto
            {
                Id = m.Id,
                SenderName = SenderName(m, ticket.User?.Username),
                SenderRole = m.SenderRole,
                Content = m.Content,
                AttachmentUrl = m.AttachmentUrl,
                CreatedAt = m.CreatedAt
            })
            .ToList()
    };

    private static string SenderName(SupportTicketMessage message, string? ownerName)
    {
        if (string.Equals(message.SenderRole, "Admin", StringComparison.OrdinalIgnoreCase))
        {
            return "Admin Pipe Hub";
        }

        if (string.Equals(message.SenderRole, "System", StringComparison.OrdinalIgnoreCase))
        {
            return "Hệ thống";
        }

        return ownerName ?? "Người dùng";
    }
}
