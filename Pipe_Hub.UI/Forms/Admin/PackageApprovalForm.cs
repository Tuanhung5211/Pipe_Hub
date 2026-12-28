using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Forms.Base;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Admin;

public sealed class PackageApprovalForm : BaseCrudForm
{
    private readonly IBuildService _builds;
    private readonly TextBox _details = new()
    {
        Multiline = true, ReadOnly = true, Dock = DockStyle.Bottom, BorderStyle = BorderStyle.None,
        ScrollBars = ScrollBars.Vertical, AccessibleName = "Thông tin trước khi duyệt"
    };
    private IReadOnlyList<BuildDto> _pending = [];
    private bool _busy;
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
            _details.Height = FrostyTheme.StorePixels(168, DeviceDpi);
            _details.Font = FrostyTheme.StoreText(DeviceDpi).Body;
            _details.ForeColor = FrostyTheme.Text;
            _details.BackColor = FrostyTheme.DetailBackdrop;
            DarkScrollPanel.ApplyDarkScrollTheme(_details);
            foreach (var (name, weight) in new[] { ("Trò chơi", 23), ("Nhà phát hành", 18), ("Phiên bản", 12), ("Bộ cài", 20), ("Dung lượng", 12), ("Gửi lúc", 16) })
                _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = name, FillWeight = weight });
            await OnRefreshClickedAsync();
        };
    }

    private void Preview()
    {
        _btnEdit.Enabled = _btnDelete.Enabled = Selected != null && !_busy;
        _details.Text = Selected is not { } item ? "" :
            $"BẢN STABLE    /    {item.GameTitle}    /    {item.Version}\r\nSHA-256    {item.PackageHash}\r\n\r\n{item.PatchNotes}";
    }

    protected override void OnSearchChanged(string keyword)
    {
        _grid.Rows.Clear();
        foreach (var item in _pending.Where(b => $"{b.GameTitle} {b.Version} {b.PackageName} {b.Publisher}"
            .Contains(keyword.Trim(), StringComparison.OrdinalIgnoreCase)))
        {
            int row = _grid.Rows.Add(item.GameTitle, item.Publisher ?? "", item.Version, item.PackageName ?? "",
                PackageDisplay.Size(item.PackageBytes ?? 0), $"{item.SubmittedAt?.ToLocalTime():dd/MM/yyyy HH:mm}");
            _grid.Rows[row].Tag = item;
        }
        Preview();
    }

    protected override void OnAddClicked() { }
    protected override async void OnEditClicked() => await DecideAsync(true);
    protected override async void OnDeleteClicked() => await DecideAsync(false);
    protected override Task OnRefreshClickedAsync() => this.RunSafeAsync(async () =>
    {
        _pending = await _builds.PendingPackagesAsync();
        if (!IsDisposed) OnSearchChanged(_txtSearch.Text);
    });

    private async Task DecideAsync(bool accept)
    {
        if (_busy || Selected is not { } item) return;
        string? note = null;
        string title = $"{item.GameTitle}  •  {item.Version}  •  {item.PackageName}";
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
                if (!result.IsSuccess) MessageBox.Show(this, result.ErrorMessage, Text);
                await OnRefreshClickedAsync();
            });
        }
        finally
        {
            _busy = false;
            if (!IsDisposed) { _toolStrip.Enabled = true; Preview(); }
        }
    }
}
