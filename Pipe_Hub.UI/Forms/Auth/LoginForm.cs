using Microsoft.Extensions.DependencyInjection;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.BLL.Security;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Forms.Main;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Auth;

public class LoginForm : AuthDialog
{
    private readonly IAuthService _authService;
    private readonly CurrentUserContext _currentUser;
    private readonly IServiceProvider _serviceProvider;
    private readonly TextBox _txtUsername = new();
    private readonly SafeTextBox _txtPassword = new() { UseSystemPasswordChar = true };
    private readonly CheckBox _chkShowPassword = new() { Text = "Hiện mật khẩu" };
    private readonly CheckBox _remember = new() { Text = "Ghi nhớ tên đăng nhập" };
    private readonly Button _btnLogin = new FrostyButton(secondary: true) { Text = "Đăng nhập" };
    private readonly Button _btnRegister = new FrostyButton { Text = "Đăng ký" };
    private readonly LinkLabel _switch = Link("Dùng email");
    private readonly Label _identifier;
    private bool _byEmail;
    private string _name = "", _email = "";

    public LoginForm(IAuthService authService, CurrentUserContext currentUser, IServiceProvider serviceProvider)
        : base("Đăng nhập", 1, 2)
    {
        _authService = authService;
        _currentUser = currentUser;
        _serviceProvider = serviceProvider;
        _identifier = AddField(_txtUsername, "Tên đăng nhập", 0, 0,
            () => _byEmail ? EmailError(_txtUsername.Text) :
                string.IsNullOrWhiteSpace(_txtUsername.Text) ? "Nhập tên đăng nhập của bạn." : null, link: _switch);
        _switch.LinkClicked += (_, _) =>
        {
            if (_byEmail) _email = _txtUsername.Text;
            else _name = _txtUsername.Text;
            SelectMode(!_byEmail);
            _txtUsername.Focus();
            _txtUsername.SelectAll();
        };
        _txtPassword.TextChanged += TextBoxHelper.SanitizePassword;
        AddField(_txtPassword, "Mật khẩu", 0, 1,
            () => _txtPassword.Text.Length == 0 ? "Nhập mật khẩu của bạn." : null);
        _chkShowPassword.CheckedChanged += (_, _) => _txtPassword.UseSystemPasswordChar = !_chkShowPassword.Checked;
        AddActions(_chkShowPassword, _btnLogin, _btnRegister, _remember);
        _btnLogin.Click += LoginClick;
        _btnRegister.Click += RegisterClick;

        _name = ReadRememberedName();
        _remember.Checked = _name.Length > 0;
        _remember.CheckedChanged += (_, _) =>
        {
            if (!_remember.Checked) SaveRememberedName("");
        };
        SelectMode(false);
        Shown += (_, _) => FocusCredentials();
    }

    private void SelectMode(bool email)
    {
        _byEmail = email;
        _switch.Text = email ? "Dùng tên đăng nhập" : "Dùng email";
        _identifier.Text = _txtUsername.AccessibleName = email ? "Email" : "Tên đăng nhập";
        _txtUsername.Text = email ? _email : _name;
        ClearFieldError(_txtUsername);
        NotifyUser("");
    }

    private void FocusCredentials()
    {
        if (_txtUsername.Text.Length == 0) _txtUsername.Focus();
        else _txtPassword.Focus();
    }

    private async void LoginClick(object? sender, EventArgs e)
    {
        UserDto? user = null;
        await SubmitAsync(_btnLogin, async () =>
        {
            var identifier = _txtUsername.Text.Trim();
            var result = await _authService.LoginAsync(new LoginRequestDto
            {
                Username = _byEmail ? "" : identifier,
                Email = _byEmail ? identifier : null,
                Password = _txtPassword.Text
            });
            if (IsDisposed) return;
            _chkShowPassword.Checked = false;
            _txtPassword.Clear();
            if (result.IsSuccess) user = result.Data;
            else NotifyUser(result.ErrorMessage ?? "Đăng nhập thất bại.");
        });
        if (IsDisposed) return;
        if (user == null)
        {
            if (_txtPassword.TextLength == 0 && _txtUsername.TextLength > 0 &&
                (!_byEmail || EmailError(_txtUsername.Text) == null)) _txtPassword.Focus();
            return;
        }

        await this.RunSafeAsync(() =>
        {
            _name = _remember.Checked ? user.Username : "";
            _email = "";
            if (_remember.Checked) SaveRememberedName(_name);
            bool logout = true;
            try
            {
                _currentUser.SetUser(user.Id, user.Username, user.FullName, user.RoleName, user.CanPublish);
                using var scope = _serviceProvider.CreateScope();
                var main = scope.ServiceProvider.GetRequiredService<MainForm>();
                Hide();
                main.ShowDialog();
                logout = main.LogoutRequested;
            }
            finally
            {
                _currentUser.Clear();
                if (!IsDisposed && logout)
                {
                    SelectMode(false);
                    Show();
                    FocusCredentials();
                }
            }
            if (!logout) Close();
            return Task.CompletedTask;
        });
    }

    private void RegisterClick(object? sender, EventArgs e)
    {
        _chkShowPassword.Checked = false;
        using var scope = _serviceProvider.CreateScope();
        var form = scope.ServiceProvider.GetRequiredService<RegisterForm>();
        if (form.ShowDialog(this) != DialogResult.OK) return;
        _name = form.RegisteredUsername;
        _email = "";
        SelectMode(false);
        _txtPassword.Clear();
        ClearFieldError(_txtPassword);
        NotifyUser("Đã tạo tài khoản. Nhập mật khẩu để đăng nhập.", success: true);
        _txtPassword.Focus();
    }

    private static string NamePath => Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.LocalApplicationData), "Pipe_Hub", "login-name.txt");

    private static string ReadRememberedName()
    {
        if (Environment.GetEnvironmentVariable("PIPEHUB_OFFSCREEN") == "1") return "";
        try
        {
            var file = new FileInfo(NamePath);
            if (!file.Exists || file.Length > 256) return "";
            var name = File.ReadAllText(NamePath).Trim();
            return name.Length <= 50 ? name : "";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Serilog.Log.Warning(ex, "Không đọc được tên đăng nhập đã lưu");
            return "";
        }
    }

    private void SaveRememberedName(string username)
    {
        if (Environment.GetEnvironmentVariable("PIPEHUB_OFFSCREEN") == "1") return;
        try
        {
            if (username.Length == 0) File.Delete(NamePath);
            else
            {
                Directory.CreateDirectory(Path.GetDirectoryName(NamePath)!);
                File.WriteAllText(NamePath, username);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Serilog.Log.Warning(ex, "Không cập nhật được tên đăng nhập đã lưu");
            NotifyUser("Không cập nhật được tên ghi nhớ trên máy này.");
        }
    }
}
