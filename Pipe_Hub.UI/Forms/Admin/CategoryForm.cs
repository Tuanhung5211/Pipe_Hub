using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Admin;

/// <summary>
/// Form quản lý danh mục (Genre / Tag / Language) cho Admin.
/// Dùng TabControl 3 tab, mỗi tab có 1 grid + panel nhập liệu riêng
/// (không dùng BaseCrudForm vì form cha chỉ hỗ trợ 1 grid).
/// </summary>
public class CategoryForm : Form
{
    private readonly ICategoryService _categoryService;

    private ToolStrip _toolStrip = null!;
    private ToolStripButton _btnRefresh = null!;
    private TabControl _tabs = null!;

    // ===== Tab Genre =====
    private DataGridView _gridGenre = null!;
    private TextBox _txtGenreName = null!;
    private TextBox _txtGenreDescription = null!;
    private int? _selectedGenreId;

    // ===== Tab Tag =====
    private DataGridView _gridTag = null!;
    private TextBox _txtTagName = null!;
    private int? _selectedTagId;

    // ===== Tab Language =====
    private DataGridView _gridLanguage = null!;
    private TextBox _txtLanguageName = null!;
    private TextBox _txtLanguageCode = null!;
    private int? _selectedLanguageId;

    public CategoryForm(ICategoryService categoryService)
    {
        _categoryService = categoryService;

        InitializeComponents();
        FrostyTheme.ApplyAll(this); // T12 Buoc 3: dong bo theme quan tri (giu kieu quan tri, khong doi bo cuc)

        Load += (_, _) =>
        {
            var count = WorkspaceStyle.Heading(this, Text, WorkspaceStyle.AdminWidth);
            WorkspaceStyle.Toolbar(_toolStrip);
            var grids = new[] { _gridGenre, _gridTag, _gridLanguage };
            void Count()
            {
                if (_tabs.SelectedIndex >= 0) count.Text = $"{grids[_tabs.SelectedIndex].RowCount:N0} mục";
            }
            foreach (var grid in grids)
            {
                WorkspaceStyle.Grid(grid);
                grid.RowsAdded += (_, _) => Count();
                grid.RowsRemoved += (_, _) => Count();
            }
            _tabs.SelectedIndexChanged += (_, _) => Count();
        };
        Load += async (s, e) => await RefreshAllAsync();
    }

    private void InitializeComponents()
    {
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;

        Text = "Quản lý danh mục";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(900, 600);
        MinimumSize = new Size(700, 450);
        Font = FrostyTheme.UiFont;

        // ==== ToolStrip ====
        _toolStrip = new ToolStrip
        {
            Dock = DockStyle.Top,
            GripStyle = ToolStripGripStyle.Hidden,
            Padding = new Padding(4)
        };

        _btnRefresh = new ToolStripButton("Làm mới")
        {
            DisplayStyle = ToolStripItemDisplayStyle.Text
        };
        _btnRefresh.Click += async (s, e) => await RefreshAllAsync();
        _toolStrip.Items.Add(_btnRefresh);

        // ==== Tabs ====
        _tabs = new CategoryTabs
        {
            Dock = DockStyle.Fill,
            Font = FrostyTheme.UiFont
        };
        _tabs.TabPages.Add(BuildGenreTab());
        _tabs.TabPages.Add(BuildTagTab());
        _tabs.TabPages.Add(BuildLanguageTab());

        Controls.Add(_tabs);
        Controls.Add(_toolStrip);
    }

