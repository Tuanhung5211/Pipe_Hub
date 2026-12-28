using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Forms.Base;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Admin;

/// <summary>
/// Form quản lý người dùng (Admin) — kế thừa BaseCrudForm.
/// Xóa mềm tách biệt với khóa đăng nhập.
/// </summary>
public class UserManagementForm : BaseCrudForm
{
    private readonly IUserManagementService _userService;

    private readonly ToolStripButton _archive = new("Đã xóa") { CheckOnClick = true };
    private readonly ToolStripButton _remove = new("Xóa");
    private readonly ToolStripButton _publishAccess = new("Cấp quyền phát hành");
    private int _version;
    private List<UserDto> _allUsers = new();

    public UserManagementForm(IUserManagementService userService)
    {
        _userService = userService;

        Text = "Quản lý người dùng";
        _btnDelete.Text = "Khóa / Mở khóa";
        _toolStrip.Items.Insert(3, _remove);
        _toolStrip.Items.Insert(4, _archive);
        _toolStrip.Items.Insert(5, _publishAccess);
        _remove.Click += async (_, _) => await ChangeArchiveAsync();
        _publishAccess.Click += async (_, _) => await TogglePublishAccessAsync();
        _archive.CheckedChanged += async (_, _) =>
        {
            _remove.Text = _archive.Checked ? "Khôi phục" : "Xóa";
            _archive.Text = _archive.Checked ? "‹ Tài khoản" : "Đã xóa";
            _btnAdd.Visible = _btnEdit.Visible = _btnDelete.Visible = !_archive.Checked;
            _publishAccess.Visible = !_archive.Checked;
            _allUsers.Clear();
            _grid.Rows.Clear();
            await OnRefreshClickedAsync();
        };

        Load += (_, _) => WorkspaceStyle.Table(this, Text, _toolStrip, _grid,
            "tài khoản", "Tìm tên hoặc email", "Không tìm thấy tài khoản phù hợp", WorkspaceStyle.AdminWidth);
        Load += async (s, e) => await OnRefreshClickedAsync();
    }

