using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.BLL.Services;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

/// <summary>
/// Xác nhận thanh toán (tương đương trang Checkout của web): kiểm tra lại game,
/// chọn phương thức ví hoặc VietQR, đồng ý điều khoản rồi xác nhận.
/// Cả hai phương thức kiểm tra lại toàn bộ giỏ trước khi tạo một đơn duy nhất.
/// </summary>
public class CheckoutForm : Form
{
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal CheckoutResultDto? Receipt { get; private set; }
    private readonly ICartService _cartService;
    private readonly IWalletService _walletService;
    private readonly List<CartItemDto> _items;

    private Label _lblBalance = null!;
    private RadioButton _radioWallet = null!;
    private RadioButton _radioVietQr = null!;
    private CheckBox _chkTerms = null!;
    private FrostyButton _btnPurchase = null!;
    private Label _hint = null!;
    private bool _paying;
    private bool _loaded;
    private decimal Total => _items.Sum(i => i.UnitPrice);
    private bool DemoQr => _cartService.DemoPaymentsEnabled && Total > 0;

    public CheckoutForm(
        ICartService cartService,
        IWalletService walletService,
        List<CartItemDto> items)
    {
        _cartService = cartService;
        _walletService = walletService;
        _items = items;
        InitializeComponents();
        Load += async (s, e) => await LoadBalanceAsync();
        FormClosing += (_, e) =>
        {
            if (_paying && Receipt == null && e.CloseReason == CloseReason.UserClosing) e.Cancel = true;
        };
    }

