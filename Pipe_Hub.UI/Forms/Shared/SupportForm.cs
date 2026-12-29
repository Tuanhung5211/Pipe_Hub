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

    private ActionToolStrip _toolStrip = null!;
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
