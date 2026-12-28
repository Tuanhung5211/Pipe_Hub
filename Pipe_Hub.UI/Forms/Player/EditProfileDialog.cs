using System.ComponentModel;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.UI.Helpers;
using Pipe_Hub.UI.Models;

namespace Pipe_Hub.UI.Forms.Player;

/// <summary>
/// Hộp thoại sửa hồ sơ (T7 Bước 3): tách khỏi trang Hồ sơ, giữ toàn bộ
/// giao diện trường nhập + validate cũ (email/họ tên bắt buộc) và binding model.
/// </summary>
public sealed class EditProfileDialog : Form
{
    private readonly TextBox _txtEmail = null!;
    private readonly TextBox _txtFullName = null!;
    private readonly TextBox _txtCountry = null!;
    private readonly Button _btnSave = null!;
    private readonly BindingSource _bindingSource = null!;
    private readonly ErrorProvider _errorProvider = null!;
    private readonly ProfileBindingModel _model;

    public EditProfileDialog(UserDto profile)
    {
        _model = new ProfileBindingModel();
        _model.LoadFrom(profile);
        _bindingSource = new BindingSource { DataSource = _model };

        Text = "Sửa hồ sơ";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(480, 260);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Font = FrostyTheme.UiFont;

        _errorProvider = new ErrorProvider(this) { BlinkStyle = ErrorBlinkStyle.NeverBlink };
        AutoValidate = AutoValidate.EnableAllowFocusChange;

        int y = 20;
        int labelX = 20, inputX = 130, inputW = 320, rowH = 38;

        var lblEmail = new Label { Text = "Email:", Location = new Point(labelX, y), Size = new Size(100, 25) };
        _txtEmail = new TextBox { Location = new Point(inputX, y), Size = new Size(inputW, 25) };
        _txtEmail.DataBindings.Add(nameof(TextBox.Text), _bindingSource, nameof(ProfileBindingModel.Email), true, DataSourceUpdateMode.OnPropertyChanged);
        _txtEmail.Validating += TxtEmail_Validating;
        y += rowH;

        var lblFullName = new Label { Text = "Họ tên:", Location = new Point(labelX, y), Size = new Size(100, 25) };
        _txtFullName = new TextBox { Location = new Point(inputX, y), Size = new Size(inputW, 25) };
        _txtFullName.DataBindings.Add(nameof(TextBox.Text), _bindingSource, nameof(ProfileBindingModel.FullName), true, DataSourceUpdateMode.OnPropertyChanged);
        _txtFullName.Validating += TxtFullName_Validating;
        y += rowH;

        var lblCountry = new Label { Text = "Quốc gia:", Location = new Point(labelX, y), Size = new Size(100, 25) };
        _txtCountry = new TextBox { Location = new Point(inputX, y), Size = new Size(inputW, 25) };
        _txtCountry.DataBindings.Add(nameof(TextBox.Text), _bindingSource, nameof(ProfileBindingModel.Country), true, DataSourceUpdateMode.OnPropertyChanged);
        _txtCountry.Validating += (_, e) =>
        {
            e.Cancel = _txtCountry.Text.Trim().Length > 100;
            _errorProvider.SetError(_txtCountry, e.Cancel ? "Quốc gia tối đa 100 ký tự." : "");
        };
        y += rowH + 10;

        _btnSave = new Button
        {
            Text = "Lưu",
            Location = new Point(inputX + inputW - 90, y),
            Size = new Size(90, 32),
            BackColor = FrostyTheme.Accent,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat
        };
        _btnSave.Click += (s, e) =>
        {
            if (!ValidateChildren()) { DialogResult = DialogResult.None; return; }
            DialogResult = DialogResult.OK;
        };

        var btnCancel = new Button
        {
            Text = "Hủy",
            CausesValidation = false,
            Location = new Point(inputX + inputW - 190, y),
            Size = new Size(90, 32)
        };
        btnCancel.Click += (s, e) => DialogResult = DialogResult.Cancel;

        AcceptButton = _btnSave;
        CancelButton = btnCancel;

        Controls.AddRange(new Control[]
        {
            lblEmail, _txtEmail,
            lblFullName, _txtFullName,
            lblCountry, _txtCountry,
            btnCancel, _btnSave
        });

        FrostyTheme.ApplyAll(this);
    }

    public UpdateProfileDto GetDto() => new()
    {
        Email = (_model.Email ?? string.Empty).Trim(),
        FullName = (_model.FullName ?? string.Empty).Trim(),
        Country = string.IsNullOrWhiteSpace(_model.Country) ? null : _model.Country.Trim()
    };

    private void TxtEmail_Validating(object? sender, CancelEventArgs e)
    {
        var email = _model.Email?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(email))
        {
            e.Cancel = true;
            _errorProvider.SetError(_txtEmail, "Vui lòng nhập email.");
            return;
        }
        if (email.Length > 100 || !ErrorProviderHelper.IsValidEmail(email))
        {
            e.Cancel = true;
            _errorProvider.SetError(_txtEmail, email.Length > 100 ? "Email tối đa 100 ký tự." : "Email không hợp lệ.");
            return;
        }
        _errorProvider.SetError(_txtEmail, "");
    }

    private void TxtFullName_Validating(object? sender, CancelEventArgs e)
    {
        var fullName = _model.FullName?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(fullName) || fullName.Length > 100)
        {
            e.Cancel = true;
            _errorProvider.SetError(_txtFullName, fullName.Length > 100 ? "Họ tên tối đa 100 ký tự." : "Vui lòng nhập họ tên.");
            return;
        }
        _errorProvider.SetError(_txtFullName, "");
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _bindingSource?.Dispose();
            _errorProvider?.Dispose();
        }
        base.Dispose(disposing);
    }
}
