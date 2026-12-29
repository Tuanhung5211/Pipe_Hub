using System.ComponentModel;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Helpers;
using Pipe_Hub.UI.Controls;

namespace Pipe_Hub.UI.Forms.Publisher;

/// <summary>
/// Dialog thêm mới / chỉnh sửa GameBuild của 1 game.
/// existingBuild == null → chế độ Thêm mới; existingBuild != null → chế độ Sửa.
/// </summary>
public class BuildEditForm : Form
{
    private readonly IBuildService _buildService;
    private readonly int _gameId;
    private readonly BuildDto? _existingBuild;
    private readonly bool _isEdit;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal int? SavedId { get; private set; }

    private TextBox _txtVersion = null!;
    private ComboBox _cboChannel = null!;
    private TextBox _txtPatchNotes = null!;
    private CancellationTokenSource? _saving;
    private string? _uploadPath;
    private TextBox _txtFilePath = null!;
    private Button _btnSave = null!;
    private Button _btnCancel = null!;
    private ErrorProvider _errorProvider = null!;

    public BuildEditForm(IBuildService buildService, int gameId, BuildDto? existingBuild = null)
        : this(buildService, gameId, existingBuild, existingBuild?.GameTitle) { }

    internal BuildEditForm(IBuildService buildService, int gameId, BuildDto? existingBuild, string? gameTitle)
    {
        _buildService = buildService;
        _gameId = gameId;
        _existingBuild = existingBuild;
        _isEdit = existingBuild is not null;

        InitializeComponents(gameTitle);
        FrostyTheme.ApplyAll(this); // T12 Buoc 3: dong bo theme quan tri (giu kieu quan tri, khong doi bo cuc)
    }

