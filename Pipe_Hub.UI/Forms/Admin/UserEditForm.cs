using System.ComponentModel;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Admin;

/// <summary>
/// Dialog thêm mới / chỉnh sửa user dành cho Admin.
/// existingUser == null → chế độ Thêm mới (nhập Username + Password);
/// existingUser != null → chế độ Sửa (Username readonly, ẩn Password).
/// </summary>
public class UserEditForm : Form
{
    private readonly IUserManagementService _userService;
    private readonly UserDto? _existingUser;
    private readonly bool _isEdit;

    private TextBox _txtUsername = null!;
    private TextBox _txtEmail = null!;
    private TextBox _txtFullName = null!;
    private TextBox _txtPassword = null!;
    private ComboBox _cboRole = null!;
    private CheckBox _chkIsActive = null!;
    private Button _btnSave = null!;
    private Button _btnCancel = null!;
    private ErrorProvider _errorProvider = null!;

    public UserEditForm(IUserManagementService userService, UserDto? existingUser = null)
    {
        _userService = userService;
        _existingUser = existingUser;
        _isEdit = existingUser is not null;

        InitializeComponents();
        FrostyTheme.ApplyAll(this); // T12 Buoc 3: dong bo theme quan tri (giu kieu quan tri, khong doi bo cuc)

        Load += async (s, e) => await LoadRolesAsync();
    }

    private void InitializeComponents()
    {
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoValidate = AutoValidate.EnableAllowFocusChange;

        Text = _isEdit ? "Pipe Hub — Sửa người dùng" : "Pipe Hub — Thêm người dùng";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Font = FrostyTheme.UiFont;
        _errorProvider = new ErrorProvider { BlinkStyle = ErrorBlinkStyle.NeverBlink };
        _txtUsername = new TextBox { ReadOnly = _isEdit, Text = _existingUser?.Username ?? "" };
        _txtEmail = new TextBox { Text = _existingUser?.Email ?? "" };
        _txtFullName = new TextBox { Text = _existingUser?.FullName ?? "" };
        _txtUsername.Validating += TxtUsername_Validating;
        _txtEmail.Validating += TxtEmail_Validating;
        _txtFullName.Validating += TxtFullName_Validating;
        var fields = new List<(string, Control)>
        {
            ("Tên đăng nhập", _txtUsername), ("Email", _txtEmail), ("Họ tên", _txtFullName)
        };
        if (!_isEdit)
        {
            _txtPassword = new TextBox { UseSystemPasswordChar = true };
            _txtPassword.Validating += TxtPassword_Validating;
            fields.Add(("Mật khẩu", _txtPassword));
        }
        _cboRole = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        _chkIsActive = new CheckBox { Text = "Hoạt động", Checked = _existingUser?.IsActive ?? true, AutoSize = true };
        fields.Add(("Vai trò", _cboRole));
        fields.Add(("Trạng thái", _chkIsActive));
        _btnSave = new Pipe_Hub.UI.Controls.FrostyButton(secondary: true);
        _btnSave.Click += BtnSave_Click;
        _btnCancel = new Pipe_Hub.UI.Controls.FrostyButton();
        AdminEditor.Build(this, _isEdit ? "Sửa người dùng" : "Thêm người dùng", fields, _btnSave, _btnCancel);
    }

    private async Task LoadRolesAsync()
    {
        await this.RunSafeAsync(async () =>
        {
            var roles = await _userService.GetAllRolesAsync();
            _cboRole.DataSource = roles.ToList();
            _cboRole.DisplayMember = "Name";
            _cboRole.ValueMember = "Id";

            if (_isEdit && _existingUser is not null)
            {
                _cboRole.SelectedValue = _existingUser.RoleId;
            }
        });
    }

    private void TxtUsername_Validating(object? sender, CancelEventArgs e)
    {
        if (_isEdit) return;

        var username = _txtUsername.Text.Trim();
        e.Cancel = !_errorProvider.Check(_txtUsername,
            username.Length >= 3 && username.Length <= 50,
            "Tên đăng nhập phải từ 3 đến 50 ký tự.");
    }

    private void TxtEmail_Validating(object? sender, CancelEventArgs e)
    {
        e.Cancel = !_errorProvider.Check(_txtEmail,
            ErrorProviderHelper.IsValidEmail(_txtEmail.Text),
            "Email không hợp lệ.");
    }

    private void TxtFullName_Validating(object? sender, CancelEventArgs e)
    {
        e.Cancel = !_errorProvider.Check(_txtFullName,
            !string.IsNullOrWhiteSpace(_txtFullName.Text.Trim()),
            "Vui lòng nhập họ tên.");
    }

    private void TxtPassword_Validating(object? sender, CancelEventArgs e)
    {
        if (_isEdit) return;

        e.Cancel = !_errorProvider.Check(_txtPassword,
            !string.IsNullOrWhiteSpace(_txtPassword.Text) && _txtPassword.Text.Length >= 6,
            "Mật khẩu phải từ 6 ký tự trở lên.");
    }

    private async void BtnSave_Click(object? sender, EventArgs e)
    {
        if (!ValidateChildren()) return;

        if (_cboRole.SelectedItem is not RoleDto role)
        {
            MessageBox.Show("Vui lòng chọn vai trò.", "Thông báo",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var username = _txtUsername.Text.Trim();
        var email = _txtEmail.Text.Trim();
        var fullName = _txtFullName.Text.Trim();
        var isActive = _chkIsActive.Checked;

        await this.RunSafeAsync(async () =>
        {
            try
            {
                _btnSave.Enabled = false;
                _btnSave.Text = "Đang lưu...";

                var result = _isEdit
                    ? await _userService.UpdateUserAsync(_existingUser!.Id, email, fullName, role.Id, isActive)
                    : await _userService.CreateUserAsync(username, email, _txtPassword.Text, fullName, role.Id, isActive);

                if (!result.IsSuccess)
                {
                    MessageBox.Show(result.ErrorMessage ?? "Lưu thất bại.", "Thông báo",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                DialogResult = DialogResult.OK;
                Close();
            }
            finally
            {
                _btnSave.Enabled = true;
                _btnSave.Text = "Lưu";
            }
        });
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // Cho phép đóng form dù validation đang fail
        AutoValidate = AutoValidate.Disable;
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _errorProvider?.Dispose();
        }
        base.Dispose(disposing);
    }
}