    private void InitializeComponents()
    {
        Text = "Xác nhận thanh toán";
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        Font = FrostyTheme.UiFont;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        AutoScaleMode = AutoScaleMode.None;
        int Px(int n) => FrostyTheme.StorePixels(n, DeviceDpi);
        ClientSize = new Size(Px(730), Math.Min(Px(564), Screen.FromControl(this).WorkingArea.Height - Px(60)));

        var panel = new DarkScrollPanel { Dock = DockStyle.Fill };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Top, ColumnCount = 1, RowCount = 10, Padding = new Padding(Px(16)),
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        void Add(Control control, int height = 0)
        {
            layout.RowStyles.Add(height == 0 ? new RowStyle(SizeType.AutoSize) : new RowStyle(SizeType.Absolute, Px(height)));
            control.Dock = DockStyle.Fill;
            control.Margin = new Padding(3, Px(4), 3, Px(4));
            layout.Controls.Add(control, 0, layout.RowStyles.Count - 1);
        }
        Add(new Label { Text = "Giỏ hàng  ›  Kiểm tra đơn hàng", AutoSize = true, Font = FrostyTheme.SectionTitleFont });
        var grid = new DataGridView
        {
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            RowHeadersVisible = false
        };
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Trò chơi", FillWeight = 50 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Số lượng", FillWeight = 20, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter } });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Thành tiền", FillWeight = 30, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight } });

        decimal total = 0;
        foreach (var item in _items)
        {
            total += item.UnitPrice;
            grid.Rows.Add(item.Title, "1 bản", item.UnitPrice == 0 ? "Miễn phí" : $"{item.UnitPrice:N0} đ");
        }

        Add(grid, 148);
        var lblTotal = new Label { Text = $"Tổng thanh toán cho {_items.Count} trò chơi    {total:N0} đ",
            AutoSize = true, Font = FrostyTheme.SectionTitleFont };
        Add(lblTotal);
        _lblBalance = new Label { Text = "Số dư ví đang tải…", AutoSize = true };
        Add(_lblBalance);
        Add(new Label { Text = "Phương thức thanh toán", AutoSize = true, Font = FrostyTheme.HeaderFont });
        _radioWallet = new RadioButton { Text = total == 0 ? "Nhận miễn phí vào thư viện" : "Dùng số dư ví và nhận game vào thư viện ngay", AutoSize = true, Checked = true };
        _radioVietQr = new RadioButton { Text = DemoQr ? "VietQR · Giả lập thanh toán" : "VietQR (tạo đơn chờ chuyển khoản)", AutoSize = true };
        _radioVietQr.Visible = _radioVietQr.Enabled = total > 0;
        Add(_radioWallet);
        Add(_radioVietQr);
        if (DemoQr) _radioVietQr.Checked = true;
        _chkTerms = new CheckBox
        {
            Text = "Tôi đồng ý với Điều khoản dịch vụ và Chính sách hoàn tiền của Pipe Hub.",
            AutoSize = true
        };
        Add(_chkTerms);
        _hint = new Label
        {
            TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(Px(12), 0, Px(12), 0),
            Font = FrostyTheme.StoreText(DeviceDpi).Body, BackColor = FrostyTheme.SearchResult,
            ForeColor = FrostyTheme.Text, UseMnemonic = false, Tag = FrostyTheme.StoreStyled
        };
        Add(_hint, 70);
        var actions = new TableLayoutPanel { ColumnCount = 3, RowCount = 1 };
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Px(110)));
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Px(240)));
        var btnCancel = new FrostyButton { Text = "Hủy", Dock = DockStyle.Fill, DialogResult = DialogResult.Cancel };
        CancelButton = btnCancel;
        _btnPurchase = new FrostyButton(primary: true, buy: true) { Text = "Xác nhận thanh toán", Dock = DockStyle.Fill };
        _btnPurchase.Click += async (_, _) => await PurchaseAsync();
        actions.Controls.Add(btnCancel, 1, 0);
        actions.Controls.Add(_btnPurchase, 2, 0);
        Add(actions, 58);
        panel.Controls.Add(layout);
        Controls.Add(panel);
        FrostyTheme.ApplyAll(this);
        WorkspaceStyle.Grid(grid);
        lblTotal.ForeColor = FrostyTheme.Lime;
        _radioVietQr.CheckedChanged += (_, _) => UpdateMethod();
        _chkTerms.CheckedChanged += (_, _) => UpdateMethod();
        UpdateMethod();
    }

    private void UpdateMethod()
    {
        _btnPurchase.Enabled = _loaded && _chkTerms.Checked && !_paying;
        _btnPurchase.Text = _paying ? "Đang xử lý…" : _radioVietQr.Checked ? (DemoQr ? "Hiển thị mã QR" : "Tạo đơn VietQR")
            : Total == 0 ? "Nhận miễn phí" : "Xác nhận thanh toán";
        _hint.Text = DemoQr && _radioVietQr.Checked
            ? "Đây là bản demo. Mã QR có thể nhận tiền thật. Chỉ bấm Giả lập thanh toán để nhận game, không chuyển khoản."
            : _radioVietQr.Checked
            ? $"Chuyển khoản {FrostyTheme.FormatPrice(Total)} sau khi tạo đơn. Game sẽ vào Thư viện khi quản trị viên xác nhận."
            : Total == 0 ? "Game sẽ được thêm vào Thư viện. Số dư ví giữ nguyên."
            : "Game sẽ vào Thư viện ngay khi thanh toán thành công. Mã kích hoạt (nếu có) xem trong Lịch sử đơn hàng.";
    }

    private async Task LoadBalanceAsync()
    {
        await this.RunSafeAsync(async () =>
        {
            var wallet = await _walletService.GetMyWalletAsync();
            if (IsDisposed) return;
            _lblBalance.Text = $"Số dư ví  {wallet.Balance:N0} đ";
            bool insufficient = Total > wallet.Balance;
            _radioWallet.Visible = !insufficient;
            if (insufficient && _radioVietQr.Enabled)
            {
                _lblBalance.Text += $"   ·   Còn thiếu {FrostyTheme.FormatPrice(Total - wallet.Balance)}";
                _radioVietQr.Checked = true;
            }
            _loaded = true;
            UpdateMethod();
        });
    }

    private async Task PurchaseAsync()
    {
        if (_paying || !_loaded || !_chkTerms.Checked) return;
        bool simulate = DemoQr && _radioVietQr.Checked;
        if (simulate)
        {
            try
            {
                using var qr = new DemoQrDialog(DeviceDpi);
                if (qr.ShowDialog(this) != DialogResult.OK) return;
            }
            catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException)
            {
                MessageBox.Show(this, "Không mở được mã QR. Hãy cài lại bản demo hoặc thanh toán bằng ví.",
                    "VietQR", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
        }
        _paying = true;
        _chkTerms.Enabled = _radioWallet.Enabled = _radioVietQr.Enabled = false;
        UpdateMethod();
        try
        {
            await this.RunSafeAsync(async () =>
            {
                bool viaBank = _radioVietQr.Checked;
                string method = simulate ? DemoPayments.Method : viaBank ? "vietqr" : "wallet";
                var result = await _cartService.CheckoutAsync(method, !viaBank, _items);
                if (IsDisposed) return;
                if (!result.IsSuccess || result.Data is null)
                {
                    MessageBox.Show(this, result.ErrorMessage ?? "Không thể tạo đơn hàng.", "Xác nhận thanh toán", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                var receipt = result.Data;
                Receipt = receipt;
                var next = receipt.IsCompleted ? "Game đã có trong Thư viện." : "Theo dõi đơn trong Lịch sử đơn hàng.";
                if (!simulate)
                    MessageBox.Show(this, $"{receipt.Message}\n{_items.Count} game · {receipt.Total:N0} đ\n{next}",
                        "Xác nhận thanh toán", MessageBoxButtons.OK, MessageBoxIcon.Information);
                DialogResult = DialogResult.OK;
                Close();
            });
        }
        finally
        {
            if (!IsDisposed && DialogResult != DialogResult.OK)
            {
                _paying = _loaded = false;
                _chkTerms.Enabled = _radioWallet.Enabled = true;
                _radioVietQr.Enabled = Total > 0;
                _chkTerms.Checked = false;
                await LoadBalanceAsync();
            }
        }
    }
}
