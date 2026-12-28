using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Admin;

/// <summary>
/// Dialog sửa giá trị 1 SystemConfig (Admin).
/// Key chỉ đọc — không cho đổi tên key; chỉ sửa Value + Description.
/// </summary>
public class SystemConfigEditForm : Form
{
    private readonly ISystemConfigService _configService;
    private readonly SystemConfigDto _existingConfig;

    private TextBox _txtKey = null!;
    private TextBox _txtValue = null!;
    private TextBox _txtDescription = null!;
    private Button _btnSave = null!;
    private Button _btnCancel = null!;
    private ErrorProvider _errorProvider = null!;

    public SystemConfigEditForm(ISystemConfigService configService, SystemConfigDto existingConfig)
    {
        _configService = configService;
        _existingConfig = existingConfig;

        InitializeComponents();
        FrostyTheme.ApplyAll(this); // T12 Buoc 3: dong bo theme quan tri (giu kieu quan tri, khong doi bo cuc)
    }

    private void InitializeComponents()
    {
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoValidate = AutoValidate.EnableAllowFocusChange;

        Text = "Pipe Hub — Cấu hình hệ thống";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Font = FrostyTheme.UiFont;
        _errorProvider = new ErrorProvider { BlinkStyle = ErrorBlinkStyle.NeverBlink };
        _txtKey = new TextBox { ReadOnly = true, Text = _existingConfig.Key };
        _txtValue = new TextBox { Multiline = true, ScrollBars = ScrollBars.Vertical, Text = _existingConfig.Value };
        _txtDescription = new TextBox { Multiline = true, ScrollBars = ScrollBars.Vertical,
            Text = _existingConfig.Description ?? "" };
        _btnSave = new Pipe_Hub.UI.Controls.FrostyButton(secondary: true);
        _btnSave.Click += BtnSave_Click;
        _btnCancel = new Pipe_Hub.UI.Controls.FrostyButton();
        AdminEditor.Build(this, "Cấu hình hệ thống",
            [("Khóa", _txtKey), ("Giá trị", _txtValue), ("Mô tả", _txtDescription)], _btnSave, _btnCancel);
    }

    private bool ValidateConfig()
    {
        _errorProvider.SetError(_txtValue, "");

        if (string.IsNullOrWhiteSpace(_txtValue.Text))
        {
            _errorProvider.SetError(_txtValue, "Giá trị không được để trống.");
            _txtValue.Focus();
            return false;
        }

        return true;
    }

    private async void BtnSave_Click(object? sender, EventArgs e)
    {
        if (!ValidateConfig()) return;

        await this.RunSafeAsync(async () =>
        {
            try
            {
                _btnSave.Enabled = false;
                _btnSave.Text = "Đang lưu...";

                await _configService.SetAsync(
                    _existingConfig.Key,
                    _txtValue.Text.Trim(),
                    _txtDescription.Text.Trim());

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
