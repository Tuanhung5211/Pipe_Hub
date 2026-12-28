using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Forms.Base;
using Pipe_Hub.UI.Forms.Shared;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

public class OrderHistoryForm : BaseCrudForm
{
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal int InitialOrderId { get; set; }
    private readonly IOrderService _orderService;

    private readonly bool _admin;
    private bool _busy;
    private int _version;
    private readonly ToolStripButton _pending = new("Chỉ đơn chờ") { CheckOnClick = true };
    private List<OrderDto> _allOrders = new();

    public OrderHistoryForm(IOrderService orderService, ISupportService supportService, Pipe_Hub.BLL.Security.CurrentUserContext currentUser)
    {
        _orderService = orderService;

        _admin = currentUser.IsAdmin;
        Text = _admin ? "Quản lý đơn hàng" : "Lịch sử đơn hàng";
        _btnEdit.Text = "Xem chi tiết";
        _btnAdd.Visible = _admin;
        _btnAdd.Text = "Xác nhận tiền";
        _btnDelete.Text = _admin ? "Từ chối" : "Hủy đơn chờ";
        _btnAdd.Enabled = _btnDelete.Enabled = false;
        var help = new ToolStripButton("Hỗ trợ đơn hàng") { Enabled = false, Visible = !_admin };
        _grid.SelectionChanged += (_, _) =>
        {
            help.Enabled = GetSelectedOrder() != null;
            UpdateActions();
        };
        help.Click += (_, _) =>
        {
            if (GetSelectedOrder() is not { } order) return;
            using var request = SupportForm.CreateRequestDialog(supportService, DeviceDpi, 0, order.OrderCode);
            if (request.ShowDialog(this) == DialogResult.OK)
                (TopLevelControl as Pipe_Hub.UI.Forms.Main.MainForm)?.OpenSupportPage();
        };
        _pending.CheckedChanged += (_, _) => OnSearchChanged(_txtSearch.Text);
        _toolStrip.Items.Insert(3, _admin ? _pending : help);
        Load += (_, _) =>
        {
            WorkspaceStyle.Table(this, Text, _toolStrip, _grid, "đơn hàng", "Tìm mã đơn, game, trạng thái", "Không có đơn hàng phù hợp", _admin ? WorkspaceStyle.AdminWidth : 1200);
            WorkspaceStyle.PlayerHistory(_grid);
        };
        Load += async (s, e) => await OnRefreshClickedAsync();
    }

    private void UpdateActions()
    {
        bool allowed = !_busy && GetSelectedOrder() is { Status: "Pending", PaymentMethod: "vietqr" };
        _btnAdd.Enabled = _admin && allowed;
        _btnDelete.Enabled = allowed;
    }

    protected override async void OnAddClicked() => await DecideAsync(VietQrDecision.Confirm);

    protected override async void OnDeleteClicked() =>
        await DecideAsync(_admin ? VietQrDecision.Reject : VietQrDecision.Cancel);

