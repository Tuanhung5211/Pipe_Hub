using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

public partial class WalletForm
{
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
}
