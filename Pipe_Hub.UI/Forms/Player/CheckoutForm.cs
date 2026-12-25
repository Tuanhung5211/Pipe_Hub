using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

/// <summary>
/// Review + Purchase (tương đương trang Checkout của web): kiểm tra lại game,
/// chọn phương thức ví hoặc VietQR, đồng ý điều khoản rồi xác nhận.
/// - Ví: mua từng game qua IOrderService.PurchaseAsync (trừ ví + cấp key) và xóa khỏi giỏ.
/// - VietQR: tạo đơn Pending qua ICartService.CheckoutAsync (chờ chuyển khoản; mã QR hiển thị ở bản web).
/// </summary>
public class CheckoutForm : Form
{
    private readonly ICartService _cartService;
    private readonly IOrderService _orderService;
    private readonly IWalletService _walletService;
    private readonly List<CartItemDto> _items;

    private Label _lblBalance = null!;
    private RadioButton _radioWallet = null!;
    private RadioButton _radioVietQr = null!;
    private CheckBox _chkTerms = null!;
    private FrostyButton _btnPurchase = null!;
    private TextBox _txtLog = null!;

    public CheckoutForm(
        ICartService cartService,
        IOrderService orderService,
        IWalletService walletService,
        List<CartItemDto> items)
    {
        _cartService = cartService;
        _orderService = orderService;
        _walletService = walletService;
        _items = items;
        InitializeComponents();
        Load += async (s, e) => await LoadBalanceAsync();
    }