    private async Task ChangeArchiveAsync()
    {
        if (GetSelectedUser() is not { } user) return;
        bool delete = !_archive.Checked;
        string prompt = delete
            ? $"Xóa tài khoản '{user.Username}'? Tài khoản sẽ không đăng nhập được. Ví và lịch sử giao dịch vẫn được giữ lại."
            : $"Khôi phục tài khoản '{user.Username}'? " + (user.IsActive ? "Người dùng có thể đăng nhập lại." : "Tài khoản vẫn bị khóa.");
        if (MessageBox.Show(this, prompt, _remove.Text, MessageBoxButtons.YesNo,
            MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        _remove.Enabled = false;
        try
        {
            await this.RunSafeAsync(async () =>
            {
                var result = await _userService.SetDeletedAsync(user.Id, delete);
                if (IsDisposed) return;
                if (!result.IsSuccess) MessageBox.Show(this, result.ErrorMessage, Text);
                await OnRefreshClickedAsync();
            });
        }
        finally { if (!IsDisposed) _remove.Enabled = true; }
    }

    // Admin chuyển vai trò Player ↔ Publisher, giữ nguyên ví và thư viện.
    private async Task TogglePublishAccessAsync()
    {
        if (_archive.Checked || GetSelectedUser() is not { } user) return;

        bool grant = !user.CanPublish;
        if (grant && !string.Equals(user.RoleName, "Player", StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show(this, "Chỉ có thể nâng cấp quyền phát hành cho tài khoản Player.",
                "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (!grant && user.RoleName != "Publisher")
        {
            MessageBox.Show(this, "Chỉ thu hồi được quyền phát hành đã cấp cho tài khoản nâng cấp.",
                "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        string prompt = grant
            ? $"Cấp quyền phát hành cho tài khoản '{user.Username}'?"
            : $"Thu hồi quyền phát hành của '{user.Username}'?";
        if (MessageBox.Show(this, prompt, grant ? "Cấp quyền phát hành" : "Thu hồi quyền phát hành",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;

        _publishAccess.Enabled = false;
        try
        {
            await this.RunSafeAsync(async () =>
            {
                var result = await _userService.SetPublishAccessAsync(user.Id, grant);
                if (IsDisposed) return;
                if (!result.IsSuccess) MessageBox.Show(this, result.ErrorMessage, Text);
                await OnRefreshClickedAsync();
            });
        }
        finally { if (!IsDisposed) _publishAccess.Enabled = true; }
    }

    protected override async void OnAddClicked()
    {
        if (_archive.Checked) return;
        using var dialog = new UserEditForm(_userService);
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            await OnRefreshClickedAsync();
        }
    }

    protected override async void OnEditClicked()
    {
        if (_archive.Checked) return;
        var selected = GetSelectedUser();
        if (selected is null)
        {
            MessageBox.Show("Vui lòng chọn 1 người dùng.", "Thông báo",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var dialog = new UserEditForm(_userService, selected);
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            await OnRefreshClickedAsync();
        }
    }

    protected override async void OnDeleteClicked()
    {
        if (_archive.Checked) return;
        var selected = GetSelectedUser();
        if (selected is null)
        {
            MessageBox.Show("Vui lòng chọn 1 người dùng.", "Thông báo",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var action = selected.IsActive ? "khoá" : "mở khoá";

        var confirm = MessageBox.Show(
            $"Bạn có chắc muốn {action} tài khoản '{selected.Username}'?",
            "Xác nhận",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);

        if (confirm != DialogResult.Yes) return;

        await this.RunSafeAsync(async () =>
        {
            var result = await _userService.SetActiveStatusAsync(selected.Id, !selected.IsActive);

            if (!result.IsSuccess)
            {
                MessageBox.Show(result.ErrorMessage ?? $"{action} tài khoản thất bại.", "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            await OnRefreshClickedAsync();
        });
    }

    protected override async Task OnRefreshClickedAsync()
    {
        await this.RunSafeAsync(async () =>
        {
            int version = ++_version;
            var users = await _userService.GetAllUsersAsync(_archive.Checked);
            if (IsDisposed || version != _version) return;
            _allUsers = users.ToList();
            OnSearchChanged(_txtSearch.Text);
        });
    }

    protected override void OnSearchChanged(string keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword))
        {
            BindToGrid(_allUsers);
            SetCountLabel(_allUsers.Count);
            return;
        }

        var filtered = _allUsers.Where(u =>
            u.Username.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
            u.Email.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
            u.FullName.Contains(keyword, StringComparison.OrdinalIgnoreCase)
        ).ToList();

        BindToGrid(filtered);
        SetCountLabel(filtered.Count);
    }

    private void BindToGrid(List<UserDto> users)
    {
        _grid.DataSource = null;
        _grid.Columns.Clear();
        _grid.AutoGenerateColumns = false;

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "colId",
            DataPropertyName = "Id",
            Visible = false
        });

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Tên đăng nhập",
            DataPropertyName = "Username",
            FillWeight = 18
        });

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Email",
            DataPropertyName = "Email",
            FillWeight = 22
        });

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Họ tên",
            DataPropertyName = "FullName",
            FillWeight = 20
        });

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Vai trò",
            DataPropertyName = "RoleName",
            FillWeight = 15
        });

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Quyền phát hành",
            Name = "colPublish",
            FillWeight = 12
        });

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Trạng thái",
            Name = "colActive",
            FillWeight = 12
        });

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = _archive.Checked ? "Ngày xóa" : "Ngày tạo",
            DataPropertyName = "CreatedAt",
            FillWeight = 13,
            DefaultCellStyle = new DataGridViewCellStyle { Format = "dd/MM/yyyy HH:mm" }
        });

        foreach (var user in users)
        {
            _grid.Rows.Add(
                user.Id,
                user.Username,
                user.Email,
                user.FullName,
                user.RoleName,
                user.CanPublish ? "Đã nâng cấp → Publisher" : user.RoleName == "Publisher" ? "Theo vai trò" : "—",
                _archive.Checked ? "Đã xóa" : user.IsActive ? "Hoạt động" : "Bị khóa",
                (user.DeletedAt ?? user.CreatedAt).ToLocalTime());
        }
    }

    private UserDto? GetSelectedUser()
    {
        if (_grid.SelectedRows.Count == 0) return null;

        var idCell = _grid.SelectedRows[0].Cells["colId"].Value;
        if (idCell is null) return null;

        var id = (int)idCell;
        return _allUsers.FirstOrDefault(u => u.Id == id);
    }
}
