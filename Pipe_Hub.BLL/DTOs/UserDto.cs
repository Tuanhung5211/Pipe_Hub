namespace Pipe_Hub.BLL.DTOs;

/// <summary>
/// DTO cho User — KHÔNG chứa PasswordHash (bảo mật).
/// </summary>
public record UserDto
{
    public int Id { get; init; }
    public string Username { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string FullName { get; init; } = string.Empty;
    public string? Country { get; init; }
    public bool IsActive { get; init; }
    public DateTime? DeletedAt { get; init; }
    public int RoleId { get; init; }
    public string RoleName { get; init; } = string.Empty;
    /// <summary>Quyền phát hành bổ sung (Admin cấp cho Player, không đổi Role).</summary>
    public bool CanPublish { get; init; }
    public DateTime CreatedAt { get; init; }
}
