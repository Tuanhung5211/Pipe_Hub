using Pipe_Hub.BLL.Common;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Helpers;
using Serilog;

namespace Pipe_Hub.UI.Controls;

/// <summary>
/// UserControl hiển thị + CRUD review cho 1 game.
/// Ctor rỗng cho Designer — gọi LoadAsync(service, gameId) để khởi tạo runtime.
/// </summary>
public class ReviewPanel : UserControl
{
    private IReviewService? _reviewService;
    private int _gameId;
    private bool _hasPurchased;
    private ReviewDto? _myReview;

    private bool _cards = true;
    private IReadOnlyList<ReviewDto> _reviews = [];
    private int _pageNumber;
    private int PageSize => _cards ? 4 : 12;
    private readonly List<Button> _sorting = [];
    private int _order = 1;
    private readonly Panel _recent = new BufferedPanel { Dock = DockStyle.Right, BackColor = FrostyTheme.Panel };
    private readonly Label _readMore = new() { Text = "Nhấp đúp để đọc đầy đủ", TextAlign = ContentAlignment.MiddleRight };
    private Button _previous = null!, _next = null!;
    internal event Action<IReadOnlyList<ReviewDto>>? ReviewsChanged;
    internal event Action? LayoutChanged;
    internal int ContentHeight => Px(154) + (_cards ? 0 : _grid.ColumnHeadersHeight)
        + Math.Max(_cards && _reviews.Count > PageSize ? PageSize : 1, _grid.RowCount) * _grid.RowTemplate.Height;

    private sealed class ReviewGrid : DataGridView
    {
        public ReviewGrid() => DoubleBuffered = true;
    }

    private int Px(int value) => FrostyTheme.StorePixels(value, DeviceDpi);
    private FrostyTheme.StoreFonts Fonts => FrostyTheme.StoreText(DeviceDpi);
    private Label _lblAverage = null!;
    private DataGridView _grid = null!;
    private Button _btnAddEdit = null!;
    private Button _btnDelete = null!;
    private Button _btnHelpful = null!;
    private Button _btnFunny = null!;
    private Label _lblStatus = null!;

    public ReviewPanel()
    {
        InitializeComponents();
    }

    public async Task LoadAsync(IReviewService reviewService, int gameId)
    {
        _reviewService = reviewService;
        _gameId = gameId;
        await RefreshAsync();
    }

    private void InitializeComponents()
    {
        Dock = DockStyle.Fill;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = FrostyTheme.Panel;
        _lblAverage = new Label
        {
            Text = "Chưa có đánh giá", Font = Fonts.Body, ForeColor = FrostyTheme.Text,
            BackColor = BackColor, Dock = DockStyle.Top, Height = Px(26)
        };

        var pnlButtons = new BufferedFlowLayoutPanel
        {
            Dock = DockStyle.Top, Height = Px(42), BackColor = BackColor, WrapContents = false
        };
        Button ActionButton(string text, int width, EventHandler handler)
        {
            var button = new FrostyButton
            {
                Text = text, Font = Fonts.Nav, Size = new Size(Px(width), Px(31)),
                Margin = new Padding(0, 0, Px(6), 0), ForeColor = FrostyTheme.Accent
            };
            button.Click += handler;
            pnlButtons.Controls.Add(button);
            return button;
        }
        _btnAddEdit = ActionButton("Thêm đánh giá", 146, BtnAddEdit_Click);
        _btnDelete = ActionButton("Xóa", 70, BtnDelete_Click);
        _btnDelete.Visible = false;
        _btnHelpful = ActionButton("Hữu ích", 96, BtnHelpful_Click);
        _btnFunny = ActionButton("Vui cười", 96, BtnFunny_Click);
        ActionButton("Dạng bảng", 112, (sender, _) =>
        {
            int first = _pageNumber * PageSize;
            _cards = !_cards;
            _pageNumber = first / PageSize;
            ((Button)sender!).Text = _cards ? "Dạng bảng" : "Dạng thẻ";
            ShowPage();
        });
        var filters = new BufferedFlowLayoutPanel
        {
            Dock = DockStyle.Top, BackColor = FrostyTheme.SearchToolbar, Height = Px(38),
            WrapContents = false, Padding = new Padding(Px(4), Px(3), 0, 0)
        };
        foreach (string title in new[] { "Mới nhất", "Hữu ích nhất", "Vui nhất" })
        {
            var sort = new Button
            {
                Text = title, FlatStyle = FlatStyle.Flat, Size = new Size(Px(122), Px(32)),
                ForeColor = FrostyTheme.Text, Font = Fonts.Nav, Cursor = Cursors.Hand,
                Margin = Padding.Empty, BackColor = FrostyTheme.SearchToolbar
            };
            sort.FlatAppearance.BorderSize = 0;
            sort.FlatAppearance.MouseOverBackColor = FrostyTheme.StoreWishlist;
            sort.Click += (_, _) =>
            {
                _pageNumber = 0;
                _order = _sorting.IndexOf(sort);
                ShowPage();
            };
            filters.Controls.Add(sort);
            _sorting.Add(sort);
        }
        _readMore.Font = Fonts.Caption;
        _readMore.ForeColor = FrostyTheme.TextMuted;
        _readMore.Size = new Size(Px(207), Px(32));
        _readMore.Margin = Padding.Empty;
        filters.Controls.Add(_readMore);

        _grid = new ReviewGrid
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeColumns = false,
            AllowUserToResizeRows = false,
            ReadOnly = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            RowHeadersVisible = false,
            BackgroundColor = FrostyTheme.Panel,
            BorderStyle = BorderStyle.None
        };

