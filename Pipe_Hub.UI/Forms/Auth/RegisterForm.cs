using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Auth;

public class RegisterForm : AuthDialog
{
    private readonly IAuthService _authService;
    private readonly SafeTextBox _txtUsername = new();
    private readonly TextBox _txtEmail = new();
    private readonly SafeTextBox _txtPassword = new() { UseSystemPasswordChar = true };
    private readonly SafeTextBox _txtConfirmPassword = new() { UseSystemPasswordChar = true };
    private readonly CheckBox _chkShowPassword = new() { Text = "Hiện cả hai mật khẩu" };
    private readonly Button _btnRegister = new FrostyButton(secondary: true) { Text = "Đăng ký" };
    private readonly Button _btnCancel = new FrostyButton { Text = "Quay lại", DialogResult = DialogResult.Cancel };

    internal string RegisteredUsername { get; private set; } = "";

    public RegisterForm(IAuthService authService) : base("Tạo tài khoản người chơi", 2, 2)
    {
        _authService = authService;
        _txtUsername.TextChanged += TextBoxHelper.SanitizeUsername;
        _txtPassword.TextChanged += TextBoxHelper.SanitizePassword;
        _txtConfirmPassword.TextChanged += TextBoxHelper.SanitizePassword;
        AddField(_txtUsername, "Tên đăng nhập", 0, 0,
            () => _txtUsername.Text.Length is < 3 or > 50 ? "Tên đăng nhập cần từ 3 đến 50 ký tự." : null,
            "3–50 ký tự. Chữ không dấu, số và _ @ . -");
        AddField(_txtEmail, "Email", 1, 0, () => EmailError(_txtEmail.Text), "Có thể dùng email này để đăng nhập.");
        AddField(_txtPassword, "Mật khẩu", 0, 1,
            () => _txtPassword.Text.Length < 6 ? "Mật khẩu cần ít nhất 6 ký tự." : null,
            "Tối thiểu 6 ký tự, không dấu và không cách.");
        AddField(_txtConfirmPassword, "Xác nhận mật khẩu", 1, 1,
            () => _txtConfirmPassword.Text.Length == 0 ? "Nhập lại mật khẩu." :
                _txtConfirmPassword.Text != _txtPassword.Text ? "Hai mật khẩu chưa khớp." : null,
            recheckOn: _txtPassword);
        _chkShowPassword.CheckedChanged += (_, _) =>
            _txtPassword.UseSystemPasswordChar = _txtConfirmPassword.UseSystemPasswordChar = !_chkShowPassword.Checked;
        AddActions(_chkShowPassword, _btnRegister, _btnCancel);
        _btnRegister.Click += async (_, _) => await SubmitAsync(_btnRegister, RegisterAsync);
        CancelButton = _btnCancel;
        Shown += (_, _) => _txtUsername.Focus();
    }

    private async Task RegisterAsync()
    {
        var username = _txtUsername.Text.Trim();
        var request = new RegisterRequestDto
        {
            Username = username,
            Email = _txtEmail.Text.Trim(),
            Password = _txtPassword.Text,
            ConfirmPassword = _txtConfirmPassword.Text,
            FullName = username
        };
        var result = await _authService.RegisterAsync(request);
        if (IsDisposed) return;
        _chkShowPassword.Checked = false;
        if (!result.IsSuccess)
        {
            NotifyUser(result.ErrorMessage ?? "Đăng ký thất bại.");
            return;
        }
        RegisteredUsername = request.Username;
        _txtPassword.Clear();
        _txtConfirmPassword.Clear();
        DialogResult = DialogResult.OK;
        Close();
    }
}
