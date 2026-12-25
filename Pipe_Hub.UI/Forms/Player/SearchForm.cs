using Microsoft.Extensions.DependencyInjection;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

/// <summary>
/// Tìm kiếm game theo kiểu Steam (T4): mặc định "Danh sách ảnh" gồm các hàng 72px
/// (GameRowControl) phân trang 20 hàng/trang, cột bộ lọc bên phải; chuyển sang
/// "Bảng" vẫn dùng DataGridView cũ với đầy đủ lọc/sắp xếp như trước.
/// Lọc/sort do ISearchService (BLL) thực hiện — form chỉ trình bày và phân trang phía UI.
/// </summary>
public class SearchForm : Form
{
    private const int PageSize = 20;

    private readonly ISearchService _searchService;
    private readonly IGameService _gameService;
    private readonly IReviewService _reviewService;
    private readonly IServiceProvider _serviceProvider;
    private readonly DebounceTimer _debounce = new(300);
    private readonly ImageCache _cache = new(ImageCacheCapacity);
    private const int ImageCacheCapacity = 200;

    private Panel _colPanel = null!;
    private TextBox _txtSearch = null!;
    private Button _btnModeList = null!;
    private Button _btnModeTable = null!;
    private ComboBox _cboGenre = null!;
    private ComboBox _cboSort = null!;
    private ComboBox _cboPrice = null!;
    private CheckBox _chkSaleOnly = null!;
    private DarkScrollPanel _listScroller = null!;
    private DataGridView _grid = null!;
    private Panel _emptyPanel = null!;
    private Button _btnPrev = null!;
    private Button _btnNext = null!;
    private Label _lblPage = null!;
    private StatusStrip _statusStrip = null!;
    private ToolStripStatusLabel _lblCount = null!;
    private FrostyButton _btnDetail = null!;
    private FrostyButton _btnAddCart = null!;

    private List<GameSearchDto> _results = new();
    private bool _loaded;
    private bool _listMode = true;
    private int _currentPage = 1;

    public SearchForm(
        ISearchService searchService,
        IGameService gameService,
        IReviewService reviewService,
        IServiceProvider serviceProvider,
        string? initialKeyword = null)
    {
        _searchService = searchService;
        _gameService = gameService;
        _reviewService = reviewService;
        _serviceProvider = serviceProvider;
        InitializeComponents();
        if (!string.IsNullOrEmpty(initialKeyword))
            _txtSearch.Text = initialKeyword;
        Load += async (s, e) => await LoadGenresAsync();
    }

    /// <summary>T9 Bước 4: đặt từ khóa từ ô tìm Trang chủ (Enter) rồi lọc lại.</summary>
    public void SetSearchText(string text)
    {
        if (_txtSearch is null || IsDisposed) return;
        _txtSearch.Text = text ?? string.Empty;
        if (_loaded)
            _ = ApplyFiltersAsync();
    }

