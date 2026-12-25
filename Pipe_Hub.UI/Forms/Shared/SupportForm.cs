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
public class SupportForm : Form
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
        _btnNew = new ToolStripButton("Tạo ticket mới");
        _btnNew.Click += (s, e) => ShowCreateDialog();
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
        _toolStrip.Items.Add(new ToolStripLabel("Trạng thái:"));
        _toolStrip.Items.Add(_cboStatusFilter);

        var split = new SplitContainer { Dock = DockStyle.Fill, SplitterDistance = 400 };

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
        _gridTickets.SelectionChanged += (s, e) => _ = LoadSelectedDetailAsync();
        split.Panel1.Controls.Add(_gridTickets);

        var right = new FrostyPanel { Dock = DockStyle.Fill, Padding = new Padding(10) };
        _lblTitle = new Label { Text = "Chọn một ticket để xem chi tiết", Dock = DockStyle.Top, Height = 24, Font = FrostyTheme.HeaderFont };
        _lblMeta = new Label { Text = "", Dock = DockStyle.Top, Height = 20 };
        _txtDescription = new TextBox
        {
            Dock = DockStyle.Top,
            Height = 90,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Text = ""
        };
        var lblMessages = new Label { Text = "Lịch sử trao đổi", Dock = DockStyle.Top, Height = 22, Font = FrostyTheme.HeaderFont, Padding = new Padding(0, 6, 0, 0) };

        _gridMessages = new DataGridView
        {
            Dock = DockStyle.Top,
            Height = 150,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            RowHeadersVisible = false
        };
        _gridMessages.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Thời gian", Width = 110 });
        _gridMessages.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Người gửi", Width = 130 });
        _gridMessages.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Nội dung", FillWeight = 60 });

        var lblReply = new Label { Text = "Phản hồi", Dock = DockStyle.Top, Height = 22, Font = FrostyTheme.HeaderFont, Padding = new Padding(0, 6, 0, 0) };
        _txtReply = new TextBox { Dock = DockStyle.Top, Height = 70, Multiline = true, ScrollBars = ScrollBars.Vertical };

        var replyButtons = new Panel { Dock = DockStyle.Top, Height = 42, Padding = new Padding(0, 6, 0, 0) };
        var btnAttach = new FrostyButton { Text = "Đính kèm ảnh", Size = new Size(130, 32), Location = new Point(0, 4) };
        btnAttach.Click += (s, e) => PickReplyAttachment();
        _lblAttach = new Label { Text = "Chưa có tệp đính kèm", AutoSize = true, Location = new Point(140, 12) };
        var btnReply = new FrostyButton(primary: true) { Text = "Gửi phản hồi", Size = new Size(150, 32), Location = new Point(430, 4) };
        btnReply.Click += async (s, e) => await SendReplyAsync();
        replyButtons.Controls.AddRange(new Control[] { btnAttach, _lblAttach, btnReply });

        _adminPanel = new FrostyPanel { Dock = DockStyle.Top, Height = 42, Padding = new Padding(0, 6, 0, 0), Visible = _currentUser.IsAdmin };
        var lblStatus = new Label { Text = "Trạng thái:", AutoSize = true, Location = new Point(0, 12) };
        _cboStatus = new ComboBox { Location = new Point(80, 8), Width = 170, DropDownStyle = ComboBoxStyle.DropDownList };
        foreach (var st in Statuses) _cboStatus.Items.Add(st.Label);
        var btnSetStatus = new FrostyButton { Text = "Đổi trạng thái", Size = new Size(140, 32), Location = new Point(260, 4) };
        btnSetStatus.Click += async (s, e) => await SetStatusAsync();
        var btnRefund = new FrostyButton { Text = "Hoàn tiền nhanh", Size = new Size(160, 32), Location = new Point(410, 4) };
        btnRefund.Click += async (s, e) => await QuickRefundAsync();
        _adminPanel.Controls.AddRange(new Control[] { lblStatus, _cboStatus, btnSetStatus, btnRefund });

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

        // T14 mục 1: chỉ giữ StatusStrip của MainForm.
        _statusStrip = new StatusStrip { Dock = DockStyle.Bottom, Visible = false };
        _lblCount = new ToolStripStatusLabel { Text = "0 ticket", Spring = true, TextAlign = ContentAlignment.MiddleLeft };
        _statusStrip.Items.Add(_lblCount);

        Controls.Add(split);
        Controls.Add(_toolStrip);
        Controls.Add(_statusStrip);

        FrostyTheme.ApplyAll(this);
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
        await this.RunSafeAsync(async () =>
        {
            _tickets = _currentUser.IsAdmin
                ? (await _supportService.GetAllAsync()).ToList()
                : (await _supportService.GetMineAsync()).ToList();
            ApplyFilter();
        });
    }

    private void ApplyFilter()
    {
        IEnumerable<SupportTicketDto> query = _tickets;
        if (_currentUser.IsAdmin && _cboStatusFilter.SelectedIndex > 0)
        {
            var value = Statuses[_cboStatusFilter.SelectedIndex - 1].Value;
            query = query.Where(t => string.Equals(t.Status, value, StringComparison.OrdinalIgnoreCase));
        }

        var list = query.ToList();
        _gridTickets.DataSource = new SortableBindingList<SupportTicketDto>(list);
        _lblCount.Text = $"{list.Count} ticket";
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
        if (selected is null) return;
        await LoadDetailAsync(selected.Id);
    }

    private async Task LoadDetailAsync(int ticketId)
    {
        await this.RunSafeAsync(async () =>
        {
            var result = await _supportService.GetAsync(ticketId);
            if (IsDisposed) return; // Đã chuyển trang trong lúc đang tải chi tiết ticket.
            if (!result.IsSuccess || result.Data is null)
            {
                MessageBox.Show(result.ErrorMessage ?? "Không mở được ticket này.",
                    "Hỗ trợ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _current = result.Data;
            _lblTitle.Text = _current.Title;
            _lblMeta.Text =
                $"{CategoryLabel(_current.Category)} · {StatusLabel(_current.Status)} · Ưu tiên {_current.Priority}" +
                $" · Người gửi: {_current.UserName}" +
                (string.IsNullOrWhiteSpace(_current.OrderCode) ? "" : $" · Mã đơn: {_current.OrderCode}");
            _txtDescription.Text = _current.Description;

            _cboStatus.SelectedIndex = Math.Max(0, Array.FindIndex(Statuses, s => s.Value == _current.Status));

            _gridMessages.Rows.Clear();
            foreach (var m in _current.Messages)
            {
                var attach = string.IsNullOrWhiteSpace(m.AttachmentUrl) ? "" : $" [Đính kèm: {Path.GetFileName(m.AttachmentUrl)}]";
                _gridMessages.Rows.Add(
                    m.CreatedAt.ToString("dd/MM/yyyy HH:mm"),
                    $"{m.SenderName} ({RoleLabel(m.SenderRole)})",
                    m.Content + attach);
            }
        });
    }

    private async Task SendReplyAsync()
    {
        if (_current is null)
        {
            MessageBox.Show("Vui lòng chọn ticket trước khi phản hồi.", "Hỗ trợ",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var content = _txtReply.Text.Trim();
        if (string.IsNullOrWhiteSpace(content) && string.IsNullOrWhiteSpace(_pendingAttachment))
        {
            MessageBox.Show("Vui lòng nhập nội dung phản hồi.", "Hỗ trợ",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        await this.RunSafeAsync(async () =>
        {
            var result = await _supportService.ReplyAsync(_current.Id, content, _pendingAttachment, _currentUser.IsAdmin);
            if (!result.IsSuccess)
            {
                MessageBox.Show(result.ErrorMessage ?? "Không gửi được phản hồi.",
                    "Hỗ trợ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _txtReply.Clear();
            _pendingAttachment = null;
            _lblAttach.Text = "Chưa có tệp đính kèm";
            await LoadDetailAsync(_current.Id);
            await LoadTicketsAsync();
        });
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
            await LoadDetailAsync(_current.Id);
            await LoadTicketsAsync();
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
            await LoadDetailAsync(_current.Id);
            await LoadTicketsAsync();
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

        _pendingAttachment = dialog.FileName;
        _lblAttach.Text = Path.GetFileName(dialog.FileName);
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

    private void ShowCreateDialog()
    {
        var dialog = new Form
        {
            Text = "Tạo ticket hỗ trợ",
            ClientSize = new Size(480, 380),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            Font = FrostyTheme.UiFont
        };
        var errors = new ErrorProvider { BlinkStyle = ErrorBlinkStyle.NeverBlink };

        var lblTitle = new Label { Text = "Tiêu đề:", Location = new Point(16, 14), AutoSize = true };
        var txtTitle = new TextBox { Location = new Point(16, 38), Width = 448 };
        var lblCategory = new Label { Text = "Danh mục:", Location = new Point(16, 72), AutoSize = true };
        var cboCategory = new ComboBox { Location = new Point(16, 96), Width = 448, DropDownStyle = ComboBoxStyle.DropDownList };
        foreach (var c in Categories) cboCategory.Items.Add(c.Label);
        cboCategory.SelectedIndex = 0;
        var lblOrder = new Label { Text = "Mã đơn (nếu có):", Location = new Point(16, 130), AutoSize = true };
        var txtOrder = new TextBox { Location = new Point(16, 154), Width = 448 };
        var lblDesc = new Label { Text = "Mô tả chi tiết:", Location = new Point(16, 188), AutoSize = true };
        var txtDesc = new TextBox { Location = new Point(16, 212), Width = 448, Height = 90, Multiline = true, ScrollBars = ScrollBars.Vertical };
        var lblAttach = new Label { Text = "Chưa có tệp đính kèm (tuỳ chọn)", Location = new Point(16, 310), AutoSize = true };
        var btnAttach = new FrostyButton { Text = "Đính kèm ảnh", Location = new Point(16, 334), Size = new Size(140, 32) };
        string? attachment = null;
        btnAttach.Click += (s, e) =>
        {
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
        };

        var btnOk = new FrostyButton(primary: true) { Text = "Gửi ticket", Location = new Point(300, 334), Size = new Size(120, 32) };
        var btnCancel = new FrostyButton { Text = "Hủy", Location = new Point(384, 334), Size = new Size(80, 32) };
        btnCancel.Click += (s, e) => dialog.Close();

        btnOk.Click += async (s, e) =>
        {
            var ok = true;
            errors.SetError(txtTitle, string.IsNullOrWhiteSpace(txtTitle.Text.Trim()) ? "Vui lòng nhập tiêu đề." : "");
            if (string.IsNullOrWhiteSpace(txtTitle.Text.Trim())) ok = false;
            errors.SetError(txtDesc, string.IsNullOrWhiteSpace(txtDesc.Text.Trim()) ? "Vui lòng nhập mô tả chi tiết." : "");
            if (string.IsNullOrWhiteSpace(txtDesc.Text.Trim())) ok = false;
            if (!ok) return;

            var category = Categories[cboCategory.SelectedIndex].Value;
            var result = await _supportService.CreateAsync(
                txtTitle.Text.Trim(),
                category,
                txtDesc.Text.Trim(),
                string.IsNullOrWhiteSpace(txtOrder.Text.Trim()) ? null : txtOrder.Text.Trim(),
                attachment);

            if (!result.IsSuccess)
            {
                MessageBox.Show(result.ErrorMessage ?? "Không tạo được ticket.",
                    "Hỗ trợ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            dialog.DialogResult = DialogResult.OK;
            dialog.Close();
        };

        dialog.Controls.AddRange(new Control[]
        {
            lblTitle, txtTitle, lblCategory, cboCategory, lblOrder, txtOrder,
            lblDesc, txtDesc, lblAttach, btnAttach, btnOk, btnCancel
        });
        FrostyTheme.ApplyAll(dialog);

        if (dialog.ShowDialog(this) == DialogResult.OK)
            _ = LoadTicketsAsync();
        dialog.Dispose();
        errors.Dispose();
    }

    private static string CategoryLabel(string value) =>
        Categories.FirstOrDefault(c => c.Value == value).Label ?? value;

    private static string StatusLabel(string value) =>
        Statuses.FirstOrDefault(s => s.Value == value).Label ?? value;

    private static string RoleLabel(string role) => role switch
    {
        "Admin" => "Quản trị",
        "System" => "Hệ thống",
        _ => "Người chơi"
    };
}
