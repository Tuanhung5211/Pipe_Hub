using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Shared;

public partial class SupportForm
{
    private void InitializeComponents()
    {
        Text = _currentUser.IsAdmin ? "Hỗ trợ người dùng" : "Hỗ trợ";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(1080, 620);
        MinimumSize = new Size(840, 480);
        Font = FrostyTheme.UiFont;
        AutoScaleMode = AutoScaleMode.Dpi;

        BuildToolbar();
        var split = _split = new SplitContainer { Dock = DockStyle.Fill, SplitterWidth = 10 };
        BuildTicketList();
        BuildConversation();
        if (_currentUser.HasPlayerAccess) BuildSupportHome();
        this.RegisterShortcut(Keys.Control | Keys.F, () => { if (_search.Available) _search.Focus(); });
        this.RegisterShortcut(Keys.F5, async () => await LoadTicketsAsync());

        // T14 mục 1: chỉ giữ StatusStrip của MainForm.
        _statusStrip = new StatusStrip { Dock = DockStyle.Bottom, Visible = false };
        _lblCount = new ToolStripStatusLabel { Text = "0 ticket", Spring = true, TextAlign = ContentAlignment.MiddleLeft };
        _statusStrip.Items.Add(_lblCount);

        Controls.Add(split);
        Controls.Add(_toolStrip);
        Controls.Add(_statusStrip);

        FrostyTheme.ApplyAll(this);
        Load += (_, _) =>
        {
            WorkspaceStyle.Table(this, _currentUser.HasPlayerAccess ? "Trung tâm hỗ trợ" : Text, _toolStrip, _gridTickets,
                "yêu cầu", "Tìm tiêu đề, mã đơn, trạng thái", "Chưa có yêu cầu hỗ trợ phù hợp",
                _currentUser.HasPlayerAccess ? 1100 : WorkspaceStyle.AdminWidth);
            WorkspaceStyle.Grid(_gridMessages, "Chưa có phản hồi");
            _btnNew.BackColor = FrostyTheme.StoreTab;
            _back.BackColor = FrostyTheme.StoreWishlist;
            foreach (var grid in new[] { _gridTickets, _gridMessages })
            {
                grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
                grid.DefaultCellStyle.Padding = new Padding(6, 6, 6, 6);
                grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.DisplayedCellsExceptHeaders;
            }
            DarkScrollPanel.ApplyDarkScrollTheme(_txtDescription);
            DarkScrollPanel.ApplyDarkScrollTheme(_txtReply);
            DarkScrollPanel.ApplyDarkScrollTheme(_cboStatus);
            _lblTitle.ForeColor = FrostyTheme.Accent;
            _lblMeta.ForeColor = FrostyTheme.TextMuted;
            _details.Enabled = false;
            if (_currentUser.HasPlayerAccess)
            {
                _lblTitle.Font = FrostyTheme.StoreText(DeviceDpi).Price;
                _lblTitle.Height = Px(38);
                _lblMeta.Height = Px(36);
                _gridMessages.Columns[0].FillWeight = 19;
                _gridMessages.Columns[1].FillWeight = 22;
                _gridMessages.Columns[2].FillWeight = 59;
                _gridMessages.ScrollBars = ScrollBars.None;
                _details.ClientSizeChanged += (_, _) => FitConversation();
                return;
            }
            int min = Math.Min(FrostyTheme.StorePixels(410, DeviceDpi), split.Width / 3);
            split.SplitterDistance = split.Width * 54 / 100;
            split.Panel1MinSize = min;
            split.Panel2MinSize = min;
        };
    }

    private void BuildToolbar()
    {
        _toolStrip = new ActionToolStrip();
        _toolStrip.AddAsyncButton("Làm mới", LoadTicketsAsync);
        _toolStrip.AddSeparator();
        _btnNew = _toolStrip.AddButton("Tạo yêu cầu mới", () => ShowCreateDialog(4));
        _btnNew.Visible = !_currentUser.IsAdmin;

        _cboStatusFilter = new ToolStripComboBox { Width = 180, DropDownStyle = ComboBoxStyle.DropDownList, Visible = _currentUser.IsAdmin };
        _cboStatusFilter.Items.Add("Tất cả trạng thái");
        foreach (var st in Statuses) _cboStatusFilter.Items.Add(st.Label);
        _cboStatusFilter.SelectedIndex = 0;
        _cboStatusFilter.SelectedIndexChanged += (s, e) => ApplyFilter();

        _toolStrip.AddSeparator();
        _toolStrip.Items.Add(new ToolStripLabel("Trạng thái") { Visible = _currentUser.IsAdmin });
        _toolStrip.Items.Add(_cboStatusFilter);

        _search = new ToolStripTextBox { AccessibleName = "Tìm yêu cầu" };
        _search.TextChanged += (_, _) => ApplyFilter();
        _toolStrip.Items.Add(_search);
        _back = _toolStrip.AddButton("‹   Yêu cầu của tôi", ReturnToList);
        _back.Visible = false;
    }

