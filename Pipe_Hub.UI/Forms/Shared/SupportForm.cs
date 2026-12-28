using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.BLL.Security;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Shared;

/// <summary>
/// Trung tâm hỗ trợ (tương đương trang Support của web): danh sách ticket,
/// chi tiết + timeline trao đổi, tạo ticket, phản hồi kèm đính kèm,
/// admin đổi trạng thái và hoàn tiền nhanh. Logic nằm ở ISupportService (BLL).
/// </summary>
public partial class SupportForm : Form
{
    private readonly ISupportService _supportService;
    private readonly CurrentUserContext _currentUser;

    private ToolStrip _toolStrip = null!;
    private ToolStripButton _btnNew = null!;
    private ToolStripComboBox _cboStatusFilter = null!;
    private DataGridView _gridTickets = null!;
    private Label _lblTitle = null!;
    private Label _lblMeta = null!;
    private TextBox _txtDescription = null!;
    private DataGridView _gridMessages = null!;
    private TextBox _txtReply = null!;
    private Label _lblAttach = null!;
    private Panel _adminPanel = null!;
    private ComboBox _cboStatus = null!;
    private StatusStrip _statusStrip = null!;
    private ToolStripStatusLabel _lblCount = null!;

    private SupportTicketDto? _current;
    private int? _sendingTicketId;
    private string? _pendingAttachment;
    private List<SupportTicketDto> _tickets = new();

    private static readonly (string Value, string Label)[] Categories =
    {
        ("PaymentIssue", "Vấn đề thanh toán"),
        ("AccountIssue", "Vấn đề tài khoản"),
        ("GameTechnical", "Lỗi kỹ thuật game"),
        ("RefundRequest", "Yêu cầu hoàn tiền"),
        ("Other", "Khác")
    };

    private static readonly (string Value, string Label)[] Statuses =
    {
        ("Open", "Mới tiếp nhận"),
        ("InProgress", "Đang xử lý"),
        ("Waiting", "Chờ phản hồi"),
        ("Resolved", "Đã giải quyết"),
        ("Closed", "Đã đóng")
    };

    public SupportForm(ISupportService supportService, CurrentUserContext currentUser)
    {
        _supportService = supportService;
        _currentUser = currentUser;
        InitializeComponents();
        Load += async (s, e) => await LoadTicketsAsync();
    }

