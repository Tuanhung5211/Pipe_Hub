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
    private readonly List<Button> _denomButtons = new();

    private Label _lblBalance = null!;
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
        Load += (_, _) => WorkspaceStyle.PlayerHistory(_grid);

        Load += async (s, e) => await OnRefreshClickedAsync();
    }

    private void BuildTopPanel()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Top, Height = 166, ColumnCount = 2, RowCount = 1,
            BackColor = FrostyTheme.Panel, Padding = new Padding(0, 0, 0, 14), Tag = FrostyTheme.StoreStyled
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 68));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var balance = new BufferedPanel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 12, 0),
            Padding = new Padding(20, 16, 12, 12), BackColor = FrostyTheme.SearchGlow };
        _lblBalance = new Label { Dock = DockStyle.Fill, Font = FrostyTheme.StoreText(DeviceDpi).ChartTitle,
            ForeColor = FrostyTheme.Lime, Text = "—", AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
        balance.Controls.Add(_lblBalance);
        balance.Controls.Add(new Label { Text = "Số dư hiện tại", Dock = DockStyle.Top, Height = 28,
            Font = FrostyTheme.HeaderFont, ForeColor = FrostyTheme.Text });
        layout.Controls.Add(balance, 0, 0);

        var options = new TableLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = FrostyTheme.PanelSoft,
            Padding = new Padding(12, 10, 12, 10), ColumnCount = 4, RowCount = 3 };
        for (int i = 0; i < 4; i++) options.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        options.RowStyles.Add(new RowStyle(SizeType.Percent, 24));
        options.RowStyles.Add(new RowStyle(SizeType.Percent, 38));
        options.RowStyles.Add(new RowStyle(SizeType.Percent, 38));
        var title = new Label { Text = "Nạp tiền vào ví", Font = FrostyTheme.HeaderFont,
            Dock = DockStyle.Fill, ForeColor = FrostyTheme.StoreWhite, TextAlign = ContentAlignment.MiddleLeft };
        options.Controls.Add(title, 0, 0);
        options.SetColumnSpan(title, 4);
        foreach (var amount in _denominations)
        {
            var btn = new Button { Text = FrostyTheme.FormatPrice(amount), Dock = DockStyle.Fill,
                Tag = amount, Cursor = Cursors.Hand, FlatStyle = FlatStyle.Flat, Font = FrostyTheme.HeaderFont };
            btn.Click += (_, _) => SelectDenomination(amount);
            options.Controls.Add(btn, _denomButtons.Count, 1);
            _denomButtons.Add(btn);
        }
        _txtCustomAmount = new TextBox { Anchor = AnchorStyles.Left | AnchorStyles.Right, PlaceholderText = "Số khác…",
            BorderStyle = BorderStyle.FixedSingle, BackColor = FrostyTheme.StoreSearch, ForeColor = FrostyTheme.StoreWhite,
            Font = FrostyTheme.BodyFont };
        _txtCustomAmount.TextChanged += (_, _) => OnCustomAmountChanged();
        _lblSelectedAmount = new Label { Dock = DockStyle.Fill, ForeColor = FrostyTheme.Text,
            Font = FrostyTheme.HeaderFont, TextAlign = ContentAlignment.MiddleCenter, AutoEllipsis = true };
        _btnTopUp = new FrostyButton(primary: true, buy: true) { Text = "Nạp tiền", Dock = DockStyle.Fill };
        _btnTopUp.Click += async (_, _) => await TopUpWithSelectedAmountAsync();
        options.Controls.Add(_txtCustomAmount, 0, 2);
        options.Controls.Add(_lblSelectedAmount, 1, 2);
        options.SetColumnSpan(_lblSelectedAmount, 2);
        options.Controls.Add(_btnTopUp, 3, 2);
        layout.Controls.Add(options, 1, 0);
        Controls.Add(layout);
        Load += (_, _) => WorkspaceStyle.Table(this, Text, _toolStrip, _grid, "yêu cầu nạp",
            "Tìm trạng thái, phương thức", "Không có yêu cầu nạp tiền phù hợp");
        SelectDenomination(_selectedAmount);
    }

    private void SelectDenomination(decimal amount)
    {
        _txtCustomAmount.Clear();
        _selectedAmount = amount;
        HighlightDenomination(amount);
        UpdateSelectedLabel();
    }

    private void HighlightDenomination(decimal? amount)
    {
        foreach (var button in _denomButtons)
        {
            bool selected = button.Tag is decimal value && value == amount;
            button.BackColor = selected ? FrostyTheme.StoreTab : FrostyTheme.StoreSearch;
            button.FlatAppearance.BorderColor = selected ? FrostyTheme.Accent : FrostyTheme.Border;
            button.ForeColor = selected ? FrostyTheme.StoreWhite : FrostyTheme.Text;
        }
    }

    private void OnCustomAmountChanged()
    {
        var text = _txtCustomAmount.Text.Trim().Replace(".", "").Replace("đ", "");
        bool valid = decimal.TryParse(text, out var amount) && amount > 0;
        _selectedAmount = valid ? amount : 0;
        HighlightDenomination(null);
        UpdateSelectedLabel();
    }

    private void UpdateSelectedLabel()
    {
        _btnTopUp.Enabled = _selectedAmount is >= 10_000m and <= 50_000_000m;
        _lblSelectedAmount.Text = _btnTopUp.Enabled ? $"Sẽ nạp: {FrostyTheme.FormatPrice(_selectedAmount)}"
            : "Nhập từ 10.000đ đến 50.000.000đ";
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
            if (IsDisposed) return;
            _lblBalance.Text = $"{wallet.Balance:N0}đ";

            var requests = await _walletService.GetMyTopUpRequestsAsync();
            if (IsDisposed) return;
            _allRequests = requests.ToList();
            OnSearchChanged(_txtSearch.Text);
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

        var term = StoreSearch.Normalize(keyword);
        var filtered = _allRequests.Where(r => StoreSearch.Normalize(
            $"{r.Id} {r.Status} {WorkspaceStyle.StatusText(r.Status)} {r.PaymentMethod} {r.RejectReason}").Contains(term)).ToList();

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
            Font = FrostyTheme.UiFont,
            AutoScaleDimensions = new SizeF(96, 96),
            AutoScaleMode = AutoScaleMode.Dpi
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
            Text = "Từ 10.000đ đến 50.000.000đ",
            Location = new Point(20, 80),
            Size = new Size(300, 20),
            ForeColor = FrostyTheme.TextMuted,
            Font = FrostyTheme.CaptionFont
        };

        var lblMethod = new Label
        {
            Text = "Phương thức:",
            Location = new Point(20, 105),
            Size = new Size(100, 25)
        };

        var cboMethod = new DarkChoiceBox
        {
            Location = new Point(120, 105),
            Size = new Size(200, 25),
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        cboMethod.Items.AddRange(new object[] { "VNPay", "MoMo", "Bank Transfer" });
        cboMethod.SelectedIndex = 0;

        var btnOk = new FrostyButton(secondary: true)
        {
            Text = "Xác nhận",
            Location = new Point(108, 153),
            Size = new Size(116, 36),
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

        var btnCancel = new FrostyButton
        {
            Text = "Hủy",
            Location = new Point(236, 153),
            Size = new Size(84, 36),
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
        DarkScrollPanel.ApplyDarkScrollTheme(cboMethod);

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
            HeaderText = "Mã nạp",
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

        _grid.DataSource = new SortableBindingList<TopUpRequestDto>(requests.ToList());
    }
}