    private static DataGridView CreateGrid()
    {
        return new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            RowHeadersVisible = false,
            BackgroundColor = FrostyTheme.PanelSoft,
            BorderStyle = BorderStyle.None
        };
    }

    private sealed class CategoryTabs : TabControl
    {
        internal CategoryTabs()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SizeMode = TabSizeMode.Fixed;
            ItemSize = new Size(148, 40);
            SelectedIndexChanged += (_, _) => Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(FrostyTheme.Panel);
            using var active = new SolidBrush(FrostyTheme.StoreTab);
            using var line = new SolidBrush(FrostyTheme.Accent);
            for (int i = 0; i < TabCount; i++)
            {
                var rect = GetTabRect(i);
                if (SelectedIndex == i)
                {
                    e.Graphics.FillRectangle(active, rect);
                    e.Graphics.FillRectangle(line, rect.Left, rect.Bottom - 2, rect.Width, 2);
                }
                TextRenderer.DrawText(e.Graphics, TabPages[i].Text, FrostyTheme.StoreText(DeviceDpi).Nav, rect,
                    SelectedIndex == i ? FrostyTheme.StoreWhite : FrostyTheme.Text,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            }
        }
    }

    private static Control BuildEditor((string Label, TextBox Field)[] fields,
        EventHandler add, EventHandler edit, EventHandler remove)
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Bottom, ColumnCount = fields.Length + 3, RowCount = 2,
            Height = 94, BackColor = FrostyTheme.PanelSoft, Padding = new Padding(12, 8, 12, 12), Tag = FrostyTheme.StoreStyled };
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 40));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 60));
        var errors = new ErrorProvider { BlinkStyle = ErrorBlinkStyle.NeverBlink };
        panel.Disposed += (_, _) => errors.Dispose();
        bool Check(int index)
        {
            var (label, box) = fields[index];
            int limit = index == 0 ? 100 : box.MaxLength;
            string error = index == 0 && string.IsNullOrWhiteSpace(box.Text) ? $"Vui lòng nhập {label.ToLower()}."
                : box.Text.Trim().Length > limit ? $"{label} tối đa {limit} ký tự." : "";
            errors.SetError(box, error);
            return error.Length == 0;
        }
        for (int i = 0; i < fields.Length; i++)
        {
            var (label, box) = fields[i];
            int index = i;
            box.Validating += (_, _) => Check(index);
            box.TextChanged += (_, _) => errors.SetError(box, "");
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / fields.Length));
            panel.Controls.Add(new Label { Text = label, Dock = DockStyle.Fill, ForeColor = FrostyTheme.Text,
                TextAlign = ContentAlignment.MiddleLeft, Font = FrostyTheme.HeaderFont }, i, 0);
            box.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            box.Margin = new Padding(4, 0, 16, 0);
            FrostyTheme.ApplyTextBox(box);
            panel.Controls.Add(box, i, 1);
        }
        void ActionButton(string caption, EventHandler click, bool primary)
        {
            var button = new Pipe_Hub.UI.Controls.FrostyButton(primary: primary) { Text = caption, Dock = DockStyle.Fill };
            button.Click += (sender, e) =>
            {
                if (click != remove)
                {
                    bool valid = true;
                    for (int i = 0; i < fields.Length; i++) valid &= Check(i);
                    if (!valid) return;
                }
                click(sender, e);
            };
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 108));
            panel.Controls.Add(button, panel.ColumnStyles.Count - 1, 1);
        }
        ActionButton("Thêm", add, true);
        ActionButton("Sửa", edit, false);
        ActionButton("Xóa", remove, false);
        return panel;
    }

    // =====================================================================
    // TAB: THỂ LOẠI
    // =====================================================================

    private TabPage BuildGenreTab()
    {
        var tab = new TabPage("Thể loại") { Padding = new Padding(3) };

        _gridGenre = CreateGrid();
        _gridGenre.SelectionChanged += (s, e) => SyncGenreSelection();

        _txtGenreName = new TextBox();
        _txtGenreDescription = new TextBox { MaxLength = 500 };
        var panel = BuildEditor([("Tên thể loại", _txtGenreName), ("Mô tả", _txtGenreDescription)],
            BtnGenreAdd_Click, BtnGenreEdit_Click, BtnGenreDelete_Click);

        tab.Controls.Add(_gridGenre);
        tab.Controls.Add(panel);

        return tab;
    }

    private async Task LoadGenresAsync()
    {
        var genres = await _categoryService.GetGenresAsync();

        _selectedGenreId = null;
        _txtGenreName.Clear();
        _txtGenreDescription.Clear();

        _gridGenre.DataSource = null;
        _gridGenre.Columns.Clear();
        _gridGenre.AutoGenerateColumns = false;

        _gridGenre.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "colGenreId",
            DataPropertyName = "Id",
            Visible = false
        });
        _gridGenre.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "colGenreName",
            HeaderText = "Tên thể loại",
            DataPropertyName = "Name",
            FillWeight = 40
        });
        _gridGenre.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "colGenreDescription",
            HeaderText = "Mô tả",
            DataPropertyName = "Description",
            FillWeight = 60
        });

        foreach (var genre in genres)
        {
            _gridGenre.Rows.Add(genre.Id, genre.Name, (object?)genre.Description ?? DBNull.Value);
        }

        if (_gridGenre.Rows.Count > 0)
        {
            _gridGenre.Rows[0].Selected = true;
        }
        SyncGenreSelection();
    }

    private void SyncGenreSelection()
    {
        if (_gridGenre.SelectedRows.Count == 0)
        {
            _selectedGenreId = null;
            return;
        }

        var row = _gridGenre.SelectedRows[0];
        if (row.Cells["colGenreId"].Value is not int id)
        {
            _selectedGenreId = null;
            return;
        }

        _selectedGenreId = id;
        _txtGenreName.Text = row.Cells["colGenreName"].Value?.ToString() ?? string.Empty;
        _txtGenreDescription.Text = row.Cells["colGenreDescription"].Value?.ToString() ?? string.Empty;
    }

    private async void BtnGenreAdd_Click(object? sender, EventArgs e)
    {
        await this.RunSafeAsync(async () =>
        {
            var result = await _categoryService.CreateGenreAsync(_txtGenreName.Text, _txtGenreDescription.Text);

            if (!result.IsSuccess)
            {
                MessageBox.Show(result.ErrorMessage ?? "Thêm thể loại thất bại.", "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            await LoadGenresAsync();
        });
    }

    private async void BtnGenreEdit_Click(object? sender, EventArgs e)
    {
        if (_selectedGenreId is not int id)
        {
            MessageBox.Show("Vui lòng chọn 1 thể loại để sửa.", "Thông báo",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        await this.RunSafeAsync(async () =>
        {
            var result = await _categoryService.UpdateGenreAsync(id, _txtGenreName.Text, _txtGenreDescription.Text);

            if (!result.IsSuccess)
            {
                MessageBox.Show(result.ErrorMessage ?? "Cập nhật thể loại thất bại.", "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            await LoadGenresAsync();
        });
    }

    private async void BtnGenreDelete_Click(object? sender, EventArgs e)
    {
        if (_selectedGenreId is not int id)
        {
            MessageBox.Show("Vui lòng chọn 1 thể loại để xóa.", "Thông báo",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var confirm = MessageBox.Show("Bạn có chắc muốn xóa thể loại này?", "Xác nhận",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (confirm != DialogResult.Yes) return;

        await this.RunSafeAsync(async () =>
        {
            var result = await _categoryService.DeleteGenreAsync(id);

            if (!result.IsSuccess)
            {
                MessageBox.Show(result.ErrorMessage ?? "Xóa thể loại thất bại.", "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            await LoadGenresAsync();
        });
    }

    // =====================================================================
    // TAB: THẺ
    // =====================================================================

    private TabPage BuildTagTab()
    {
        var tab = new TabPage("Thẻ") { Padding = new Padding(3) };

        _gridTag = CreateGrid();
        _gridTag.SelectionChanged += (s, e) => SyncTagSelection();

        _txtTagName = new TextBox();
        var panel = BuildEditor([("Tên thẻ", _txtTagName)],
            BtnTagAdd_Click, BtnTagEdit_Click, BtnTagDelete_Click);

        tab.Controls.Add(_gridTag);
        tab.Controls.Add(panel);

        return tab;
    }

    private async Task LoadTagsAsync()
    {
        var tags = await _categoryService.GetTagsAsync();

        _selectedTagId = null;
        _txtTagName.Clear();

        _gridTag.DataSource = null;
        _gridTag.Columns.Clear();
        _gridTag.AutoGenerateColumns = false;

        _gridTag.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "colTagId",
            DataPropertyName = "Id",
            Visible = false
        });
        _gridTag.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "colTagName",
            HeaderText = "Tên thẻ",
            DataPropertyName = "Name",
            FillWeight = 100
        });

        foreach (var tag in tags)
        {
            _gridTag.Rows.Add(tag.Id, tag.Name);
        }

        if (_gridTag.Rows.Count > 0)
        {
            _gridTag.Rows[0].Selected = true;
        }
        SyncTagSelection();
    }

    private void SyncTagSelection()
    {
        if (_gridTag.SelectedRows.Count == 0)
        {
            _selectedTagId = null;
            return;
        }

        var row = _gridTag.SelectedRows[0];
        if (row.Cells["colTagId"].Value is not int id)
        {
            _selectedTagId = null;
            return;
        }

        _selectedTagId = id;
        _txtTagName.Text = row.Cells["colTagName"].Value?.ToString() ?? string.Empty;
    }

    private async void BtnTagAdd_Click(object? sender, EventArgs e)
    {
        await this.RunSafeAsync(async () =>
        {
            var result = await _categoryService.CreateTagAsync(_txtTagName.Text);

            if (!result.IsSuccess)
            {
                MessageBox.Show(result.ErrorMessage ?? "Thêm thẻ thất bại.", "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            await LoadTagsAsync();
        });
    }

    private async void BtnTagEdit_Click(object? sender, EventArgs e)
    {
        if (_selectedTagId is not int id)
        {
            MessageBox.Show("Vui lòng chọn 1 thẻ để sửa.", "Thông báo",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        await this.RunSafeAsync(async () =>
        {
            var result = await _categoryService.UpdateTagAsync(id, _txtTagName.Text);

            if (!result.IsSuccess)
            {
                MessageBox.Show(result.ErrorMessage ?? "Cập nhật thẻ thất bại.", "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            await LoadTagsAsync();
        });
    }

    private async void BtnTagDelete_Click(object? sender, EventArgs e)
    {
        if (_selectedTagId is not int id)
        {
            MessageBox.Show("Vui lòng chọn 1 thẻ để xóa.", "Thông báo",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var confirm = MessageBox.Show("Bạn có chắc muốn xóa thẻ này?", "Xác nhận",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (confirm != DialogResult.Yes) return;

        await this.RunSafeAsync(async () =>
        {
            var result = await _categoryService.DeleteTagAsync(id);

            if (!result.IsSuccess)
            {
                MessageBox.Show(result.ErrorMessage ?? "Xóa thẻ thất bại.", "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            await LoadTagsAsync();
        });
    }

    // =====================================================================
    // TAB: NGÔN NGỮ
    // =====================================================================

    private TabPage BuildLanguageTab()
    {
        var tab = new TabPage("Ngôn ngữ") { Padding = new Padding(3) };

        _gridLanguage = CreateGrid();
        _gridLanguage.SelectionChanged += (s, e) => SyncLanguageSelection();

        _txtLanguageName = new TextBox();
        _txtLanguageCode = new TextBox { MaxLength = 10 };
        var panel = BuildEditor([("Tên ngôn ngữ", _txtLanguageName), ("Mã ngôn ngữ", _txtLanguageCode)],
            BtnLanguageAdd_Click, BtnLanguageEdit_Click, BtnLanguageDelete_Click);

        tab.Controls.Add(_gridLanguage);
        tab.Controls.Add(panel);

        return tab;
    }

    private async Task LoadLanguagesAsync()
    {
        var languages = await _categoryService.GetLanguagesAsync();

        _selectedLanguageId = null;
        _txtLanguageName.Clear();
        _txtLanguageCode.Clear();

        _gridLanguage.DataSource = null;
        _gridLanguage.Columns.Clear();
        _gridLanguage.AutoGenerateColumns = false;

        _gridLanguage.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "colLanguageId",
            DataPropertyName = "Id",
            Visible = false
        });
        _gridLanguage.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "colLanguageName",
            HeaderText = "Tên ngôn ngữ",
            DataPropertyName = "Name",
            FillWeight = 60
        });
        _gridLanguage.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "colLanguageCode",
            HeaderText = "Mã",
            DataPropertyName = "Code",
            FillWeight = 40
        });

        foreach (var language in languages)
        {
            _gridLanguage.Rows.Add(language.Id, language.Name, (object?)language.Code ?? DBNull.Value);
        }

        if (_gridLanguage.Rows.Count > 0)
        {
            _gridLanguage.Rows[0].Selected = true;
        }
        SyncLanguageSelection();
    }

    private void SyncLanguageSelection()
    {
        if (_gridLanguage.SelectedRows.Count == 0)
        {
            _selectedLanguageId = null;
            return;
        }

        var row = _gridLanguage.SelectedRows[0];
        if (row.Cells["colLanguageId"].Value is not int id)
        {
            _selectedLanguageId = null;
            return;
        }

        _selectedLanguageId = id;
        _txtLanguageName.Text = row.Cells["colLanguageName"].Value?.ToString() ?? string.Empty;
        _txtLanguageCode.Text = row.Cells["colLanguageCode"].Value?.ToString() ?? string.Empty;
    }

    private async void BtnLanguageAdd_Click(object? sender, EventArgs e)
    {
        await this.RunSafeAsync(async () =>
        {
            var result = await _categoryService.CreateLanguageAsync(_txtLanguageName.Text, _txtLanguageCode.Text);

            if (!result.IsSuccess)
            {
                MessageBox.Show(result.ErrorMessage ?? "Thêm ngôn ngữ thất bại.", "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            await LoadLanguagesAsync();
        });
    }

    private async void BtnLanguageEdit_Click(object? sender, EventArgs e)
    {
        if (_selectedLanguageId is not int id)
        {
            MessageBox.Show("Vui lòng chọn 1 ngôn ngữ để sửa.", "Thông báo",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        await this.RunSafeAsync(async () =>
        {
            var result = await _categoryService.UpdateLanguageAsync(id, _txtLanguageName.Text, _txtLanguageCode.Text);

            if (!result.IsSuccess)
            {
                MessageBox.Show(result.ErrorMessage ?? "Cập nhật ngôn ngữ thất bại.", "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            await LoadLanguagesAsync();
        });
    }

    private async void BtnLanguageDelete_Click(object? sender, EventArgs e)
    {
        if (_selectedLanguageId is not int id)
        {
            MessageBox.Show("Vui lòng chọn 1 ngôn ngữ để xóa.", "Thông báo",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var confirm = MessageBox.Show("Bạn có chắc muốn xóa ngôn ngữ này?", "Xác nhận",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (confirm != DialogResult.Yes) return;

        await this.RunSafeAsync(async () =>
        {
            var result = await _categoryService.DeleteLanguageAsync(id);

            if (!result.IsSuccess)
            {
                MessageBox.Show(result.ErrorMessage ?? "Xóa ngôn ngữ thất bại.", "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            await LoadLanguagesAsync();
        });
    }

    // =====================================================================

    private async Task RefreshAllAsync()
    {
        await this.RunSafeAsync(async () =>
        {
            await LoadGenresAsync();
            await LoadTagsAsync();
            await LoadLanguagesAsync();
        });
    }
}
