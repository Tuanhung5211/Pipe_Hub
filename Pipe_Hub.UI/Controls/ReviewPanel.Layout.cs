using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Controls;

public partial class ReviewPanel
{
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
