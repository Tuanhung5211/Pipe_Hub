namespace Pipe_Hub.BLL.DTOs;

/// <summary>
/// DTO cho yêu cầu đăng nhập từ LoginForm.
/// </summary>
public record LoginRequestDto
{
    public string Username { get; init; } = string.Empty;
    // Chọn đúng một cách đăng nhập. Tên tài khoản cũ có thể chứa @.
    public string? Email { get; init; }
    public string Password { get; init; } = string.Empty;
}