    private void InitializeComponents(string? gameTitle)
    {
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoValidate = AutoValidate.EnableAllowFocusChange;

        Text = _isEdit ? "Sửa bản nháp" : "Tạo bản nháp";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ClientSize = new Size(680, 500);
        _errorProvider = new ErrorProvider { BlinkStyle = ErrorBlinkStyle.NeverBlink, ContainerControl = this };
        var fonts = FrostyTheme.StoreText(DeviceDpi);
        Font = fonts.Body;
        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(22), ColumnCount = 2, RowCount = 7
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (var height in new[] { 46, 40, 40, 0, 42, 68, 44 })
            table.RowStyles.Add(height == 0 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.Absolute, height));
        var heading = new Label
        {
            Text = string.IsNullOrWhiteSpace(gameTitle) ? Text : $"{Text}   ·   {gameTitle}",
            Font = fonts.DetailTitle, Dock = DockStyle.Fill, ForeColor = FrostyTheme.StoreWhite,
            AutoEllipsis = true, UseMnemonic = false
        };
        table.Controls.Add(heading, 0, 0);
        table.SetColumnSpan(heading, 2);
        void Field(int row, string title, Control input)
        {
            table.Controls.Add(new Label { Text = title, Dock = DockStyle.Fill, Padding = new Padding(0, 4, 0, 0) }, 0, row);
            input.Dock = DockStyle.Fill;
            input.AccessibleName = title;
            table.Controls.Add(input, 1, row);
        }
        _txtVersion = new TextBox { MaxLength = 50, Text = _existingBuild?.Version ?? "", PlaceholderText = "Ví dụ 1.0.0" };
        _txtVersion.Validating += TxtVersion_Validating;
        Field(1, "Phiên bản", _txtVersion);
        _cboChannel = new DarkChoiceBox { DarkFrame = true, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat };
        _cboChannel.Items.AddRange(["Stable", "Beta"]);
        _cboChannel.SelectedItem = _existingBuild?.Channel ?? "Stable";
        Field(2, "Kênh phát hành", _cboChannel);
        _txtPatchNotes = new TextBox
        {
            Multiline = true, AcceptsReturn = true, MaxLength = 4000, ScrollBars = ScrollBars.Vertical,
            Text = _existingBuild?.PatchNotes ?? "", PlaceholderText = "Nội dung cập nhật để người chơi đọc trên cửa hàng"
        };
        Field(3, "Ghi chú cập nhật", _txtPatchNotes);
        _txtFilePath = new TextBox
        {
            ReadOnly = true, Text = _existingBuild is { PackageHash: not null } ? PackageDisplay.FileSummary(_existingBuild) : "",
            PlaceholderText = "Chưa có bộ cài · chỉ đăng ghi chú"
        };
        var file = new Panel();
        var browse = new FrostyButton(secondary: true) { Dock = DockStyle.Right, Text = "Chọn tệp", Width = 106 };
        browse.Click += (_, _) =>
        {
            using var dialog = new OpenFileDialog { Title = "Chọn bộ cài để tải lên", CheckFileExists = true,
                Filter = "Bộ cài Windows và game ZIP|*.exe;*.msi;*.zip" };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                long size = new FileInfo(dialog.FileName).Length;
                if (size is <= 0 or > 1073741824)
                {
                    MessageBox.Show(this, "Chọn tệp có dữ liệu và không vượt quá 1 GiB.", Text);
                    return;
                }
                _uploadPath = dialog.FileName;
                _txtFilePath.Text = $"{dialog.SafeFileName}   ·   {PackageDisplay.Size(size)}";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                MessageBox.Show(this, "Không đọc được tệp. Kiểm tra quyền truy cập và chọn lại.", Text);
            }
        };
        _txtFilePath.Dock = DockStyle.Fill;
        file.Controls.AddRange([_txtFilePath, browse]);
        Field(4, "Tải bộ cài lên", file);
        var hint = new Label
        {
            Dock = DockStyle.Fill, ForeColor = FrostyTheme.TextMuted,
            Text = _existingBuild?.ApprovedAt != null
                ? "Bộ cài đã được duyệt. Nếu lưu thay đổi, bạn cần gửi duyệt lại. Giữ nguyên tệp nếu chỉ sửa ghi chú."
                : "Chọn EXE, MSI hoặc ZIP tối đa 1 GiB. ZIP có nhiều tệp chạy cần game.exe ở thư mục gốc. Chỉ bản Stable đã phát hành mới cho phép tải về."
        };
        table.Controls.Add(hint, 0, 5);
        table.SetColumnSpan(hint, 2);
        _btnSave = new FrostyButton(primary: true) { Text = "Lưu nháp", Dock = DockStyle.Right, Width = 132 };
        _btnSave.Click += BtnSave_Click;
        _btnCancel = new FrostyButton { Text = "Hủy", Dock = DockStyle.Right, Width = 100, CausesValidation = false, DialogResult = DialogResult.Cancel };
        var actions = new Panel { Dock = DockStyle.Fill };
        actions.Controls.AddRange([_btnCancel, _btnSave]);
        table.Controls.Add(actions, 1, 6);
        AcceptButton = _btnSave;
        CancelButton = _btnCancel;
        Controls.Add(table);
        Load += (_, _) =>
        {
            DarkScrollPanel.ApplyDarkScrollTheme(_txtPatchNotes);
            DarkScrollPanel.ApplyDarkScrollTheme(_cboChannel);
        };
    }

    private void TxtVersion_Validating(object? sender, CancelEventArgs e)
    {
        var version = _txtVersion.Text.Trim();
        e.Cancel = !_errorProvider.Check(_txtVersion,
            !string.IsNullOrWhiteSpace(version),
            "Vui lòng nhập phiên bản.");
    }

    private async void BtnSave_Click(object? sender, EventArgs e)
    {
        if (_saving != null || !ValidateChildren()) return;

        var version = _txtVersion.Text.Trim();
        var channel = _cboChannel.SelectedItem?.ToString() ?? "Stable";
        var patchNotes = _txtPatchNotes.Text.Trim();
        if (_existingBuild != null && _uploadPath == null &&
            version == _existingBuild.Version && channel == _existingBuild.Channel &&
            patchNotes.ReplaceLineEndings() == (_existingBuild.PatchNotes ?? "").Trim().ReplaceLineEndings())
        {
            DialogResult = DialogResult.Cancel;
            return;
        }
        if (_existingBuild?.ApprovedAt != null && MessageBox.Show(this,
            $"Lưu thay đổi cho {_existingBuild.GameTitle} {_existingBuild.Version} sẽ đưa bộ cài về bản nháp. Bạn cần gửi duyệt lại trước khi phát hành. Tiếp tục?",
            Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;
        var filePath = _existingBuild?.FilePath;
        using var cts = new CancellationTokenSource();
        _saving = cts;
        var progress = new Progress<int>(p =>
        {
            if (!IsDisposed && _saving == cts) _btnSave.Text = $"Tải lên {p}%";
        });
        var upload = _uploadPath == null ? null : new PackageUpload(_uploadPath, progress, cts.Token);
        _txtFilePath.Parent!.Enabled = _txtVersion.Enabled = _txtPatchNotes.Enabled = _cboChannel.Enabled = false;

        await this.RunSafeAsync(async () =>
        {
            try
            {
                _btnSave.Enabled = false;
                _btnSave.Text = "Đang lưu...";

                var result = _isEdit
                    ? await _buildService.UpdateBuildAsync(_existingBuild!.Id, version, channel, patchNotes, filePath, upload)
                    : await _buildService.CreateBuildAsync(_gameId, version, channel, patchNotes, filePath, upload);

                if (!result.IsSuccess)
                {
                    MessageBox.Show(result.ErrorMessage ?? "Lưu bản nháp thất bại.", "Thông báo",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                SavedId = _existingBuild?.Id ?? (result as Pipe_Hub.BLL.Common.Result<BuildDto>)?.Data?.Id;
                _saving = null;
                DialogResult = DialogResult.OK;
                Close();
            }
            finally
            {
                _saving = null;
                _txtFilePath.Parent!.Enabled = _txtVersion.Enabled = _txtPatchNotes.Enabled = _cboChannel.Enabled = true;
                _btnSave.Enabled = true;
                _btnSave.Text = "Lưu nháp";
            }
        });
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (_saving != null)
        {
            _saving.Cancel();
            DialogResult = DialogResult.None;
            e.Cancel = true;
            return;
        }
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
