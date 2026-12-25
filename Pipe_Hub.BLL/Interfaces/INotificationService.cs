using Pipe_Hub.BLL.DTOs;

namespace Pipe_Hub.BLL.Interfaces;

/// <summary>
/// Thông báo nội bộ cho người dùng. Triển khai hiện tại ghi vào LogEntry
/// (action "Notification"), dùng chung với LogViewerForm / NotificationForm.
/// </summary>
public interface INotificationService
{
    Task CreateAsync(int userId, string title, string content, string? type = null, string? url = null);

    /// <summary>Lấy thông báo của người dùng hiện tại (mới nhất trước).</summary>
    Task<IReadOnlyList<LogEntryDto>> GetForUserAsync(int count = 50);
}
