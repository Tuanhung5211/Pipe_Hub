using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Shared;

public partial class SupportForm
{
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
}
