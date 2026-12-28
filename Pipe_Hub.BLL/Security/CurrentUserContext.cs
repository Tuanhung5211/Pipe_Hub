namespace Pipe_Hub.BLL.Security;

/// <summary>
/// Lưu thông tin user đang đăng nhập trong session hiện tại.
/// Đăng ký Singleton trong DI. Set sau khi Login thành công, Clear khi Logout.
/// </summary>
public class CurrentUserContext
{
    public int? UserId { get; private set; }
    public string? Username { get; private set; }
    public string? FullName { get; private set; }
    public string? RoleName { get; private set; }
    public bool CanPublish { get; private set; }

    public bool IsAuthenticated => UserId.HasValue;

    public bool IsAdmin => string.Equals(RoleName, "Admin", StringComparison.OrdinalIgnoreCase);
    public bool IsPublisher => string.Equals(RoleName, "Publisher", StringComparison.OrdinalIgnoreCase);
    public bool IsPlayer => string.Equals(RoleName, "Player", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Chỉ Role Publisher mới được phát hành game (Admin được kiểm tra riêng).
    /// Cờ CanPublish đánh dấu tài khoản được nâng cấp từ Player lên Publisher.
    /// </summary>
    public bool HasPublisherAccess => IsPublisher;

    /// <summary>
    /// Chức năng người chơi (mua, ví, thư viện, tải/chơi) dành cho cả Player và Publisher
    /// để tài khoản sau khi nâng cấp Role vẫn giữ nguyên trải nghiệm người chơi.
    /// </summary>
    public bool HasPlayerAccess => IsPlayer || IsPublisher;

    public void SetUser(int userId, string username, string fullName, string roleName, bool canPublish = false)
    {
        UserId = userId;
        Username = username;
        FullName = fullName;
        RoleName = roleName;
        CanPublish = canPublish;
    }

    public void Clear()
    {
        UserId = null;
        Username = null;
        FullName = null;
        RoleName = null;
        CanPublish = false;
    }
}