    private void BuildTicketList()
    {
        _gridTickets = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            RowHeadersVisible = false
        };
        BuildTicketColumns();
        _gridTickets.SelectionChanged += (_, _) =>
        {
            if (!_rebinding && !_currentUser.HasPlayerAccess) _ = LoadSelectedDetailAsync();
        };
        _gridTickets.CellFormatting += FormatTicket;
        _split.Panel1.Controls.Add(_gridTickets);
    }

    private void BuildTicketColumns()
    {
        _gridTickets.Columns.Clear();
        _gridTickets.AutoGenerateColumns = false;
        _gridTickets.Columns.Add(new DataGridViewTextBoxColumn { Name = "colId", DataPropertyName = "Id", Visible = false });
        _gridTickets.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Tiêu đề", DataPropertyName = "Title", FillWeight = 30 });
        _gridTickets.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Danh mục", DataPropertyName = "Category", FillWeight = 18 });
        _gridTickets.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Trạng thái", DataPropertyName = "Status", FillWeight = 16 });
        _gridTickets.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Ưu tiên", DataPropertyName = "Priority", FillWeight = 12 });
        _gridTickets.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Ngày tạo",
            DataPropertyName = "CreatedAt",
            FillWeight = 18,
            DefaultCellStyle = new DataGridViewCellStyle { Format = "dd/MM/yyyy HH:mm" }
        });
    }

    private void BuildConversation()
    {
        var right = _details = new DarkScrollPanel { Dock = DockStyle.Fill, Padding = new Padding(12) };
        _lblTitle = new Label { Text = "Chọn yêu cầu để xem chi tiết", Dock = DockStyle.Top, Height = 30,
            Font = FrostyTheme.HeaderFont, AutoEllipsis = true, UseMnemonic = false };
        _lblMeta = new Label { Dock = DockStyle.Top, Height = 30, AutoEllipsis = true, UseMnemonic = false };
        _txtDescription = new TextBox
        {
            Dock = DockStyle.Top,
            Height = 68,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Text = ""
        };
        var lblMessages = new Label { Text = "Lịch sử trao đổi", Dock = DockStyle.Top, Height = 36,
            Font = FrostyTheme.HeaderFont, TextAlign = ContentAlignment.MiddleLeft };

        _gridMessages = new DataGridView
        {
            Dock = DockStyle.Top,
            Height = 145,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            RowHeadersVisible = false
        };
        _gridMessages.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Thời gian", FillWeight = 26 });
        _gridMessages.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Người gửi", FillWeight = 24 });
        _gridMessages.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Nội dung", FillWeight = 50 });

        var lblReply = new Label { Text = "Phản hồi", Dock = DockStyle.Top, Height = 36,
            Font = FrostyTheme.HeaderFont, TextAlign = ContentAlignment.MiddleLeft };
        _txtReply = new TextBox { Dock = DockStyle.Top, Height = 64, MaxLength = 2000, PlaceholderText = "Nhập phản hồi của bạn…", Multiline = true, ScrollBars = ScrollBars.Vertical };

        var replyButtons = _replyButtons = new TableLayoutPanel { Dock = DockStyle.Top, Height = 84, ColumnCount = 2, RowCount = 2 };
        replyButtons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        replyButtons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        replyButtons.RowStyles.Add(new RowStyle(SizeType.Percent, 40));
        replyButtons.RowStyles.Add(new RowStyle(SizeType.Percent, 60));
        var btnAttach = new FrostyButton { Text = "Đính kèm ảnh", Dock = DockStyle.Fill };
        btnAttach.Click += (_, _) => PickReplyAttachment();
        _lblAttach = new Label { Text = "Chưa có tệp đính kèm", Dock = DockStyle.Fill, AutoEllipsis = true,
            UseMnemonic = false, TextAlign = ContentAlignment.MiddleLeft };
        _lblAttach.Click += (_, _) => SetAttachment(null);
        var btnReply = _send = new FrostyButton(secondary: true) { Text = "Gửi phản hồi", Dock = DockStyle.Fill };
        btnReply.Click += async (_, _) => await SendReplyAsync();
        replyButtons.Controls.Add(_lblAttach, 0, 0);
        replyButtons.SetColumnSpan(_lblAttach, 2);
        replyButtons.Controls.Add(btnAttach, 0, 1);
        replyButtons.Controls.Add(btnReply, 1, 1);

        BuildAdminActions();
        right.Controls.Add(_adminPanel);
        right.Controls.Add(replyButtons);
        right.Controls.Add(_txtReply);
        right.Controls.Add(lblReply);
        right.Controls.Add(_gridMessages);
        right.Controls.Add(lblMessages);
        right.Controls.Add(_txtDescription);
        right.Controls.Add(_lblMeta);
        right.Controls.Add(_lblTitle);
        _split.Panel2.Controls.Add(right);
    }

    private void BuildAdminActions()
    {
        var actions = new TableLayoutPanel { Dock = DockStyle.Top, Height = 96, ColumnCount = 2, RowCount = 2,
            Padding = new Padding(0, 8, 0, 0), Visible = _currentUser.IsAdmin };
        _adminPanel = actions;
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        actions.RowStyles.Add(new RowStyle(SizeType.Percent, 46));
        actions.RowStyles.Add(new RowStyle(SizeType.Percent, 54));
        var lblStatus = new Label { Text = "Trạng thái yêu cầu", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        _cboStatus = new ComboBox { Anchor = AnchorStyles.Left | AnchorStyles.Right, DropDownStyle = ComboBoxStyle.DropDownList };
        foreach (var st in Statuses) _cboStatus.Items.Add(st.Label);
        var btnSetStatus = new FrostyButton { Text = "Đổi trạng thái", Dock = DockStyle.Fill };
        btnSetStatus.Click += async (_, _) => await SetStatusAsync();
        var btnRefund = new FrostyButton { Text = "Hoàn tiền nhanh", Dock = DockStyle.Fill };
        btnRefund.Click += async (_, _) => await QuickRefundAsync();
        actions.Controls.Add(lblStatus, 0, 0);
        actions.Controls.Add(_cboStatus, 1, 0);
        actions.Controls.Add(btnSetStatus, 0, 1);
        actions.Controls.Add(btnRefund, 1, 1);
    }
}