    private void InitializeComponents()
    {
        Text = "Tìm kiếm game";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(1280, 760);
        MinimumSize = new Size(900, 520);
        Font = FrostyTheme.UiFont;
        AutoScaleMode = AutoScaleMode.Dpi;

        _colPanel = new Panel { Location = new Point(0, 0), Size = new Size(1200, ClientSize.Height), BackColor = FrostyTheme.Page };
        _colPanel.Paint += (s, e) => FrostyTheme.DrawVerticalGradient(e.Graphics, _colPanel.ClientRectangle,
            FrostyTheme.Panel, FrostyTheme.Page);
        _colPanel.Resize += (_, _) => CenterColumn();

        // Header: tiêu đề + nút chuyển chế độ Danh sách ảnh / Bảng.
        var header = new Panel { Dock = DockStyle.Top, Height = 46, Padding = new Padding(12, 8, 12, 8), BackColor = Color.Transparent };
        var lblTitle = new Label
        {
            Text = "Tìm kiếm game",
            Dock = DockStyle.Left,
            Width = 220,
            Font = new Font("Segoe UI", 13F, FontStyle.Bold),
            ForeColor = FrostyTheme.Text,
            BackColor = Color.Transparent
        };
        _btnModeTable = ModeButton("Bảng", DockStyle.Right);
        _btnModeList = ModeButton("Danh sách ảnh", DockStyle.Right);
        _btnModeList.Click += (_, _) => SetMode(listMode: true);
        _btnModeTable.Click += (_, _) => SetMode(listMode: false);
        header.Controls.Add(lblTitle);
        header.Controls.Add(_btnModeTable);
        header.Controls.Add(_btnModeList);

        // Ô tìm kiếm.
        var searchPanel = new Panel { Dock = DockStyle.Top, Height = 42, Padding = new Padding(12, 6, 12, 6), BackColor = Color.Transparent };
        _txtSearch = new TextBox
        {
            Dock = DockStyle.Fill,
            PlaceholderText = "Tìm tên game, thể loại hoặc tag (Ctrl+F) — realtime, không phân biệt dấu",
            Height = 28
        };
        _txtSearch.TextChanged += (s, e) =>
            _debounce.Debounce(() => { if (!IsDisposed) _ = ApplyFiltersAsync(); });
        searchPanel.Controls.Add(_txtSearch);

        // Thân trang: danh sách/bảng bên trái, cột bộ lọc bên phải.
        var body = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
        _listScroller = new DarkScrollPanel { Dock = DockStyle.Fill, Margin = new Padding(0), Padding = new Padding(12, 8, 12, 8) };
        _listScroller.Resize += (_, _) => UpdateRowWidths();

        _grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            RowHeadersVisible = false,
            Visible = false
        };
        BuildGridColumns();
        _grid.CellFormatting += (s, e) =>
        {
            if (e.ColumnIndex < 0) return;
            var colName = _grid.Columns[e.ColumnIndex].Name;
            if ((colName == "colPrice" || colName == "colSale") && e.Value is not null)
            {
                e.Value = FrostyTheme.FormatPrice(Convert.ToDecimal(e.Value));
                e.FormattingApplied = true;
            }
        };
        _grid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) OpenDetail(); };

        _emptyPanel = BuildEmptyPanel();
        _emptyPanel.Visible = false;

        body.Controls.Add(_listScroller);
        body.Controls.Add(_grid);
        body.Controls.Add(_emptyPanel);

        var filterRail = BuildFilterRail();
        body.Controls.Add(filterRail);

        // Thanh dưới: phân trang + nút hành động (T9 Bước 8: Dock.Left + chiều cao cố định
        // để hàng nút không bị cắt mép dưới khi cửa sổ co lại).
        var bottom = new FrostyPanel { Dock = DockStyle.Bottom, Height = 46, Padding = new Padding(8, 6, 8, 6) };
        _btnPrev = new Button { Text = "Trước", Dock = DockStyle.Left, Width = 80, Height = 30, Margin = new Padding(0, 0, 8, 0), FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand };
        _btnPrev.Click += (_, _) => GoToPage(_currentPage - 1);
        _lblPage = new Label { Text = "Trang 1/1", Dock = DockStyle.Left, Width = 86, Height = 30, TextAlign = ContentAlignment.MiddleCenter };
        _btnNext = new Button { Text = "Sau", Dock = DockStyle.Left, Width = 80, Height = 30, Margin = new Padding(8, 0, 0, 0), FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand };
        _btnNext.Click += (_, _) => GoToPage(_currentPage + 1);
        _btnDetail = new FrostyButton(primary: true) { Text = "Chi tiết / Mua", Dock = DockStyle.Left, Width = 150, Height = 30, Margin = new Padding(20, 0, 0, 0) };
        _btnDetail.Click += (s, e) => OpenDetail();
        _btnAddCart = new FrostyButton { Text = "Thêm vào giỏ hàng", Dock = DockStyle.Left, Width = 170, Height = 30, Margin = new Padding(8, 0, 0, 0) };
        _btnAddCart.Click += async (s, e) => await AddSelectedToCartAsync();
        // Dock.Left xếp ngược thứ tự thêm: thêm từ phải sang trái.
        bottom.Controls.Add(_btnAddCart);
        bottom.Controls.Add(_btnDetail);
        bottom.Controls.Add(_btnNext);
        bottom.Controls.Add(_lblPage);
        bottom.Controls.Add(_btnPrev);

        // T14 mục 1: chỉ giữ StatusStrip của MainForm.
        _statusStrip = new StatusStrip { Dock = DockStyle.Bottom, Visible = false };
        _lblCount = new ToolStripStatusLabel { Text = "0 kết quả", Spring = true, TextAlign = ContentAlignment.MiddleLeft };
        _statusStrip.Items.Add(_lblCount);

        // T9b Bước 1: Fill (body) thêm sau cùng trong _colPanel để hàng nút đáy (bottom) không bị dồn xuống.
        _colPanel.Controls.Add(bottom);
        _colPanel.Controls.Add(body);
        _colPanel.Controls.Add(searchPanel);
        _colPanel.Controls.Add(header);

        // T9b Bước 1: Dock=Fill (_colPanel) phải thêm SAU các Dock=Bottom/Top khác —
        // trước đây _colPanel thêm sau _statusStrip trong danh sách nhưng vẫn...
        Controls.Add(_colPanel);
        Controls.Add(_statusStrip);
        _colPanel.BringToFront();
        CenterColumn();
        Resize += (_, _) => CenterColumn();
        SetMode(listMode: true);

        FrostyTheme.ApplyAll(this);
        this.RegisterShortcut(Keys.Control | Keys.F, () => _txtSearch.Focus());
        this.RegisterShortcut(Keys.F5, async () => await LoadGenresAsync());
    }

    private Button ModeButton(string text, DockStyle dock)
    {
        var btn = new Button
        {
            Text = text,
            Dock = dock,
            Width = 150,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Margin = new Padding(4, 0, 0, 0)
        };
        btn.FlatAppearance.BorderColor = FrostyTheme.Border;
        return btn;
    }

    private Panel BuildFilterRail()
    {
        var rail = new FrostyPanel { Dock = DockStyle.Right, Width = 300, Padding = new Padding(14) };
        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = Color.Transparent
        };

        Label RailLabel(string text) => new()
        {
            Text = text,
            AutoSize = true,
            Margin = new Padding(0, 10, 0, 4),
            Font = FrostyTheme.HeaderFont,
            ForeColor = FrostyTheme.Text
        };

        _cboGenre = new ComboBox { Width = 262, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 0, 0, 4) };
        _cboGenre.SelectedIndexChanged += (s, e) => _ = ApplyFiltersAsync();

        _cboPrice = new ComboBox { Width = 262, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 0, 0, 4) };
        _cboPrice.Items.AddRange(new object[] { "Tất cả", "Dưới 200k", "200k – 500k", "Trên 500k" });
        _cboPrice.SelectedIndex = 0;
        _cboPrice.SelectedIndexChanged += (s, e) => _ = ApplyFiltersAsync();

        _chkSaleOnly = new CheckBox { Text = "Đang giảm giá", AutoSize = true, Margin = new Padding(0, 6, 0, 0) };
        _chkSaleOnly.CheckedChanged += (s, e) => _ = ApplyFiltersAsync();

        _cboSort = new ComboBox { Width = 262, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 0, 0, 4) };
        _cboSort.Items.AddRange(new object[] { "Liên quan", "Tên A→Z", "Giá tăng dần", "Giá giảm dần", "Nhiều đánh giá nhất" });
        _cboSort.SelectedIndex = 0;
        _cboSort.SelectedIndexChanged += (s, e) => _ = ApplyFiltersAsync();

        flow.Controls.Add(new Label
        {
            Text = "BỘ LỌC",
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 6),
            Font = new Font("Segoe UI", 11F, FontStyle.Bold),
            ForeColor = FrostyTheme.Accent
        });
        flow.Controls.Add(RailLabel("Thể loại:"));
        flow.Controls.Add(_cboGenre);
        flow.Controls.Add(RailLabel("Khoảng giá:"));
        flow.Controls.Add(_cboPrice);
        flow.Controls.Add(_chkSaleOnly);
        flow.Controls.Add(RailLabel("Sắp xếp:"));
        flow.Controls.Add(_cboSort);
        rail.Controls.Add(flow);
        return rail;
    }

    private Panel BuildEmptyPanel()
    {
        var panel = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
        var flow = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            BackColor = Color.Transparent
        };
        var lbl = new Label
        {
            Text = "Không tìm thấy game phù hợp.\nHãy thử từ khóa khác hoặc xóa bộ lọc.",
            AutoSize = true,
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = FrostyTheme.TextMuted,
            Margin = new Padding(0, 0, 0, 12)
        };
        var btnClear = new FrostyButton(primary: true) { Text = "Xóa bộ lọc", Size = new Size(150, 34) };
        btnClear.Click += async (s, e) => await ClearFiltersAsync();
        flow.Controls.Add(lbl);
        flow.Controls.Add(btnClear);
        panel.Controls.Add(flow);
        panel.Resize += (_, _) =>
        {
            flow.Location = new Point(
                Math.Max(0, (panel.ClientSize.Width - flow.Width) / 2),
                Math.Max(0, (panel.ClientSize.Height - flow.Height) / 2));
        };
        return panel;
    }

    private void CenterColumn()
    {
        if (_colPanel is null) return;
        var w = FrostyTheme.ContentColumnWidth(Math.Max(280, ClientSize.Width));
        _colPanel.Width = w;
        _colPanel.Left = Math.Max(0, (ClientSize.Width - w) / 2);
        _colPanel.Height = ClientRectangle.Height;
    }

    private void SetMode(bool listMode)
    {
        _listMode = listMode;
        if (_btnModeList is null || _btnModeTable is null) return;
        _btnModeList.BackColor = listMode ? FrostyTheme.AccentDark : FrostyTheme.Panel;
        _btnModeList.ForeColor = listMode ? Color.White : FrostyTheme.Text;
        _btnModeTable.BackColor = !listMode ? FrostyTheme.AccentDark : FrostyTheme.Panel;
        _btnModeTable.ForeColor = !listMode ? Color.White : FrostyTheme.Text;
        _grid.Visible = !listMode;
        UpdateEmptyState();
    }

    private void UpdateEmptyState()
    {
        var showEmpty = _listMode && _loaded && _results.Count == 0;
        _emptyPanel.Visible = showEmpty;
        _listScroller.Visible = _listMode && !showEmpty;
    }

    private async Task ClearFiltersAsync()
    {
        _txtSearch.Text = string.Empty;
        if (_cboGenre.Items.Count > 0) _cboGenre.SelectedIndex = 0;
        if (_cboPrice.SelectedIndex != 0) _cboPrice.SelectedIndex = 0;
        if (_chkSaleOnly.Checked) _chkSaleOnly.Checked = false;
        if (_cboSort.SelectedIndex != 0) _cboSort.SelectedIndex = 0;
        await ApplyFiltersAsync();
    }

    private void GoToPage(int page)
    {
        var totalPages = Math.Max(1, (int)Math.Ceiling(_results.Count / (double)PageSize));
        _currentPage = Math.Clamp(page, 1, totalPages);
        RenderRows();
        UpdatePagingUi();
    }

    private void UpdatePagingUi()
    {
        var totalPages = Math.Max(1, (int)Math.Ceiling(_results.Count / (double)PageSize));
        _currentPage = Math.Clamp(_currentPage, 1, totalPages);
        _lblPage.Text = $"Trang {_currentPage}/{totalPages}";
        _btnPrev.Enabled = _currentPage > 1;
        _btnNext.Enabled = _currentPage < totalPages;
    }

    private void RenderRows()
    {
        // Dọn hàng cũ kèm Dispose để ảnh trong ImageCache không giữ tham chiếu thừa.
        var oldRows = _listScroller.Content.Controls.OfType<GameRowControl>().ToList();
        foreach (var row in oldRows)
        {
            _listScroller.Content.Controls.Remove(row);
            row.Dispose();
        }

        var start = (_currentPage - 1) * PageSize;
        var pageItems = _results.Skip(start).Take(PageSize).ToList();
        var rowWidth = Math.Max(320, _listScroller.ClientSize.Width - 24);
        var created = new List<GameRowControl>();

        for (var i = 0; i < pageItems.Count; i++)
        {
            var dto = pageItems[i];
            var row = new GameRowControl
            {
                Location = new Point(12, i * (FrostyTheme.SearchRowHeight + 8)),
                Width = rowWidth
            };
            row.Bind(new GameRowData
            {
                Id = dto.Id,
                Title = dto.Title,
                GenresText = dto.GenresText,
                // Không có ngày phát hành thật trong DTO/entity (T4b-2) — ẩn dòng ngày ở Tìm kiếm.
                CoverImagePath = dto.CoverImagePath,
                Price = dto.Price,
                SalePrice = dto.SalePrice < dto.Price ? dto.SalePrice : null,
                SteamReviewCount = dto.SteamReviewCount,
                // GameSearchDto không có FrostyKey: GameRowControl tự suy appId từ CoverImagePath để lấy tỉ lệ Steam (T8b).
            }, _cache);
            row.GameClicked += id => OpenDetailById(id);
            _listScroller.Content.Controls.Add(row);
            created.Add(row);
        }

        _ = LoadReviewCountsAsync(created);
    }

    private async Task LoadReviewCountsAsync(List<GameRowControl> rows)
    {
        foreach (var row in rows)
        {
            if (IsDisposed || row.IsDisposed || row.Data is null) continue;
            try
            {
                var reviews = await _reviewService.GetByGameAsync(row.Data.Id);
                if (IsDisposed || row.IsDisposed) continue;
                var recommended = reviews.Count(r => r.IsRecommended == true);
                row.SetReviewCounts(recommended, reviews.Count);
            }
            catch
            {
                // Badge giữ nguyên "Chưa đủ đánh giá" khi không tải được số review.
            }
        }
    }

    private void UpdateRowWidths()
    {
        var w = Math.Max(320, _listScroller.ClientSize.Width - 24);
        foreach (var row in _listScroller.Content.Controls.OfType<GameRowControl>())
            row.Width = w;
    }

    private void BuildGridColumns()
    {
        _grid.Columns.Clear();
        _grid.AutoGenerateColumns = false;
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colId", DataPropertyName = "Id", Visible = false });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Tên game", DataPropertyName = "Title", FillWeight = 26 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Thể loại", DataPropertyName = "GenresText", FillWeight = 20 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "colPrice",
            HeaderText = "Giá gốc",
            DataPropertyName = "Price",
            FillWeight = 11,
            DefaultCellStyle = new DataGridViewCellStyle { Format = "N0", Alignment = DataGridViewContentAlignment.MiddleRight }
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "colSale",
            HeaderText = "Giá áp dụng",
            DataPropertyName = "SalePrice",
            FillWeight = 11,
            DefaultCellStyle = new DataGridViewCellStyle { Format = "N0", Alignment = DataGridViewContentAlignment.MiddleRight }
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Đánh giá",
            DataPropertyName = "SteamReviewCount",
            FillWeight = 12,
            DefaultCellStyle = new DataGridViewCellStyle { Format = "N0", Alignment = DataGridViewContentAlignment.MiddleRight }
        });
        // (Bỏ cột Trạng thái cho người chơi — trang Tìm kiếm không cần thông tin kiểm duyệt.)
    }

    private async Task LoadGenresAsync()
    {
        await this.RunSafeAsync(async () =>
        {
            var all = await _searchService.SearchAsync("");
            var genres = all
                .SelectMany(g => (g.GenresText ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .ToList();

            // Entity Game không có ReleaseDate thật (T4b-2) — hàng Tìm kiếm không hiện ngày, không lấy CreatedAt.

            var selected = _cboGenre.SelectedItem as string;
            _cboGenre.Items.Clear();
            _cboGenre.Items.Add("Tất cả");
            foreach (var g in genres) _cboGenre.Items.Add(g);
            _cboGenre.SelectedItem = genres.Contains(selected ?? "", StringComparer.OrdinalIgnoreCase) ? selected : "Tất cả";

            _loaded = true;
            await ApplyFiltersAsync();
        });
    }

    private async Task ApplyFiltersAsync()
    {
        if (!_loaded || IsDisposed) return;

        await this.RunSafeAsync(async () =>
        {
            var genreText = _cboGenre.SelectedItem as string ?? "Tất cả";
            var sort = _cboSort.SelectedIndex switch
            {
                1 => "title",
                2 => "price_asc",
                3 => "price_desc",
                4 => "reviews",
                _ => ""
            };
            decimal? minPrice = _cboPrice.SelectedIndex switch { 2 => 200_000m, 3 => 500_000m, _ => null };
            decimal? maxPrice = _cboPrice.SelectedIndex switch { 1 => 200_000m, 2 => 500_000m, _ => null };

            var results = (await _searchService.SearchAsync(
                _txtSearch.Text.Trim(),
                string.Equals(genreText, "Tất cả", StringComparison.OrdinalIgnoreCase) ? null : genreText,
                sort,
                minPrice,
                maxPrice)).ToList();

            if (_chkSaleOnly.Checked)
                results = results.Where(g => g.SalePrice < g.Price).ToList();

            _results = results;
            _currentPage = 1;
            _grid.DataSource = new SortableBindingList<GameSearchDto>(_results);
            _lblCount.Text = $"{_results.Count} kết quả phù hợp";
            RenderRows();
            UpdatePagingUi();
            UpdateEmptyState();
        });
    }

    private GameSearchDto? GetSelectedGame()
    {
        // T9b Bước 2: ở chế độ Danh sách ảnh, hàng được chọn bằng cú bấm (GameClicked mở
        // chi tiết trực tiếp); nút Chi tiết/Mua phải vẫn mở đúng game của hàng đầu tiên
        // đang hiện khi chưa có dòng nào được chọn trong lưới ẩn. Bảng giữ nguyên hành vi cũ.
        if (_listMode)
        {
            return _results.FirstOrDefault();
        }
        if (_grid.SelectedRows.Count == 0) return null;
        var idCell = _grid.SelectedRows[0].Cells["colId"].Value;
        return idCell is int id ? _results.FirstOrDefault(g => g.Id == id) : null;
    }

    private bool TryOpenDetailPage(int gameId)
    {
        for (Control? c = this; c is not null; c = c.Parent)
        {
            if (c is Pipe_Hub.UI.Forms.Main.MainForm main)
            {
                main.OpenGameDetailPage(gameId);
                return true;
            }
        }
        return false;
    }

    private void OpenDetailById(int gameId)
    {
        if (!TryOpenDetailPage(gameId))
        {
            using var detail = ActivatorUtilities.CreateInstance<GameDetailForm>(_serviceProvider, gameId);
            detail.ShowDialog(this);
        }
    }

    private void OpenDetail()
    {
        var selected = GetSelectedGame();
        if (selected is null)
        {
            MessageBox.Show("Vui lòng chọn 1 game.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        OpenDetailById(selected.Id);
        _ = ApplyFiltersAsync();
    }

    private async Task AddSelectedToCartAsync()
    {
        var selected = GetSelectedGame();
        if (selected is null)
        {
            MessageBox.Show("Vui lòng chọn 1 game.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        await this.RunSafeAsync(async () =>
        {
            var game = await _gameService.GetByIdAsync(selected.Id);
            var cart = ActivatorUtilities.CreateInstance<CartForm>(_serviceProvider);
            await cart.AddGameAsync(game);
            cart.ShowDialog(this);
            cart.Dispose();
        });
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _debounce?.Dispose();
            _cache?.Dispose();
        }
        base.Dispose(disposing);
    }
}