        // Custom cell format cho rating → hiển thị sao (đăng ký 1 lần duy nhất)
        _grid.CellFormatting += (s, e) =>
        {
            if (e.ColumnIndex >= 0 && _grid.Columns[e.ColumnIndex].Name == "colRating" && e.Value is int rating)
            {
                e.Value = new string('★', rating) + new string('☆', 5 - rating);
                e.FormattingApplied = true;
            }
        };

        _lblStatus = new Label
        {
            Text = "Đang tải...",
            Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = FrostyTheme.TextMuted, Font = Fonts.Caption
        };

        var pager = new BufferedPanel { Dock = DockStyle.Bottom, Height = Px(36), BackColor = FrostyTheme.PanelSoft };
        _previous = new FrostyButton { Dock = DockStyle.Left, Text = "‹  Trang trước", Width = Px(138), Font = Fonts.Body };
        _next = new FrostyButton { Dock = DockStyle.Right, Text = "Trang sau  ›", Width = Px(138), Font = Fonts.Body };
        _previous.Click += (_, _) => { --_pageNumber; ShowPage(); };
        _next.Click += (_, _) => { ++_pageNumber; ShowPage(); };
        pager.Controls.AddRange([_lblStatus, _previous, _next]);
        _grid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0 && _grid.Rows[e.RowIndex].DataBoundItem is ReviewDto review)
                ReadReview(review);
        };
        _grid.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter || _grid.CurrentRow?.DataBoundItem is not ReviewDto review) return;
            e.SuppressKeyPress = true;
            ReadReview(review);
        };
        Controls.Add(_grid);
        Controls.Add(_recent);
        Controls.Add(pager);
        Controls.Add(filters);
        SizeChanged += (_, _) => LayoutRecent();
        Controls.Add(pnlButtons);
        Controls.Add(_lblAverage);
        FrostyTheme.ApplyAll(_grid);
        DarkScrollPanel.ApplyDarkScrollTheme(_grid);
        _grid.BorderStyle = BorderStyle.None;
        _grid.BackgroundColor = FrostyTheme.Panel;
        _grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
        _grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        _grid.GridColor = FrostyTheme.StoreEdge;
        _grid.ScrollBars = ScrollBars.None;
        _grid.RowPrePaint += PaintReview;
        BuildColumns();
        ShowPage();
    }

    private void ReadReview(ReviewDto review)
    {
        using var dialog = new Form
        {
            Text = $"{review.Username}   ·   {review.CreatedAt:dd/MM/yyyy}",
            ClientSize = new Size(Px(680), Px(400)), Padding = new Padding(Px(16)),
            StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false,
            MinimizeBox = false, BackColor = FrostyTheme.Panel
        };
        var content = new TextBox
        {
            Dock = DockStyle.Fill, Text = (review.Content ?? "").ReplaceLineEndings(),
            Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
            BackColor = FrostyTheme.PanelSoft, ForeColor = FrostyTheme.Text, Font = Fonts.Body,
            BorderStyle = BorderStyle.None
        };
        DarkScrollPanel.ApplyDarkScrollTheme(content);
        var close = new FrostyButton { Dock = DockStyle.Bottom, Text = "Đóng", Height = Px(36), DialogResult = DialogResult.OK };
        dialog.Controls.AddRange([content, close]);
        dialog.CancelButton = close;
        FrostyTheme.Apply(dialog);
        dialog.Shown += (_, _) => content.Select(0, 0);
        dialog.ShowDialog(this);
    }

    private void LayoutRecent()
    {
        _recent.Width = Width * 28 / 100;
        _recent.Visible = _cards && Width >= Px(940) && _reviews.Count > PageSize;
    }

    private void BuildRecent()
    {
        _recent.SuspendLayout();
        while (_recent.Controls.Count > 0) _recent.Controls[0].Dispose();
        var shown = _grid.Rows.Cast<DataGridViewRow>().Select(row => (ReviewDto)row.DataBoundItem!).ToHashSet();
        var recent = _reviews.Where(r => !shown.Contains(r)).OrderByDescending(r => r.CreatedAt).Take(4);
        foreach (var review in recent.Reverse())
        {
            var card = new BufferedPanel
            {
                Dock = DockStyle.Top, Height = Px(154), Padding = new Padding(Px(14), 0, 0, Px(14)),
                BackColor = FrostyTheme.Panel
            };
            var title = new Label
            {
                Text = $"{review.Username}   ·   {review.CreatedAt:dd/MM/yyyy}",
                ForeColor = (review.IsRecommended ?? review.Rating >= 4) ? FrostyTheme.Accent : FrostyTheme.ReviewNegative,
                Dock = DockStyle.Top, Height = Px(32), Font = Fonts.Nav, TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(Px(10), 0, 0, 0), BackColor = FrostyTheme.ReviewCard,
                UseMnemonic = false, AutoEllipsis = true, Cursor = Cursors.Hand
            };
            var body = new Label
            {
                Text = PreviewText(review), Dock = DockStyle.Fill, BackColor = FrostyTheme.PanelSoft,
                Font = Fonts.Body, Padding = new Padding(Px(10)), ForeColor = FrostyTheme.Text,
                AutoEllipsis = true, UseMnemonic = false, Cursor = Cursors.Hand
            };
            title.Click += (_, _) => ReadReview(review);
            body.Click += (_, _) => ReadReview(review);
            card.Controls.AddRange([body, title]);
            _recent.Controls.Add(card);
        }
        _recent.Controls.Add(new Label
        {
            Text = "MỚI ĐĂNG", Dock = DockStyle.Top, Height = Px(34), ForeColor = FrostyTheme.StoreWhite,
            Font = Fonts.Nav, Padding = new Padding(Px(14), Px(6), 0, 0)
        });
        _recent.ResumeLayout(true);
        LayoutRecent();
    }

    private static string PreviewText(ReviewDto review) =>
        string.Join(" ", (review.Content ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private void ApplyView()
    {
        _grid.ColumnHeadersVisible = !_cards;
        _grid.RowTemplate.Height = Px(_cards ? 168 : 34);
        foreach (DataGridViewRow row in _grid.Rows) row.Height = _grid.RowTemplate.Height;
        _grid.Invalidate();
        LayoutChanged?.Invoke();
    }

    private void PaintReview(object? sender, DataGridViewRowPrePaintEventArgs e)
    {
        if (!_cards || _grid.Rows[e.RowIndex].DataBoundItem is not ReviewDto review) return;
        e.Handled = true;
        var g = e.Graphics;
        var row = e.RowBounds;
        var fonts = Fonts;
        int pad = Px(12);
        bool positive = review.IsRecommended ?? review.Rating >= 4;
        var accent = positive ? FrostyTheme.Accent : FrostyTheme.ReviewNegative;
        const TextFormatFlags line = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding |
            TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
        using var gap = new SolidBrush(FrostyTheme.Panel);
        using var card = new SolidBrush(_grid.Rows[e.RowIndex].Selected ? FrostyTheme.ReviewSelected : FrostyTheme.PanelSoft);
        using var stripe = new SolidBrush(FrostyTheme.ReviewCard);
        using var badge = new SolidBrush(FrostyTheme.StoreWishlist);
        g.FillRectangle(gap, row);
        row.Height -= Px(10);
        g.FillRectangle(card, row);
        row.Inflate(-pad, -pad);
        int userW = Math.Min(Px(238), row.Width / 4);
        var avatar = new Rectangle(row.X, row.Y, Px(36), Px(36));
        g.FillRectangle(badge, avatar);
        var name = string.IsNullOrWhiteSpace(review.Username) ? "Người chơi" : review.Username;
        TextRenderer.DrawText(g, System.Globalization.StringInfo.GetNextTextElement(name), fonts.Price, avatar,
            FrostyTheme.StoreWhite, line | TextFormatFlags.HorizontalCenter);
        var username = new Rectangle(avatar.Right + Px(8), row.Y, userW - avatar.Width - pad, Px(20));
        TextRenderer.DrawText(g, name, fonts.Nav, username, FrostyTheme.Text, line);
        username.Offset(0, Px(20));
        TextRenderer.DrawText(g, new string('★', Math.Clamp(review.Rating, 0, 5)), fonts.Caption, username, accent, line);
        int x = row.Left + userW, w = row.Width - userW;
        var heading = new Rectangle(x, row.Top, w, Px(32));
        g.FillRectangle(stripe, heading);
        heading.Inflate(-Px(8), 0);
        TextRenderer.DrawText(g, positive ? "▲   Khuyên dùng" : "▼   Không khuyên dùng", fonts.Section,
            heading, accent, line);
        TextRenderer.DrawText(g, review.CreatedAt.ToString("dd/MM/yyyy HH:mm"), fonts.Caption, heading,
            FrostyTheme.TextMuted, line | TextFormatFlags.Right);
        int footer = row.Bottom - Px(22);
        var body = new Rectangle(x, heading.Bottom + Px(6), w, footer - heading.Bottom - Px(10));
        body.Height -= body.Height % fonts.Body.Height;
        TextRenderer.DrawText(g, PreviewText(review), fonts.Body, body, FrostyTheme.Text,
            TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        using var rule = new Pen(FrostyTheme.StoreDivider);
        g.DrawLine(rule, x, footer, row.Right, footer);
        TextRenderer.DrawText(g, $"{review.HelpfulCount:N0} người thấy hữu ích     ·     {review.FunnyCount:N0} lượt vui cười",
            fonts.Caption, new Rectangle(x, footer, w, Px(22)), FrostyTheme.TextMuted, line);
    }

    public async Task RefreshAsync()
    {
        if (_reviewService is null) return;

        try
        {
            var reviews = await _reviewService.GetByGameAsync(_gameId);
            var avg = await _reviewService.GetAverageRatingAsync(_gameId);
            _myReview = await _reviewService.GetMyReviewForGameAsync(_gameId);

            if (IsDisposed) return;
            _reviews = reviews;
            ShowPage();
            ReviewsChanged?.Invoke(reviews);

            if (reviews.Count == 0)
                _lblAverage.Text = "Chưa có đánh giá";
            else
            {
                var positive = reviews.Count(r => r.IsRecommended ?? r.Rating >= 4);
                var pct = positive * 100 / reviews.Count;
                _lblAverage.Text = $"★ {avg:F1}/5 · {pct}% tích cực ({reviews.Count} đánh giá)";
            }

            UpdateButtons();

        }
        catch (AppException ex)
        {
            if (!IsDisposed) MessageBox.Show(ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            if (IsDisposed) return;
            Log.Error(ex, "ReviewPanel.RefreshAsync error");
            MessageBox.Show("Không thể tải đánh giá.", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ShowPage()
    {
        int pages = Math.Max(1, (_reviews.Count + PageSize - 1) / PageSize);
        _pageNumber = Math.Clamp(_pageNumber, 0, pages - 1);
        for (int i = 0; i < _sorting.Count; i++)
        {
            _sorting[i].BackColor = _order == i ? FrostyTheme.StoreWishlist : FrostyTheme.SearchToolbar;
            _sorting[i].ForeColor = _order == i ? FrostyTheme.Accent : FrostyTheme.Text;
        }
        var sorted = _order switch
        {
            1 => _reviews.OrderByDescending(review => review.HelpfulCount),
            2 => _reviews.OrderByDescending(review => review.FunnyCount),
            _ => _reviews.OrderByDescending(review => review.CreatedAt)
        };
        _grid.DataSource = sorted.ThenByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
            .Skip(_pageNumber * PageSize).Take(PageSize).ToList();
        BuildRecent();
        _previous.Enabled = _pageNumber > 0;
        _next.Enabled = _pageNumber + 1 < pages;
        _lblStatus.Text = $"{_reviews.Count:N0} đánh giá  ·  Trang {_pageNumber + 1}/{pages}";
        ApplyView();
    }

    private void BuildColumns()
    {
        _grid.DataSource = null;
        _grid.Columns.Clear();
        _grid.AutoGenerateColumns = false;

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "colId",
            HeaderText = "Id",
            DataPropertyName = "Id",
            Visible = false
        });

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Người đánh giá",
            DataPropertyName = "Username",
            FillWeight = 18
        });

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "colRating",
            HeaderText = "Sao",
            DataPropertyName = "Rating",
            FillWeight = 9,
            DefaultCellStyle = new DataGridViewCellStyle
            {
                Alignment = DataGridViewContentAlignment.MiddleCenter
            },
            CellTemplate = new DataGridViewTextBoxCell()
        });

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Nội dung",
            DataPropertyName = "Content",
            FillWeight = 38
        });

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Hữu ích",
            DataPropertyName = "HelpfulCount",
            FillWeight = 9,
            DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter }
        });

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Vui cười",
            DataPropertyName = "FunnyCount",
            FillWeight = 9,
            DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter }
        });

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Ngày",
            DataPropertyName = "CreatedAt",
            FillWeight = 20,
            DefaultCellStyle = new DataGridViewCellStyle { Format = "dd/MM/yyyy HH:mm" }
        });


    }

    private void UpdateButtons()
    {
        if (!_hasPurchased)
        {
            _btnAddEdit.Enabled = false;
            _btnAddEdit.Text = "Cần mua game";
            _btnDelete.Visible = false;
            return;
        }

        _btnAddEdit.Enabled = true;

        if (_myReview is null)
        {
            _btnAddEdit.Text = "Thêm đánh giá";
            _btnDelete.Visible = false;
        }
        else
        {
            _btnAddEdit.Text = "Sửa đánh giá";
            _btnDelete.Visible = true;
        }
    }

    public void SetPurchased(bool purchased)
    {
        _hasPurchased = purchased;
        UpdateButtons();
    }

    private async void BtnAddEdit_Click(object? sender, EventArgs e)
    {
        if (_reviewService is null) return;

        using var dialog = BuildReviewDialog();
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        // Chỉ 2 lựa chọn như web: Tích cực (5) hoặc Không tích cực (1).
        var rating = (dialog.Controls["rbPositive"] as RadioButton)?.Checked == true ? 5 : 1;
        var content = (string)dialog.Controls["txtContent"]!.Tag!;

        try
        {
            Result<ReviewDto> result;

            if (_myReview is null)
            {
                result = await _reviewService.CreateAsync(_gameId, rating, content);
            }
            else
            {
                result = await _reviewService.UpdateAsync(_myReview.Id, rating, content);
            }

            if (!result.IsSuccess)
            {
                MessageBox.Show(result.ErrorMessage ?? "Không thể lưu đánh giá.",
                    "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            MessageBox.Show("Lưu đánh giá thành công!", "Thành công",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            await RefreshAsync();
        }
        catch (AppException ex)
        {
            MessageBox.Show(ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private async void BtnHelpful_Click(object? sender, EventArgs e) => await VoteSelectedAsync("helpful");

    private async void BtnFunny_Click(object? sender, EventArgs e) => await VoteSelectedAsync("funny");

    private async Task VoteSelectedAsync(string voteType)
    {
        if (_reviewService is null) return;

        var reviewId = GetSelectedReviewId();
        if (reviewId is null)
        {
            MessageBox.Show("Vui lòng chọn 1 đánh giá để bình chọn.", "Đánh giá",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        try
        {
            var result = await _reviewService.VoteAsync(reviewId.Value, voteType);
            if (!result.IsSuccess)
            {
                MessageBox.Show(result.ErrorMessage ?? "Không bình chọn được.",
                    "Đánh giá", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            await RefreshAsync();
        }
        catch (AppException ex)
        {
            MessageBox.Show(ex.Message, "Đánh giá", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "ReviewPanel.VoteAsync error");
            MessageBox.Show("Không thể bình chọn. Vui lòng thử lại.", "Lỗi",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private int? GetSelectedReviewId()
    {
        if (_grid.SelectedRows.Count == 0) return null;
        var cell = _grid.SelectedRows[0].Cells["colId"].Value;
        return cell is int id ? id : null;
    }

    private async void BtnDelete_Click(object? sender, EventArgs e)
    {
        if (_reviewService is null || _myReview is null) return;

        var confirm = MessageBox.Show(
            "Bạn có chắc muốn xóa đánh giá này?",
            "Xác nhận xóa", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (confirm != DialogResult.Yes) return;

        try
        {
            var result = await _reviewService.SoftDeleteAsync(_myReview.Id);
            if (!result.IsSuccess)
            {
                MessageBox.Show(result.ErrorMessage ?? "Không thể xóa.",
                    "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            MessageBox.Show("Đã xóa đánh giá.", "Thành công",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            await RefreshAsync();
        }
        catch (AppException ex)
        {
            MessageBox.Show(ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private Form BuildReviewDialog()
    {
        var dialog = new Form
        {
            Text = _myReview is null ? "Thêm đánh giá" : "Sửa đánh giá",
            ClientSize = new Size(400, 280),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false, MinimizeBox = false,
            Font = new Font("Segoe UI", 9F)
        };

        var lblRating = new Label
        {
            Text = "Đánh giá của bạn:",
            Location = new Point(20, 20),
            Size = new Size(150, 25)
        };

        var rbPositive = new RadioButton
        {
            Name = "rbPositive",
            Text = "👍 Tích cực",
            Location = new Point(180, 18),
            Width = 170,
            Checked = _myReview is null || _myReview.Rating >= 4
        };

        var rbNegative = new RadioButton
        {
            Name = "rbNegative",
            Text = "👎 Không tích cực",
            Location = new Point(180, 46),
            Width = 170,
            Checked = _myReview is not null && _myReview.Rating < 4
        };

        var lblContent = new Label
        {
            Text = "Nội dung:",
            Location = new Point(20, 80),
            Size = new Size(150, 25)
        };

        var txtContent = new TextBox
        {
            Name = "txtContent",
            Location = new Point(20, 105),
            Size = new Size(340, 100),
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            MaxLength = 2000,
            Text = _myReview?.Content ?? string.Empty,
            Tag = _myReview?.Content ?? string.Empty
        };
        txtContent.TextChanged += (s, e) => txtContent.Tag = txtContent.Text;

        var btnOk = new Button
        {
            Text = "Lưu",
            Location = new Point(200, 215),
            Size = new Size(80, 30),
            DialogResult = DialogResult.OK
        };

        var btnCancel = new Button
        {
            Text = "Hủy",
            Location = new Point(290, 215),
            Size = new Size(70, 30),
            DialogResult = DialogResult.Cancel
        };

        dialog.Controls.AddRange(new Control[] {
            lblRating, rbPositive, rbNegative, lblContent, txtContent, btnOk, btnCancel
        });
        dialog.AcceptButton = btnOk;
        dialog.CancelButton = btnCancel;

        FrostyTheme.ApplyAll(dialog);
        return dialog;
    }
}