    private void InitializeComponents()
    {
        Text = "Review + Purchase";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(720, 540);
        MinimumSize = new Size(620, 460);
        Font = FrostyTheme.UiFont;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        AutoScaleMode = AutoScaleMode.Dpi;

        var panel = new FrostyPanel { Dock = DockStyle.Fill, Padding = new Padding(14), AutoScroll = true };
        DarkScrollPanel.ApplyDarkScrollTheme(panel);

        var lblStep = new Label
        {
            Text = "Payment Info  ›  Review + Purchase",
            Location = new Point(14, 8),
            AutoSize = true,
            Font = FrostyTheme.HeaderFont
        };

        var grid = new DataGridView
        {
            Location = new Point(14, 42),
            Size = new Size(680, 150),
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            RowHeadersVisible = false
        };
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Game", FillWeight = 55 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Số lượng", FillWeight = 15, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter } });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Thành tiền", FillWeight = 30, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight } });

        decimal total = 0;
        foreach (var item in _items)
        {
            total += item.UnitPrice;
            grid.Rows.Add(item.Title, "1 bản", $"{item.UnitPrice:N0} đ");
        }

        var lblSubtotal = new Label { Text = $"Subtotal: {total:N0} đ", Location = new Point(14, 202), AutoSize = true };
        var lblTotal = new Label
        {
            Text = $"Total: {total:N0} đ",
            Location = new Point(14, 226),
            AutoSize = true,
            Font = new Font("Segoe UI", 11F, FontStyle.Bold),
            ForeColor = FrostyTheme.Lime
        };
        _lblBalance = new Label { Text = "Số dư ví: …", Location = new Point(14, 254), AutoSize = true };

        var lblPay = new Label { Text = "PAYMENT METHOD", Location = new Point(14, 288), AutoSize = true, Font = FrostyTheme.HeaderFont };
        _radioWallet = new RadioButton
        {
            Text = "Thanh toán bằng Ví Frosty (hoàn tất ngay, nhận key)",
            Location = new Point(14, 312),
            AutoSize = true,
            Checked = true
        };
        _radioVietQr = new RadioButton
        {
            Text = "VietQR (Chuyển khoản QR) — tạo đơn chờ chuyển khoản",
            Location = new Point(14, 338),
            AutoSize = true
        };

        _chkTerms = new CheckBox
        {
            Text = "Tôi đồng ý với Điều khoản dịch vụ và Chính sách hoàn tiền của Frosty Store.",
            Location = new Point(14, 368),
            AutoSize = true
        };

        _btnPurchase = new FrostyButton(primary: true)
        {
            Text = "Purchase",
            Location = new Point(14, 398),
            Size = new Size(220, 38)
        };
        _btnPurchase.Click += async (s, e) => await PurchaseAsync();

        var btnCancel = new FrostyButton
        {
            Text = "Hủy",
            Location = new Point(246, 398),
            Size = new Size(120, 38)
        };
        btnCancel.Click += (s, e) => Close();

        _txtLog = new TextBox
        {
            Location = new Point(14, 448),
            Size = new Size(680, 90),
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Text = "Sau khi hoàn tất, game sẽ được thêm trực tiếp vào Thư viện của bạn."
        };

        panel.Controls.AddRange(new Control[]
        {
            lblStep, grid, lblSubtotal, lblTotal, _lblBalance,
            lblPay, _radioWallet, _radioVietQr, _chkTerms, _btnPurchase, btnCancel, _txtLog
        });
        Controls.Add(panel);

        FrostyTheme.ApplyAll(this);
    }

    private async Task LoadBalanceAsync()
    {
        await this.RunSafeAsync(async () =>
        {
            var wallet = await _walletService.GetMyWalletAsync();
            _lblBalance.Text = $"Số dư ví: {wallet.Balance:N0} đ";
        });
    }

    private async Task PurchaseAsync()
    {
        if (!_chkTerms.Checked)
        {
            MessageBox.Show("Vui lòng đồng ý với Điều khoản dịch vụ và Chính sách hoàn tiền.",
                "Review + Purchase", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _btnPurchase.Enabled = false;

        try
        {
            await this.RunSafeAsync(async () =>
            {
                if (_radioVietQr.Checked)
                {
                    var pending = await _cartService.CheckoutAsync("vietqr", useWallet: false);
                    if (!pending.IsSuccess || pending.Data is null)
                    {
                        MessageBox.Show(pending.ErrorMessage ?? "Không tạo được đơn VietQR.",
                            "Review + Purchase", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }

                    _txtLog.Text =
                        $"{pending.Data.Message}\n" +
                        $"Tổng: {pending.Data.Total:N0} đ · Cần chuyển: {pending.Data.Remaining:N0} đ\n" +
                        "Mã QR hiển thị ở bản web; trên desktop, đơn ở trạng thái chờ trong Lịch sử đơn hàng.";
                    MessageBox.Show(_txtLog.Text, "Review + Purchase",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);

                    DialogResult = DialogResult.OK;
                    Close();
                    return;
                }

                var successes = new List<string>();
                var failures = new List<string>();

                foreach (var item in _items)
                {
                    var result = await _orderService.PurchaseAsync(item.GameId);
                    if (result.IsSuccess && result.Data is not null)
                    {
                        var order = result.Data;
                        var key = order.GameKeys.FirstOrDefault() ?? "(không có key)";
                        successes.Add($"✓ {item.Title} — Đơn {order.OrderCode} — Key: {key}");
                        await _cartService.RemoveAsync(item.GameId);
                    }
                    else
                    {
                        failures.Add($"✗ {item.Title}: {result.ErrorMessage ?? "Mua thất bại."}");
                    }
                }

                _txtLog.Text = string.Join(Environment.NewLine, successes.Concat(failures));

                if (failures.Count == 0)
                {
                    MessageBox.Show("Thanh toán thành công! Key đã được hiển thị bên dưới và lưu vào Thư viện.",
                        "Review + Purchase", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    DialogResult = DialogResult.OK;
                    Close();
                }
                else
                {
                    MessageBox.Show(
                        $"Có {failures.Count} game mua thất bại (thường do hết key hoặc thiếu số dư ví).\nXem chi tiết trong khung kết quả.",
                        "Review + Purchase", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            });
        }
        finally
        {
            if (!IsDisposed) _btnPurchase.Enabled = true;
            await LoadBalanceAsync();
        }
    }
}
