using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.BLL.Security;

namespace Pipe_Hub.BLL.Services;

/// <summary>
/// Thông báo nội bộ lưu dưới dạng LogEntry (action "Notification..."), không cần bảng mới.
/// LogViewerForm/NotificationForm đọc được ngay; sau này có bảng Notification riêng chỉ cần đổi implementation.
/// </summary>
public class NotificationService : INotificationService
{
    private readonly ILogService _logService;
    private readonly CurrentUserContext _currentUser;

    public NotificationService(ILogService logService, CurrentUserContext currentUser)
    {
        _logService = logService;
        _currentUser = currentUser;
    }

    public async Task CreateAsync(
        int userId,
        string title,
        string content,
        string? type = null,
        string? url = null)
    {
        if (userId <= 0 || string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(content))
        {
            return;
        }

        var details = $"{title.Trim()} — {content.Trim()}";
        if (!string.IsNullOrWhiteSpace(url))
        {
            details += $" ({url.Trim()})";
        }

        var action = string.IsNullOrWhiteSpace(type)
            ? "Notification"
            : $"Notification:{type.Trim()}";

        await _logService.WriteAsync(
            action: action,
            details: details,
            userId: userId,
            entityName: "Notification");
    }

    public async Task<IReadOnlyList<LogEntryDto>> GetForUserAsync(int count = 50)
    {
        if (!_currentUser.UserId.HasValue)
        {
            return Array.Empty<LogEntryDto>();
        }

        var logs = await _logService.GetByUserAsync(_currentUser.UserId.Value, count);
        return logs
            .Where(l => l.Action.StartsWith("Notification", StringComparison.OrdinalIgnoreCase))
            .ToList();
    }
}