    private async Task DecideAsync(VietQrDecision decision)
    {
        if (_busy || GetSelectedOrder() is not { Status: "Pending", PaymentMethod: "vietqr" } order) return;
        string? reason = null;
        string info = $"{order.OrderCode} · {order.Username} · {order.TotalAmount:N0} đ";
        if (decision == VietQrDecision.Reject)
        {
            reason = DecisionDialog.Rejection(this, "Từ chối đơn VietQR", info, "người mua");
            if (reason == null) return;
        }
        else
        {
            string prompt = decision == VietQrDecision.Confirm
                ? "Bạn đã đối soát và nhận đủ số tiền này? Xác nhận sẽ cấp mã game cho người mua."
                : "Chỉ hủy nếu bạn chưa chuyển tiền. Bạn muốn hủy đơn này?";
            if (MessageBox.Show(this, info + "\r\n\r\n" + prompt, "Đơn VietQR",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        }
        _busy = true;
        UpdateActions();
        try
        {
            await this.RunSafeAsync(async () =>
            {
                var result = await _orderService.ResolveVietQrAsync(order.Id, decision, reason);
                if (IsDisposed) return;
                if (!result.IsSuccess) MessageBox.Show(this, result.ErrorMessage, Text);
                await OnRefreshClickedAsync();
            });
        }
        finally { if (!IsDisposed) { _busy = false; UpdateActions(); } }
    }

    protected override void OnEditClicked()
    {
        var selected = GetSelectedOrder();
        if (selected is null)
        {
            MessageBox.Show("Vui lòng chọn 1 đơn hàng.", "Thông báo",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        ShowOrderDetail(selected);
    }

    protected override async Task OnRefreshClickedAsync()
    {
        await this.RunSafeAsync(async () =>
        {
            int version = ++_version;
            var orders = _admin ? await _orderService.GetAllOrdersAsync() : await _orderService.GetMyOrdersAsync();
            if (IsDisposed || version != _version) return;
            _allOrders = orders.ToList();
            OnSearchChanged(_txtSearch.Text);
            if (InitialOrderId > 0)
            {
                foreach (DataGridViewRow row in _grid.Rows)
                    if (row.Cells["colId"].Value is int id && id == InitialOrderId)
                    {
                        _grid.CurrentCell = row.Cells[1];
                        break;
                    }
                InitialOrderId = 0;
            }
        });
    }

    protected override void OnSearchChanged(string keyword)
    {
        var term = StoreSearch.Normalize(keyword);
        var filtered = _allOrders.Where(o => !_pending.Checked || o.Status == "Pending").Where(o =>
            StoreSearch.Normalize($"{o.OrderCode} {o.Username} {o.Status} {WorkspaceStyle.StatusText(o.Status)} {o.Note}").Contains(term) ||
            o.Items.Any(i => StoreSearch.Normalize(i.GameTitle).Contains(term))).ToList();

        BindToGrid(filtered);
        SetCountLabel(filtered.Count);
    }

    private void BindToGrid(List<OrderDto> orders)
    {
        _grid.DataSource = null;
        _grid.Columns.Clear();
        _grid.AutoGenerateColumns = false;

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "colId",
            DataPropertyName = "Id",
            Visible = false
        });

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Mã đơn",
            DataPropertyName = "OrderCode",
            FillWeight = _admin ? 25 : 19
        });

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Ngày mua",
            DataPropertyName = "CreatedAt",
            FillWeight = 18,
            DefaultCellStyle = new DataGridViewCellStyle { Format = "dd/MM/yyyy HH:mm" }
        });

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Số game",
            Name = "colItemCount",
            FillWeight = _admin ? 14 : 11,
            DefaultCellStyle = new DataGridViewCellStyle
            {
                Alignment = DataGridViewContentAlignment.MiddleRight
            }
        });

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Tổng tiền",
            DataPropertyName = "TotalAmount",
            FillWeight = 15,
            DefaultCellStyle = new DataGridViewCellStyle
            {
                Format = "N0",
                Alignment = DataGridViewContentAlignment.MiddleRight
            }
        });

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Trạng thái",
            DataPropertyName = "Status",
            FillWeight = 15
        });

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Trò chơi và ghi chú",
            DataPropertyName = "Note",
            FillWeight = 29
        });

        if (_admin)
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Người mua", DataPropertyName = "Username",
                FillWeight = 15, DisplayIndex = 2 });
        foreach (var order in orders)
        {
            var index = _grid.Rows.Add(
                order.Id,
                order.OrderCode,
                order.CreatedAt.ToLocalTime(),
                order.Items.Count,
                order.TotalAmount,
                order.Status,
                OrderDescription(order));
            if (_admin) _grid.Rows[index].Cells[_grid.ColumnCount - 1].Value = order.Username;
        }
        UpdateActions();
    }

    private static string OrderDescription(OrderDto order)
    {
        string titles = string.Join(", ", order.Items.Select(i => i.GameTitle));
        if (string.IsNullOrWhiteSpace(order.Note)) return titles;
        return order.Items.All(i => order.Note.Contains(i.GameTitle, StringComparison.OrdinalIgnoreCase)) || titles.Length == 0
            ? order.Note : $"{titles} · {order.Note}";
    }

    private OrderDto? GetSelectedOrder()
    {
        if (!_grid.Columns.Contains("colId") || _grid.SelectedRows.Count == 0) return null;

        var row = _grid.SelectedRows[0];
        var idCell = row.Cells["colId"].Value;
        if (idCell is null) return null;

        var id = (int)idCell;
        return _allOrders.FirstOrDefault(o => o.Id == id);
    }

    private void ShowOrderDetail(OrderDto order)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"Mã đơn: {order.OrderCode}");
        sb.AppendLine($"Ngày mua: {order.CreatedAt.ToLocalTime():dd/MM/yyyy HH:mm}");
        sb.AppendLine($"Trạng thái: {WorkspaceStyle.StatusText(order.Status)}");
        sb.AppendLine($"Tổng tiền: {order.TotalAmount:N0} đ");
        sb.AppendLine();
        sb.AppendLine("Chi tiết game:");

        foreach (var item in order.Items)
        {
            sb.AppendLine($"  • {item.GameTitle}  —  {item.UnitPrice:N0} đ x {item.Quantity}  =  {item.Subtotal:N0} đ");
        }

        if (_admin) sb.AppendLine($"Người mua: {order.Username}");
        if (!string.IsNullOrWhiteSpace(order.Note)) sb.AppendLine(order.Note);
        if (!_admin && order.GameKeys.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Key đã nhận:");
            foreach (var key in order.GameKeys)
            {
                sb.AppendLine($"  • {key}");
            }
        }

        using var dialog = new Form { Text = $"Đơn hàng {order.OrderCode}", StartPosition = FormStartPosition.CenterParent,
            Size = new Size(740, 460), MinimumSize = new Size(520, 360), Padding = new Padding(18), ShowInTaskbar = false };
        var details = new TextBox { Text = sb.ToString(), Multiline = true, ReadOnly = true, Dock = DockStyle.Fill,
            ScrollBars = ScrollBars.Vertical, AccessibleName = "Chi tiết đơn hàng" };
        var close = new FrostyButton(secondary: true) { Text = "Đóng", Height = 42, Dock = DockStyle.Bottom, DialogResult = DialogResult.Cancel };
        dialog.Controls.AddRange([details, close]);
        dialog.CancelButton = close;
        FrostyTheme.ApplyAll(dialog);
        DarkScrollPanel.ApplyDarkScrollTheme(details);
        details.Font = FrostyTheme.BodyFont;
        details.Select(0, 0);
        dialog.ShowDialog(this);
    }
}
