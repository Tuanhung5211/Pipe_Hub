using Pipe_Hub.BLL.Common;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Forms.Base;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Shared;

internal sealed class GameItemsForm : BaseCrudForm
{
    private readonly IInGameItemService _service;
    private readonly int _gameId;
    private readonly bool _manage;
    private IReadOnlyList<InGameItemDto> _items = [];
    private InGameItemDto? Selected => _grid.CurrentRow?.DataBoundItem as InGameItemDto;

    internal GameItemsForm(IInGameItemService service, int gameId, string title, bool manage)
    {
        (_service, _gameId, _manage) = (service, gameId, manage);
        Text = $"Vật phẩm · {title}";
        ClientSize = new Size(840, 480);
        _btnAdd.Text = manage ? "Thêm vật phẩm" : "Mua bằng ví";
        _btnEdit.Available = _btnDelete.Available = manage;
        _grid.AutoGenerateColumns = false;
        _grid.ReadOnly = true;
        _grid.AllowUserToAddRows = _grid.AllowUserToDeleteRows = false;
        _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _grid.MultiSelect = false;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        void Column(string property, string label, int weight)
        {
            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = label, DataPropertyName = property, FillWeight = weight,
                SortMode = DataGridViewColumnSortMode.Automatic
            });
        }
        Column(nameof(InGameItemDto.Name), "Vật phẩm", 27);
        Column(nameof(InGameItemDto.Description), "Mô tả", 39);
        Column(nameof(InGameItemDto.Price), "Giá (đ)", 18);
        _grid.Columns[2].DefaultCellStyle.Format = "N0";
        _grid.CellFormatting += (_, e) =>
        {
            if (e.ColumnIndex == 2 && e.RowIndex >= 0 && _grid.Rows[e.RowIndex].DataBoundItem is InGameItemDto { IsDeleted: true })
            {
                e.Value = "Ngừng bán";
                e.FormattingApplied = true;
            }
        };
        if (!manage) Column(nameof(InGameItemDto.OwnedQuantity), "Đã có", 16);
        _grid.SelectionChanged += (_, _) => UpdateButtons();
        Load += async (_, _) =>
        {
            WorkspaceStyle.Table(this, Text, _toolStrip, _grid, "vật phẩm", "Tìm vật phẩm", "Chưa có vật phẩm phù hợp", WorkspaceStyle.AdminWidth);
            await OnRefreshClickedAsync();
        };
    }

    private void UpdateButtons()
    {
        _btnEdit.Enabled = _btnDelete.Enabled = Selected != null;
        _btnAdd.Enabled = _manage || Selected is { IsDeleted: false };
    }

    protected override void OnSearchChanged(string keyword)
    {
        var term = keyword.Trim();
        var rows = _items.Where(i => $"{i.Name} {i.Description}".Contains(term, StringComparison.CurrentCultureIgnoreCase)).ToList();
        _grid.DataSource = new SortableBindingList<InGameItemDto>(rows);
        SetCountLabel(rows.Count);
        UpdateButtons();
    }

    protected override Task OnRefreshClickedAsync() => this.RunSafeAsync(async () =>
    {
        _items = _manage ? await _service.GetItemsAsync(_gameId) : await _service.GetStoreItemsAsync(_gameId);
        if (!IsDisposed) OnSearchChanged(_txtSearch.Text);
    });

    protected override async void OnAddClicked()
    {
        if (_manage) { await EditAsync(null); return; }
        if (Selected is not { IsDeleted: false } item) return;
        if (MessageBox.Show(this, $"Mua 1 × {item.Name} với giá {item.Price:N0} đ từ ví Pipe Hub?",
            "Xác nhận mua", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
            await ExecuteAsync(() => _service.PurchaseAsync(item.Id, item.Price));
    }

    protected override async void OnEditClicked()
    {
        if (_manage && Selected is { } item) await EditAsync(item);
    }

    protected override async void OnDeleteClicked()
    {
        if (_manage && Selected is { } item && MessageBox.Show(this, $"Ngừng bán {item.Name}? Người mua vẫn giữ vật phẩm.",
            "Ngừng bán", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            await ExecuteAsync(() => _service.DeleteItemAsync(item.Id));
    }

    private async Task ExecuteAsync(Func<Task<Result>> action)
    {
        if (!_toolStrip.Enabled) return;
        _toolStrip.Enabled = false;
        try
        {
            await this.RunSafeAsync(async () =>
            {
                var result = await action();
                if (IsDisposed) return;
                if (!result.IsSuccess) MessageBox.Show(this, result.ErrorMessage, Text);
                await OnRefreshClickedAsync();
            });
        }
        finally { if (!IsDisposed) _toolStrip.Enabled = true; }
    }

    private async Task EditAsync(InGameItemDto? item)
    {
        using var edit = new Form
        {
            Text = item == null ? "Thêm vật phẩm" : "Sửa vật phẩm", StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(480, 290), FormBorderStyle = FormBorderStyle.FixedDialog,
            AutoScaleDimensions = new SizeF(96, 96), AutoScaleMode = AutoScaleMode.Dpi, MaximizeBox = false, MinimizeBox = false
        };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 2, RowCount = 4 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (int height in new[] { 42, 42, 120, 48 }) layout.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
        var name = new TextBox { Text = item?.Name ?? "", MaxLength = 120, Dock = DockStyle.Fill };
        var price = new NumericUpDown { Maximum = 1_000_000_000, ThousandsSeparator = true, Value = item?.Price ?? 0, Dock = DockStyle.Fill };
        var description = new TextBox { Text = item?.Description ?? "", Multiline = true, MaxLength = 500, Dock = DockStyle.Fill };
        var save = new FrostyButton(primary: true) { Text = "Lưu vật phẩm", Dock = DockStyle.Fill };
        int row = 0;
        foreach (string label in new[] { "Tên", "Giá (đ)", "Mô tả" })
            layout.Controls.Add(new Label { Text = label, AutoSize = true }, 0, row++);
        layout.Controls.Add(name, 1, 0);
        layout.Controls.Add(price, 1, 1);
        layout.Controls.Add(description, 1, 2);
        layout.Controls.Add(save, 1, 3);
        edit.Controls.Add(layout);
        FrostyTheme.ApplyAll(edit);
        edit.AcceptButton = save;
        save.Click += async (_, _) =>
        {
            save.Enabled = false;
            await edit.RunSafeAsync(async () =>
            {
                var result = item == null
                    ? await _service.CreateItemAsync(_gameId, name.Text, price.Value, description.Text)
                    : await _service.UpdateItemAsync(item.Id, name.Text, price.Value, description.Text);
                if (edit.IsDisposed) return;
                if (result.IsSuccess) edit.DialogResult = DialogResult.OK;
                else MessageBox.Show(edit, result.ErrorMessage, edit.Text);
            });
            if (!edit.IsDisposed) save.Enabled = true;
        };
        if (edit.ShowDialog(this) == DialogResult.OK && !IsDisposed) await OnRefreshClickedAsync();
    }
}
