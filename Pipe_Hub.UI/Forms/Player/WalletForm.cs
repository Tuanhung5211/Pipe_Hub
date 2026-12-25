using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Forms.Base;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

/// <summary>
/// Ví (T7 Bước 2, làm theo mô tả — chưa đối chiếu ảnh `ref/client/`):
/// đầu trang là số dư lớn; dưới là các mệnh giá nạp dạng thẻ chọn được
/// (50.000 / 100.000 / 200.000 / 500.000) kèm ô nhập số khác và nút xanh
/// "Nạp tiền" (giữ đúng luồng tạo TopUpRequest Pending như cũ).
/// Lịch sử giao dịch giữ DataGridView theo theme (ràng buộc đồ án), thanh cuộn tối.
/// </summary>
public class WalletForm : BaseCrudForm
{
    private readonly IWalletService _walletService;
    private readonly decimal[] _denominations = { 50_000m, 100_000m, 200_000m, 500_000m };
    private readonly List<FrostyButton> _denomButtons = new();

    private Label _lblBalance = null!;
    private Panel _topPanel = null!;
    private TextBox _txtCustomAmount = null!;
    private FrostyButton _btnTopUp = null!;
    private Label _lblSelectedAmount = null!;
    private decimal _selectedAmount = 100_000m;

    private List<TopUpRequestDto> _allRequests = new();

    public WalletForm(IWalletService walletService)
    {
        _walletService = walletService;

        Text = "Ví của tôi";
        _btnEdit.Visible = false;
        _btnDelete.Visible = false;
        _btnAdd.Visible = false;

        BuildTopPanel();

        Load += async (s, e) => await OnRefreshClickedAsync();
    }

    private void BuildTopPanel()
    {
        _topPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 210,
            Padding = new Padding(20, 14, 20, 10),
            BackColor = FrostyTheme.Page
        };
        var lblBalanceTitle = new Label
        {
            Dock = DockStyle.Top,
            Height = 20,
            Text = "Số dư hiện tại",
            Font = FrostyTheme.UiFont,
            ForeColor = FrostyTheme.TextMuted,
            BackColor = FrostyTheme.Page,
            TextAlign = ContentAlignment.MiddleLeft
        };

        _lblBalance = new Label
        {
            Dock = DockStyle.Top,
            // T10 Bước 3: chiều cao theo chiều cao font đo thực (không cắt dấu trên/dưới).
            Height = TextRenderer.MeasureText("0đ", new Font("Segoe UI", 26F, FontStyle.Bold), new Size(400, 0)).Height + 8,
            Text = "0đ",
            Font = new Font("Segoe UI", 26F, FontStyle.Bold),
            ForeColor = FrostyTheme.Lime,
            BackColor = FrostyTheme.Page,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = new Padding(0, 0, 0, 10)
        };

        // T10 Bước 3: căn cột giữa theo ContentColumnWidth (trừ thanh cuộn/trừ viền panel).
        _topPanel.Resize += (_, _) =>
        {
            var w = FrostyTheme.ContentColumnWidth(Math.Max(280, _topPanel.ClientSize.Width - 40));
            lblBalanceTitle.Width = w - 40;
            _lblBalance.Width = w - 40;
        };

        var lblTopUpTitle = new Label
        {
            Dock = DockStyle.Top,
            Height = 22,
            Text = "Nạp tiền vào ví",
            Font = FrostyTheme.HeaderFont,
            ForeColor = FrostyTheme.Text,
            BackColor = FrostyTheme.Page,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = new Padding(0, 4, 0, 8)
        };

