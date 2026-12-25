using Pipe_Hub.BLL.Common;
using Pipe_Hub.BLL.DTOs;

namespace Pipe_Hub.BLL.Interfaces;

/// <summary>Trung tâm hỗ trợ: ticket 5 trạng thái + timeline tin nhắn.</summary>
public interface ISupportService
{
    /// <summary>Ticket của người dùng hiện tại (mới nhất trước).</summary>
    Task<IReadOnlyList<SupportTicketDto>> GetMineAsync();

    /// <summary>Admin: mọi ticket, lọc theo trạng thái / danh mục (tùy chọn).</summary>
    Task<IReadOnlyList<SupportTicketDto>> GetAllAsync(string? status = null, string? category = null);

    /// <summary>Chi tiết ticket. Player chỉ xem ticket của mình.</summary>
    Task<Result<SupportTicketDto>> GetAsync(int id);

    Task<Result<SupportTicketDto>> CreateAsync(
        string title,
        string category,
        string description,
        string? orderCode = null,
        string? attachmentUrl = null);

    /// <summary>Phản hồi ticket. asAdmin=true chỉ khi người dùng hiện tại là Admin.</summary>
    Task<Result<SupportMessageDto>> ReplyAsync(int id, string content, string? attachmentUrl, bool asAdmin);

    /// <summary>Đổi trạng thái: Open / InProgress / Waiting / Resolved / Closed.</summary>
    Task<Result> SetStatusAsync(int id, string status);

    /// <summary>Admin xử lý nhanh yêu cầu hoàn tiền gắn với ticket.</summary>
    Task<Result> QuickRefundAsync(int ticketId);
}
