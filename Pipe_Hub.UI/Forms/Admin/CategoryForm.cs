using Pipe_Hub.BLL.Common;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Admin;

public partial class CategoryForm : Form
{
    private readonly ActionToolStrip _toolbar = new();
    private readonly CategoryTabs _tabs = new() { Dock = DockStyle.Fill, Font = FrostyTheme.UiFont };
    private readonly List<DataGridView> _grids = [];
    private readonly List<Func<Task>> _reloadTabs = [];

    public CategoryForm(ICategoryService categories)
    {
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "Quản lý danh mục";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(900, 600);
        MinimumSize = new Size(700, 450);
        Font = FrostyTheme.UiFont;

        _toolbar.AddAsyncButton("Làm mới", RefreshAllAsync);
        BuildTabs(categories);
        Controls.Add(_tabs);
        Controls.Add(_toolbar);
        FrostyTheme.ApplyAll(this);
        Load += async (_, _) =>
        {
            ConfigureGrids();
            await RefreshAllAsync();
        };
    }

    // Mỗi tab khai báo dữ liệu, thao tác và cột phụ (nếu có) ở một chỗ.
    private void BuildTabs(ICategoryService service)
    {
        AddCategory("Thể loại", "Genre",
            load: async () => (await service.GetGenresAsync()).Select(g => new Row(g.Id, g.Name, g.Description)),
            create: async (name, description) => await service.CreateGenreAsync(name, description),
            update: service.UpdateGenreAsync,
            delete: service.DeleteGenreAsync,
            extra: new ExtraColumn("Description", "Mô tả", "Mô tả", 500, 60));

        AddCategory("Thẻ", "Tag",
            load: async () => (await service.GetTagsAsync()).Select(t => new Row(t.Id, t.Name)),
            create: async (name, _) => await service.CreateTagAsync(name),
            update: (id, name, _) => service.UpdateTagAsync(id, name),
            delete: service.DeleteTagAsync);

        AddCategory("Ngôn ngữ", "Language",
            load: async () => (await service.GetLanguagesAsync()).Select(l => new Row(l.Id, l.Name, l.Code)),
            create: async (name, code) => await service.CreateLanguageAsync(name, code),
            update: service.UpdateLanguageAsync,
            delete: service.DeleteLanguageAsync,
            extra: new ExtraColumn("Code", "Mã", "Mã ngôn ngữ", 10, 40));
    }

    private sealed record Row(int Id, string Name, string? Extra = null);
    private sealed record ExtraColumn(string Key, string Header, string Label, int MaxLength, int Weight);

    private void AddCategory(string title, string key, Func<Task<IEnumerable<Row>>> load,
        Func<string, string, Task<Result>> create, Func<int, string, string, Task<Result>> update,
        Func<int, Task<Result>> delete, ExtraColumn? extra = null)
    {
        string entity = title.ToLowerInvariant();
        string nameLabel = $"Tên {entity}";
        var name = new TextBox();
        var detail = extra == null ? null : new TextBox { MaxLength = extra.MaxLength };
        var grid = CreateGrid();
        grid.AutoGenerateColumns = false;
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = $"col{key}Id", DataPropertyName = "Id", Visible = false
        });
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = $"col{key}Name", DataPropertyName = "Name", HeaderText = nameLabel,
            FillWeight = 100 - (extra?.Weight ?? 0)
        });
        if (extra != null)
            grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = $"col{key}{extra.Key}", DataPropertyName = extra.Key,
                HeaderText = extra.Header, FillWeight = extra.Weight
            });

        Row? Selected() => grid.SelectedRows.Count == 0 ? null : grid.SelectedRows[0].Tag as Row;
        void ShowSelection()
        {
            if (Selected() is not { } row) return;
            name.Text = row.Name;
            if (detail != null) detail.Text = row.Extra ?? "";
        }

        async Task ReloadAsync()
        {
            var rows = await load();
            if (grid.IsDisposed) return;
            grid.Rows.Clear();
            name.Clear();
            detail?.Clear();
            foreach (var row in rows)
            {
                int index = detail == null ? grid.Rows.Add(row.Id, row.Name)
                    : grid.Rows.Add(row.Id, row.Name, (object?)row.Extra ?? DBNull.Value);
                grid.Rows[index].Tag = row;
            }
            if (grid.Rows.Count > 0) grid.Rows[0].Selected = true;
            ShowSelection();
        }

        async Task SaveAsync(string action, Func<Task<Result>> run)
        {
            await this.RunSafeAsync(async () =>
            {
                var result = await run();
                if (IsDisposed) return;
                if (result.IsSuccess) await ReloadAsync();
                else MessageBox.Show(result.ErrorMessage ?? $"{action} {entity} thất bại.", "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            });
        }

        async Task ChangeSelectedAsync(bool remove)
        {
            if (Selected() is not { } row)
            {
                string verb = remove ? "xóa" : "sửa";
                MessageBox.Show($"Vui lòng chọn 1 {entity} để {verb}.", "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (!remove)
            {
                await SaveAsync("Cập nhật", () => update(row.Id, name.Text, detail?.Text ?? ""));
                return;
            }
            if (MessageBox.Show($"Bạn có chắc muốn xóa {entity} này?", "Xác nhận",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                await SaveAsync("Xóa", () => delete(row.Id));
        }

        var editor = BuildEditor(extra == null ? [(nameLabel, name)] : [(nameLabel, name), (extra.Label, detail!)],
            async (_, _) => await SaveAsync("Thêm", () => create(name.Text, detail?.Text ?? "")),
            async (_, _) => await ChangeSelectedAsync(remove: false),
            async (_, _) => await ChangeSelectedAsync(remove: true));
        grid.SelectionChanged += (_, _) => ShowSelection();
        var tab = new TabPage(title) { Padding = new Padding(3) };
        tab.Controls.Add(grid);
        tab.Controls.Add(editor);
        _tabs.TabPages.Add(tab);
        _grids.Add(grid);
        _reloadTabs.Add(ReloadAsync);
    }

    private void ConfigureGrids()
    {
        var count = WorkspaceStyle.Heading(this, Text, WorkspaceStyle.AdminWidth);
        WorkspaceStyle.Toolbar(_toolbar);
        void Count()
        {
            if (_tabs.SelectedIndex >= 0) count.Text = $"{_grids[_tabs.SelectedIndex].RowCount:N0} mục";
        }
        foreach (var grid in _grids)
        {
            WorkspaceStyle.Grid(grid);
            grid.RowsAdded += (_, _) => Count();
            grid.RowsRemoved += (_, _) => Count();
        }
        _tabs.SelectedIndexChanged += (_, _) => Count();
        Count();
    }

    private Task RefreshAllAsync() => this.RunSafeAsync(async () =>
    {
        foreach (var reload in _reloadTabs)
        {
            if (IsDisposed) return;
            await reload();
        }
    });
}
