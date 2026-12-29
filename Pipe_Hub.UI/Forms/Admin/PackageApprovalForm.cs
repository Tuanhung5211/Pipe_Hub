using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Forms.Base;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Admin;

public sealed class PackageApprovalForm : BaseCrudForm
{
    private readonly IBuildService _builds;
    private readonly ReviewDetails _details = new("Thông tin bộ cài chờ duyệt");
    private IReadOnlyList<BuildDto> _pending = [];
    private bool _busy, _loading;
    private BuildDto? Selected => _grid.CurrentRow?.Tag as BuildDto;

    public PackageApprovalForm(IBuildService builds)
    {
        _builds = builds;
        Text = "Duyệt bộ cài";
        _btnAdd.Visible = false;
        _btnEdit.Text = "Duyệt bộ cài";
        _btnDelete.Text = "Từ chối";
        Controls.Add(_details);
        Controls.SetChildIndex(_details, 1);
        _grid.CurrentCellChanged += (_, _) => Preview();
        Load += async (_, _) =>
        {
            WorkspaceStyle.Table(this, Text, _toolStrip, _grid, "bộ cài", "Tìm game, tệp, nhà phát hành",
                "Không có bộ cài chờ duyệt.", WorkspaceStyle.AdminWidth);
            _details.Configure(_grid);
            foreach (var (name, weight) in new[] { ("Trò chơi", 23), ("Nhà phát hành", 18), ("Phiên bản", 12), ("Bộ cài", 20), ("Dung lượng", 12), ("Gửi lúc", 16) })
                _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = name, FillWeight = weight });
            await OnRefreshClickedAsync();
        };
    }

    private void Preview()
    {
        _btnEdit.Enabled = _btnDelete.Enabled = Selected != null && !_busy && !_loading;
        if (Selected is not { } item) { _details.Display("", ""); return; }
        _details.Display($"{item.GameTitle}    /    {item.Version}    /    {item.Channel}    ·    {item.Publisher ?? "Chưa rõ nhà phát hành"}",
            PackageDisplay.Details(item));
    }

    protected override void OnSearchChanged(string keyword)
    {
        var id = Selected?.Id;
        var term = StoreSearch.Normalize(keyword);
        _grid.Rows.Clear();
        foreach (var item in _pending)
        {
            if (term.Length > 0 && !StoreSearch.Normalize(
                $"{item.GameTitle} {item.Version} {item.PackageName} {item.Publisher} {item.PatchNotes} {item.PackageHash}").Contains(term))
                continue;
            int index = _grid.Rows.Add(item.GameTitle, item.Publisher ?? "—", item.Version, item.PackageName ?? "—",
                item.PackageBytes is long bytes ? PackageDisplay.Size(bytes) : "Chưa rõ",
                item.SubmittedAt is DateTime sent ? PackageDisplay.Time(sent) : "—");
            var row = _grid.Rows[index];
            row.Tag = item;
            if (id == item.Id) _grid.CurrentCell = row.Cells[0];
        }
        Preview();
    }

    protected override void OnAddClicked() { }
    protected override async void OnEditClicked() => await DecideAsync(true);
    protected override async void OnDeleteClicked() => await DecideAsync(false);
    protected override Task OnRefreshClickedAsync() => _busy ? Task.CompletedTask : ReloadAsync();

    private async Task ReloadAsync()
    {
        if (_loading || IsDisposed) return;
        _loading = true;
        _btnRefresh.Enabled = false;
        Preview();
        try
        {
            await this.RunSafeAsync(async () =>
            {
                _pending = await _builds.PendingPackagesAsync();
                if (!IsDisposed) OnSearchChanged(_txtSearch.Text);
            });
        }
        finally
        {
            _loading = false;
            if (!IsDisposed) { _btnRefresh.Enabled = true; Preview(); }
        }
    }

    private async Task DecideAsync(bool accept)
    {
        if (_busy || _loading || Selected is not { } item) return;
        string? note = null;
        string title = $"{item.GameTitle}  •  {item.Version}  •  {item.PackageName}  •  {item.Publisher}";
        if (accept)
        {
            if (MessageBox.Show(this, $"Đồng ý cho phát hành {title}?\n\nHệ thống kiểm tra SHA-256, không chạy hoặc quét mã độc trong bộ cài.",
                Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        }
        else
        {
            note = Shared.DecisionDialog.Rejection(this, "Từ chối bộ cài", title, "nhà phát hành");
            if (note == null) return;
        }
        _busy = true;
        _toolStrip.Enabled = false;
        try
        {
            await this.RunSafeAsync(async () =>
            {
                var result = await _builds.ReviewPackageAsync(item.Id, item.UpdatedAt, accept, note);
                if (IsDisposed) return;
                if (result.IsSuccess)
                {
                    _pending = _pending.Where(b => b.Id != item.Id).ToList();
                    OnSearchChanged(_txtSearch.Text);
                }
                else MessageBox.Show(this, result.ErrorMessage, Text);
                await ReloadAsync();
            });
        }
        finally
        {
            _busy = false;
            if (!IsDisposed) { _toolStrip.Enabled = true; Preview(); }
        }
    }
}