        var denomRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 44,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = FrostyTheme.Page,
            Margin = new Padding(0, 0, 0, 8)
        };
        foreach (var amount in _denominations)
        {
            var btn = new FrostyButton
            {
                Text = $"{amount:N0}đ",
                Size = new Size(132, 40),
                Margin = new Padding(0, 0, 10, 0)
            };
            var captured = amount;
            btn.Click += (s, e) => SelectDenomination(captured);
            _denomButtons.Add(btn);
            denomRow.Controls.Add(btn);
        }

        _txtCustomAmount = new TextBox
        {
            Dock = DockStyle.Left,
            Width = 150,
            Height = 32,
            PlaceholderText = "Số khác…",
            BackColor = FrostyTheme.PanelSoft,
            ForeColor = FrostyTheme.Text,
            Font = FrostyTheme.UiFont,
            Margin = new Padding(0, 4, 10, 0)
        };
        _txtCustomAmount.TextChanged += (s, e) => OnCustomAmountChanged();

        _btnTopUp = new FrostyButton(primary: true, buy: true)
        {
            Text = "Nạp tiền",
            Dock = DockStyle.Left,
            Width = 150,
            Height = 40
        };
        _btnTopUp.Click += async (s, e) => await TopUpWithSelectedAmountAsync();

        _lblSelectedAmount = new Label
        {
            Dock = DockStyle.Left,
            Width = 260,
            Height = 40,
            Margin = new Padding(12, 0, 0, 0),
            Text = "Sẽ nạp: 100.000đ",
            Font = FrostyTheme.HeaderFont,
            ForeColor = FrostyTheme.TextMuted,
            BackColor = FrostyTheme.Page,
            TextAlign = ContentAlignment.MiddleLeft
        };

        var actionRow = new Panel { Dock = DockStyle.Top, Height = 44, BackColor = FrostyTheme.Page };
        actionRow.Controls.Add(_lblSelectedAmount);
        actionRow.Controls.Add(_btnTopUp);
        actionRow.Controls.Add(_txtCustomAmount);

        // Dock.Top xếp ngược thứ tự thêm: thêm từ dưới lên trên.
        _topPanel.Controls.Add(actionRow);
        _topPanel.Controls.Add(denomRow);
        _topPanel.Controls.Add(lblTopUpTitle);
        _topPanel.Controls.Add(_lblBalance);
        _topPanel.Controls.Add(lblBalanceTitle);

        Controls.Add(_topPanel);

        // Thứ tự docking: ToolStrip (Top) phải xử lý trước panel số dư (Top) và lưới (Fill sau cùng).
        Controls.SetChildIndex(_toolStrip, Controls.Count - 1);
        DarkScrollPanel.ApplyDarkScrollTheme(_grid);

        SelectDenomination(_selectedAmount);
    }

    private void SelectDenomination(decimal amount)
    {
        _selectedAmount = amount;
        foreach (var btn in _denomButtons)
        {
            var isSelected = decimal.TryParse(btn.Text.Replace("đ", "").Replace(".", ""), out var v) && v == amount;
            btn.BackColor = isSelected ? FrostyTheme.Accent : FrostyTheme.Panel;
            btn.ForeColor = isSelected ? Color.White : FrostyTheme.Text;
        }
        _txtCustomAmount.Text = string.Empty;
        UpdateSelectedLabel();
    }

    private void OnCustomAmountChanged()
    {
        var text = _txtCustomAmount.Text.Trim().Replace(".", "").Replace("đ", "");
        if (decimal.TryParse(text, out var amount) && amount > 0)
        {
            _selectedAmount = amount;
            foreach (var btn in _denomButtons)
                btn.BackColor = FrostyTheme.Panel;
            UpdateSelectedLabel();
        }
    }

    private void UpdateSelectedLabel()
    {
        _lblSelectedAmount.Text = $"Sẽ nạp: {_selectedAmount:N0}đ";
    }

    protected override void OnAddClicked()
    {
        // Không dùng — đã có nút Nạp tiền riêng ở panel trên.
    }

    protected override void OnEditClicked()
    {
        // Không dùng
    }

    protected override void OnDeleteClicked()
    {
        // Không dùng
    }

    protected override async Task OnRefreshClickedAsync()
    {
        await this.RunSafeAsync(async () =>
        {
            var wallet = await _walletService.GetMyWalletAsync();
            _lblBalance.Text = $"{wallet.Balance:N0}đ";

            var requests = await _walletService.GetMyTopUpRequestsAsync();
            _allRequests = requests.ToList();
            BindRequestsToGrid(_allRequests);
            SetCountLabel(_allRequests.Count);
        });
    }

    protected override void OnSearchChanged(string keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword))
        {
            BindRequestsToGrid(_allRequests);
            SetCountLabel(_allRequests.Count);
            return;
        }

        var filtered = _allRequests.Where(r =>
            (r.Status?.Contains(keyword, StringComparison.OrdinalIgnoreCase) ?? false) ||
            (r.PaymentMethod?.Contains(keyword, StringComparison.OrdinalIgnoreCase) ?? false) ||
            (r.RejectReason?.Contains(keyword, StringComparison.OrdinalIgnoreCase) ?? false)
        ).ToList();

        BindRequestsToGrid(filtered);
        SetCountLabel(filtered.Count);
    }

    private async Task TopUpWithSelectedAmountAsync()
    {
        var text = _txtCustomAmount.Text.Trim().Replace(".", "").Replace("đ", "");
        var amount = decimal.TryParse(text, out var custom) && custom > 0 ? custom : _selectedAmount;
        if (amount < 10_000m || amount > 50_000_000m)
        {
            MessageBox.Show("Số tiền nạp phải từ 10.000đ đến 50.000.000đ.", "Ví",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        await RunTopUpDialogAsync(amount);
    }

    private async Task RunTopUpDialogAsync(decimal presetAmount)
    {
        using var dialog = new Form
        {
            Text = "Nạp ví",
            ClientSize = new Size(360, 220),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            Font = new Font("Segoe UI", 9F)
        };

        var errorProvider = new ErrorProvider { BlinkStyle = ErrorBlinkStyle.NeverBlink };
        dialog.AutoValidate = AutoValidate.EnableAllowFocusChange;

        var lblAmount = new Label
        {
            Text = "Số tiền nạp:",
            Location = new Point(20, 20),
            Size = new Size(100, 25)
        };

        var txtAmount = new TextBox
        {
            Location = new Point(20, 50),
            Size = new Size(300, 25),
            Text = presetAmount.ToString("0")
        };
        txtAmount.Validating += (s, e) =>
        {
            var isValid = decimal.TryParse(txtAmount.Text, out var amt)
                && amt >= 10_000
                && amt <= 50_000_000;
            e.Cancel = !isValid;

            string msg;
            if (!decimal.TryParse(txtAmount.Text, out amt))
                msg = "Số tiền không hợp lệ.";
            else if (amt < 10_000)
                msg = "Số tiền nạp tối thiểu là 10,000.";
            else if (amt > 50_000_000)
                msg = "Số tiền nạp tối đa là 50,000,000.";
            else
                msg = string.Empty;

            errorProvider.SetError(txtAmount, isValid ? "" : msg);
        };

        var lblNote = new Label
        {
            Text = "(tối thiểu 10,000 — tối đa 50,000,000)",
            Location = new Point(20, 80),
            Size = new Size(300, 20),
            ForeColor = Color.Gray,
            Font = new Font("Segoe UI", 8F)
        };

        var lblMethod = new Label
        {
            Text = "Phương thức:",
            Location = new Point(20, 105),
            Size = new Size(100, 25)
        };

        var cboMethod = new ComboBox
        {
            Location = new Point(120, 105),
            Size = new Size(200, 25),
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        cboMethod.Items.AddRange(new object[] { "VNPay", "MoMo", "Bank Transfer" });
        cboMethod.SelectedIndex = 0;

        var btnOk = new Button
        {
            Text = "Xác nhận",
            Location = new Point(140, 145),
            Size = new Size(90, 30),
            DialogResult = DialogResult.OK
        };
        btnOk.Click += (s, e) =>
        {
            if (!decimal.TryParse(txtAmount.Text, out var amt)
                || amt < 10_000
                || amt > 50_000_000)
            {
                errorProvider.SetError(txtAmount, "Số tiền không hợp lệ (10,000 - 50,000,000).");
                dialog.DialogResult = DialogResult.None;
            }
        };

        var btnCancel = new Button
        {
            Text = "Hủy",
            Location = new Point(240, 145),
            Size = new Size(80, 30),
            DialogResult = DialogResult.Cancel
        };

        dialog.Controls.AddRange(new Control[]
        {
            lblAmount, txtAmount, lblNote, lblMethod, cboMethod, btnOk, btnCancel
        });
        dialog.AcceptButton = btnOk;
        dialog.CancelButton = btnCancel;
        dialog.FormClosed += (s, e) => errorProvider.Dispose();

        FrostyTheme.ApplyAll(dialog);

        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        if (!decimal.TryParse(txtAmount.Text, out var amount))
        {
            MessageBox.Show("Số tiền không hợp lệ.", "Lỗi",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        await this.RunSafeAsync(async () =>
        {
            var method = cboMethod.SelectedItem?.ToString();
            var result = await _walletService.CreateTopUpRequestAsync(
                amount,
                method,
                paymentReference: null);

            if (!result.IsSuccess)
            {
                MessageBox.Show(result.ErrorMessage ?? "Không thể tạo yêu cầu nạp.",
                    "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            MessageBox.Show(
                $"Đã tạo yêu cầu nạp {amount:N0} đ.\nVui lòng chờ Admin duyệt.",
                "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);

            await OnRefreshClickedAsync();
        });
    }

    private void BindRequestsToGrid(IReadOnlyList<TopUpRequestDto> requests)
    {
        _grid.DataSource = null;
        _grid.Columns.Clear();
        _grid.AutoGenerateColumns = false;

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Mã yêu cầu",
            DataPropertyName = "Id",
            FillWeight = 10
        });

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Số tiền",
            DataPropertyName = "Amount",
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
            HeaderText = "Phương thức",
            DataPropertyName = "PaymentMethod",
            FillWeight = 15
        });

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Ngày tạo",
            DataPropertyName = "CreatedAt",
            FillWeight = 20,
            DefaultCellStyle = new DataGridViewCellStyle { Format = "dd/MM/yyyy HH:mm" }
        });

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Lý do từ chối",
            DataPropertyName = "RejectReason",
            FillWeight = 25
        });

        _grid.DataSource = requests;
    }
}