    private void InitializeComponents()
    {
        Text = _currentUser.IsAdmin ? "Hỗ trợ người dùng" : "Hỗ trợ";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(1080, 620);
        MinimumSize = new Size(840, 480);
        Font = FrostyTheme.UiFont;
        AutoScaleMode = AutoScaleMode.Dpi;

        _toolStrip = new ToolStrip { Dock = DockStyle.Top, GripStyle = ToolStripGripStyle.Hidden, Padding = new Padding(4) };
        var btnRefresh = new ToolStripButton("Làm mới");
        btnRefresh.Click += async (s, e) => await LoadTicketsAsync();
        _btnNew = new ToolStripButton("Tạo yêu cầu mới");
        _btnNew.Click += (s, e) => ShowCreateDialog(4);
        _btnNew.Visible = !_currentUser.IsAdmin;

        _cboStatusFilter = new ToolStripComboBox { Width = 180, DropDownStyle = ComboBoxStyle.DropDownList, Visible = _currentUser.IsAdmin };
        _cboStatusFilter.Items.Add("Tất cả trạng thái");
        foreach (var st in Statuses) _cboStatusFilter.Items.Add(st.Label);
        _cboStatusFilter.SelectedIndex = 0;
        _cboStatusFilter.SelectedIndexChanged += (s, e) => ApplyFilter();

        _toolStrip.Items.Add(btnRefresh);
        _toolStrip.Items.Add(new ToolStripSeparator());
        _toolStrip.Items.Add(_btnNew);
        _toolStrip.Items.Add(new ToolStripSeparator());
        _toolStrip.Items.Add(new ToolStripLabel("Trạng thái") { Visible = _currentUser.IsAdmin });
        _toolStrip.Items.Add(_cboStatusFilter);

        var split = _split = new SplitContainer { Dock = DockStyle.Fill, SplitterWidth = 10 };
        _search = new ToolStripTextBox { AccessibleName = "Tìm yêu cầu" };
        _search.TextChanged += (_, _) => ApplyFilter();
        _toolStrip.Items.Add(_search);
        _back = new ToolStripButton("‹   Yêu cầu của tôi");
        _back.Click += (_, _) => ReturnToList();
        _back.Visible = false;
        _toolStrip.Items.Add(_back);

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
        split.Panel1.Controls.Add(_gridTickets);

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

        right.Controls.Add(_adminPanel);
        right.Controls.Add(replyButtons);
        right.Controls.Add(_txtReply);
        right.Controls.Add(lblReply);
        right.Controls.Add(_gridMessages);
        right.Controls.Add(lblMessages);
        right.Controls.Add(_txtDescription);
        right.Controls.Add(_lblMeta);
        right.Controls.Add(_lblTitle);
        split.Panel2.Controls.Add(right);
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

    private async Task LoadTicketsAsync()
    {
        int version = ++_listVersion;
        await this.RunSafeAsync(async () =>
        {
            var tickets = _currentUser.IsAdmin
                ? await _supportService.GetAllAsync()
                : await _supportService.GetMineAsync();
            if (IsDisposed || Disposing || version != _listVersion) return;
            _tickets = tickets.ToList();
            ApplyFilter();
        });
    }

    private void ApplyFilter()
    {
        if (_gridTickets == null || IsDisposed) return;
        int? selectedId = GetSelectedTicket()?.Id;
        IEnumerable<SupportTicketDto> query = _tickets;
        if (_currentUser.IsAdmin && _cboStatusFilter.SelectedIndex > 0)
        {
            var value = Statuses[_cboStatusFilter.SelectedIndex - 1].Value;
            query = query.Where(t => string.Equals(t.Status, value, StringComparison.OrdinalIgnoreCase));
        }
        var keyword = StoreSearch.Normalize(_search.Text);
        if (keyword.Length != 0)
            query = query.Where(t => StoreSearch.Normalize($"{t.Title} {t.OrderCode} {CategoryLabel(t.Category)} {StatusLabel(t.Status)} {t.UserName}").Contains(keyword));
        var list = query.ToList();
        _rebinding = true;
        try
        {
            _gridTickets.DataSource = new SortableBindingList<SupportTicketDto>(list);
            var row = _gridTickets.Rows.Cast<DataGridViewRow>()
                .FirstOrDefault(r => r.DataBoundItem is SupportTicketDto t && t.Id == selectedId);
            if (row != null) _gridTickets.CurrentCell = row.Cells[1];
            _lblCount.Text = $"{list.Count} yêu cầu";
        }
        finally { _rebinding = false; }
        if (_currentUser.HasPlayerAccess && !_split.Panel1Collapsed) return;
        if (_currentUser.HasPlayerAccess && !list.Any(t => t.Id == selectedId)) ReturnToList();
        else _ = LoadSelectedDetailAsync();
    }

    private SupportTicketDto? GetSelectedTicket()
    {
        if (_gridTickets.SelectedRows.Count == 0) return null;
        var idCell = _gridTickets.SelectedRows[0].Cells["colId"].Value;
        return idCell is int id ? _tickets.FirstOrDefault(t => t.Id == id) : null;
    }

    private async Task LoadSelectedDetailAsync()
    {
        var selected = GetSelectedTicket();
        SaveDraft();
        ++_detailVersion;
        _details.Enabled = false;
        _current = null;
        _lblTitle.Text = selected == null ? "Chọn yêu cầu để xem chi tiết" : "Đang tải yêu cầu…";
        _lblMeta.Text = _txtDescription.Text = _txtReply.Text = "";
        _gridMessages.Rows.Clear();
        SetAttachment(null);
        if (selected != null) await LoadDetailAsync(selected.Id);
    }

    private async Task LoadDetailAsync(int ticketId)
    {
        int version = _detailVersion;
        await this.RunSafeAsync(async () =>
        {
            var result = await _supportService.GetAsync(ticketId);
            if (IsDisposed || Disposing || version != _detailVersion || GetSelectedTicket()?.Id != ticketId) return;
            if (!result.IsSuccess || result.Data is null)
            {
                MessageBox.Show(result.ErrorMessage ?? "Không mở được yêu cầu này.",
                    "Hỗ trợ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _current = result.Data;
            _details.Enabled = true;
            bool canReply = _current.Status != "Closed" && _sendingTicketId != ticketId;
            _txtReply.Enabled = _replyButtons.Enabled = canReply;
            _txtReply.PlaceholderText = _current.Status == "Closed" ? "Yêu cầu này đã đóng." : "Nhập phản hồi của bạn…";
            if (_drafts.TryGetValue(ticketId, out var draft))
            {
                _txtReply.Text = draft.Text;
                SetAttachment(draft.File);
            }
            _lblTitle.Text = _current.Title;
            _lblMeta.Text =
                $"{CategoryLabel(_current.Category)} · {StatusLabel(_current.Status)} · Ưu tiên {PriorityLabel(_current.Priority)}" +
                $" · Người gửi: {_current.UserName}" +
                (string.IsNullOrWhiteSpace(_current.OrderCode) ? "" : $" · Mã đơn: {_current.OrderCode}");
            _txtDescription.Text = _current.Description + (string.IsNullOrEmpty(_current.AttachmentUrl)
                ? "" : $"\r\nẢnh đính kèm · {Path.GetFileName(_current.AttachmentUrl)}");

            _cboStatus.SelectedIndex = Math.Max(0, Array.FindIndex(Statuses, s => s.Value == _current.Status));

            _gridMessages.Rows.Clear();
            foreach (var m in _current.Messages)
            {
                var attach = string.IsNullOrWhiteSpace(m.AttachmentUrl) ? "" : $" [Đính kèm: {Path.GetFileName(m.AttachmentUrl)}]";
                _gridMessages.Rows.Add(
                    m.CreatedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm"),
                    $"{m.SenderName} ({RoleLabel(m.SenderRole)})",
                    m.Content + attach);
            }
            FitConversation();
        });
    }

    private async Task SendReplyAsync()
    {
        if (_current is null)
        {
            MessageBox.Show("Vui lòng chọn yêu cầu trước khi phản hồi.", "Hỗ trợ",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var ticketId = _current.Id;
        if (_sendingTicketId != null || !_send.Enabled || _current.Status == "Closed") return;
        var content = _txtReply.Text.Trim();
        if (string.IsNullOrWhiteSpace(content) && string.IsNullOrWhiteSpace(_pendingAttachment))
        {
            MessageBox.Show("Vui lòng nhập nội dung phản hồi.", "Hỗ trợ",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _sendingTicketId = ticketId;
        _send.Enabled = _txtReply.Enabled = _replyButtons.Enabled = false;
        try
        {
            await this.RunSafeAsync(async () =>
            {
                var result = await _supportService.ReplyAsync(ticketId, content, _pendingAttachment, _currentUser.IsAdmin);
                if (IsDisposed) return;
                if (!result.IsSuccess)
                {
                    MessageBox.Show(result.ErrorMessage ?? "Không gửi được phản hồi.",
                        "Hỗ trợ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                _drafts.Remove(ticketId);
                if (_current?.Id == ticketId)
                {
                    _txtReply.Clear();
                    SetAttachment(null);
                }
                await LoadTicketsAsync();
            });
        }
        finally
        {
            if (!IsDisposed)
            {
                _sendingTicketId = null;
                _send.Enabled = true;
                if (_current?.Id == ticketId && _current.Status != "Closed")
                    _txtReply.Enabled = _replyButtons.Enabled = true;
            }
        }
    }

    private async Task SetStatusAsync()
    {
        if (_current is null || _cboStatus.SelectedIndex < 0) return;
        var status = Statuses[_cboStatus.SelectedIndex].Value;

        await this.RunSafeAsync(async () =>
        {
            var result = await _supportService.SetStatusAsync(_current.Id, status);
            if (!result.IsSuccess)
            {
                MessageBox.Show(result.ErrorMessage ?? "Không đổi được trạng thái.",
                    "Hỗ trợ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            MessageBox.Show("Đã cập nhật trạng thái ticket.", "Hỗ trợ",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            if (!IsDisposed) await LoadTicketsAsync();
        });
    }

    private async Task QuickRefundAsync()
    {
        if (_current is null) return;

        var confirm = MessageBox.Show(
            $"Hoàn tiền cho ticket \"{_current.Title}\"?\nGame sẽ bị thu hồi và tiền được cộng lại vào ví của người dùng.",
            "Hoàn tiền nhanh", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (confirm != DialogResult.Yes) return;

        await this.RunSafeAsync(async () =>
        {
            var result = await _supportService.QuickRefundAsync(_current.Id);
            MessageBox.Show(
                result.IsSuccess ? "Đã xử lý hoàn tiền cho ticket này." : result.ErrorMessage ?? "Không hoàn tiền được.",
                "Hỗ trợ", MessageBoxButtons.OK,
                result.IsSuccess ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            if (!IsDisposed) await LoadTicketsAsync();
        });
    }

    private void PickReplyAttachment()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Chọn ảnh đính kèm (JPG/PNG/WebP, tối đa 5MB)",
            Filter = "Ảnh (JPG/PNG/WebP)|*.jpg;*.jpeg;*.png;*.webp|Tất cả tệp|*.*"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        if (!TryValidateAttachment(dialog.FileName, out var error))
        {
            MessageBox.Show(error, "Đính kèm", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        SetAttachment(dialog.FileName);
    }

    private static bool TryValidateAttachment(string path, out string error)
    {
        error = string.Empty;
        var ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext is not ("jpg" or "jpeg" or "png" or "webp"))
        {
            error = "Chỉ chấp nhận ảnh JPG, PNG hoặc WebP.";
            return false;
        }

        var info = new FileInfo(path);
        if (!info.Exists || info.Length > 5 * 1024 * 1024)
        {
            error = "Tệp đính kèm phải tồn tại và không vượt quá 5MB.";
            return false;
        }

        return true;
    }

    private void ShowCreateDialog(int categoryIndex)
    {
        using var dialog = CreateRequestDialog(_supportService, DeviceDpi, categoryIndex);
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            _search.Clear();
            _ = LoadTicketsAsync();
        }
    }

    internal static Form CreateRequestDialog(ISupportService service, int dpi, int categoryIndex, string? orderCode = null)
    {
        int Px(int n) => FrostyTheme.StorePixels(n, dpi);
        var dialog = new Form
        {
            ShowInTaskbar = false, AutoScaleMode = AutoScaleMode.None,
            Text = "Tạo yêu cầu hỗ trợ", ClientSize = new Size(Px(570), Px(506)),
            StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false, MinimizeBox = false, Font = FrostyTheme.UiFont
        };
        var errors = new ErrorProvider { ContainerControl = dialog, BlinkStyle = ErrorBlinkStyle.NeverBlink };
        dialog.Disposed += (_, _) => errors.Dispose();
        var fields = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 8,
            Padding = new Padding(Px(18), Px(14), Px(24), Px(14)) };
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
        for (int row = 0; row < 8; row++)
            fields.RowStyles.Add(row == 5 ? new RowStyle(SizeType.Percent, 100) :
                new RowStyle(SizeType.Absolute, Px(row == 7 ? 52 : row == 1 || row == 3 ? 46 : 34)));
        void Add(Control control, int row, int col = 0, int span = 2)
        {
            control.Dock = DockStyle.Fill;
            fields.Controls.Add(control, col, row);
            fields.SetColumnSpan(control, span);
        }
        Label Caption(string text) => new() { Text = text, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false,
            AutoEllipsis = true, Font = FrostyTheme.StoreText(dpi).Nav };
        var txtTitle = new TextBox { MaxLength = 200, PlaceholderText = "Tóm tắt vấn đề bạn gặp phải" };
        var cboCategory = new StorePicker("Danh mục") { Tag = FrostyTheme.StoreStyled };
        cboCategory.SetItems(Categories.Select(c => c.Label).ToArray());
        cboCategory.SelectIndex(categoryIndex);
        var txtOrder = new TextBox { Text = orderCode ?? "", MaxLength = 30, PlaceholderText = "Ví dụ ORD-2026-0001" };
        var txtDesc = new TextBox { Multiline = true, ScrollBars = ScrollBars.Vertical, MaxLength = 2000,
            PlaceholderText = "Bạn đã thực hiện thao tác nào? Lỗi xuất hiện khi nào?" };
        var lblAttach = Caption("Chưa có ảnh đính kèm");
        var btnAttach = new FrostyButton { Text = "Đính kèm ảnh" };
        Add(Caption("Tiêu đề"), 0);
        Add(txtTitle, 1);
        Add(Caption("Danh mục"), 2, 0, 1);
        Add(Caption("Mã đơn (nếu có)"), 2, 1, 1);
        Add(cboCategory, 3, 0, 1);
        Add(txtOrder, 3, 1, 1);
        Add(Caption("Mô tả chi tiết"), 4);
        Add(txtDesc, 5);
        Add(lblAttach, 6);
        DarkScrollPanel.ApplyDarkScrollTheme(txtDesc);
        string? attachment = null;
        btnAttach.Click += (s, e) =>
        {
            if (attachment != null)
            {
                attachment = null;
                lblAttach.Text = "Chưa có ảnh đính kèm";
                btnAttach.Text = "Đính kèm ảnh";
                return;
            }
            using var picker = new OpenFileDialog
            {
                Title = "Chọn ảnh đính kèm (JPG/PNG/WebP, tối đa 5MB)",
                Filter = "Ảnh (JPG/PNG/WebP)|*.jpg;*.jpeg;*.png;*.webp|Tất cả tệp|*.*"
            };
            if (picker.ShowDialog(dialog) != DialogResult.OK) return;
            if (!TryValidateAttachment(picker.FileName, out var error))
            {
                MessageBox.Show(error, "Đính kèm", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            attachment = picker.FileName;
            lblAttach.Text = Path.GetFileName(picker.FileName);
            btnAttach.Text = "Gỡ ảnh";
        };

        var btnOk = new FrostyButton(primary: true) { Text = "Gửi yêu cầu", Dock = DockStyle.Fill };
        var btnCancel = new FrostyButton { Text = "Hủy", DialogResult = DialogResult.Cancel, Dock = DockStyle.Fill };
        var buttons = new TableLayoutPanel { ColumnCount = 3, RowCount = 1, Margin = Padding.Empty };
        foreach (var weight in new[] { 38f, 24f, 38f }) buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, weight));
        btnAttach.Dock = DockStyle.Fill;
        buttons.Controls.AddRange([btnAttach, btnCancel, btnOk]);
        Add(buttons, 7);
        dialog.CancelButton = btnCancel;
        dialog.Controls.Add(fields);

        btnOk.Click += async (s, e) =>
        {
            var ok = true;
            errors.SetError(txtTitle, string.IsNullOrWhiteSpace(txtTitle.Text.Trim()) ? "Vui lòng nhập tiêu đề." : "");
            if (string.IsNullOrWhiteSpace(txtTitle.Text.Trim())) ok = false;
            errors.SetError(txtDesc, string.IsNullOrWhiteSpace(txtDesc.Text.Trim()) ? "Vui lòng nhập mô tả chi tiết." : "");
            if (string.IsNullOrWhiteSpace(txtDesc.Text.Trim())) ok = false;
            if (!ok) return;

            var category = Categories[cboCategory.Index].Value;
            fields.Enabled = false;
            try
            {
                await dialog.RunSafeAsync(async () =>
                {
                    var result = await service.CreateAsync(txtTitle.Text.Trim(), category, txtDesc.Text.Trim(),
                        string.IsNullOrWhiteSpace(txtOrder.Text) ? null : txtOrder.Text.Trim(), attachment);
                    if (dialog.IsDisposed) return;
                    if (!result.IsSuccess)
                    {
                        MessageBox.Show(dialog, result.ErrorMessage ?? "Không tạo được yêu cầu.",
                            "Hỗ trợ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    dialog.DialogResult = DialogResult.OK;
                });
            }
            finally { if (!dialog.IsDisposed) fields.Enabled = true; }
        };

        FrostyTheme.ApplyAll(dialog);
        return dialog;
    }

    private static string CategoryLabel(string value) => value switch
    {
        "Orders" => "Đơn hàng", "Billing" => "Thanh toán", "Technical" => "Kỹ thuật", "Account" => "Tài khoản",
        _ => Categories.FirstOrDefault(c => c.Value == value).Label ?? value
    };

    private static string StatusLabel(string value) =>
        Statuses.FirstOrDefault(s => s.Value == value).Label ?? value;

    private static string RoleLabel(string role) => role switch
    {
        "Admin" => "Quản trị",
        "System" => "Hệ thống",
        _ => "Người chơi"
    };
}
