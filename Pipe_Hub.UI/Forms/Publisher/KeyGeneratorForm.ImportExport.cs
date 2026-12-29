namespace Pipe_Hub.UI.Forms.Publisher;

public partial class KeyGeneratorForm
{
    private async Task ImportCsvAsync(int gameId, string filePath)
    {
        _activeCts = new CancellationTokenSource();
        var cts = _activeCts;

        SetUiBusy(true);

        try
        {
            var progress = new Progress<int>(v =>
            {
                if (IsDisposed) return;
                _progressBar.Value = Math.Clamp(v, 0, 100);
                _lblCount.Text = $"Đang import... {v}%";
            });

            var result = await Task.Run(async () =>
            {
                return await _importer.ImportAsync(gameId, filePath, progress, cts.Token);
            }, cts.Token);

            if (!result.IsSuccess)
            {
                MessageBox.Show(result.ErrorMessage ?? "Import thất bại.", "Lỗi",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            MessageBox.Show(
                $"Import xong!\n\nĐã thêm: {result.Data} key",
                "Kết quả Import", MessageBoxButtons.OK, MessageBoxIcon.Information);

            await OnRefreshClickedAsync();
        }
        catch (OperationCanceledException)
        {
            MessageBox.Show("Đã hủy import.", "Thông báo",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            SetCountLabel(_allKeys.Count);
        }
        finally
        {
            SetUiBusy(false);
            _activeCts?.Dispose();
            _activeCts = null;
        }
    }

    private async Task ExportCsvAsync()
    {
        var game = GetSelectedGame();
        if (game is null)
        {
            MessageBox.Show("Vui lòng chọn 1 game trước khi export.", "Thông báo",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var dialog = new SaveFileDialog
        {
            Title = "Lưu danh sách key ra CSV",
            Filter = "CSV Files (*.csv)|*.csv",
            FileName = $"{game.Title}_keys_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        _activeCts = new CancellationTokenSource();
        var cts = _activeCts;
        SetUiBusy(true);

        try
        {
            var progress = new Progress<int>(v =>
            {
                if (IsDisposed) return;
                _progressBar.Value = Math.Clamp(v, 0, 100);
            });

            var result = await Task.Run(async () =>
            {
                return await _exporter.ExportAsync(game.Id, dialog.FileName, null, progress, cts.Token);
            }, cts.Token);

            if (!result.IsSuccess)
            {
                MessageBox.Show(result.ErrorMessage ?? "Export thất bại.", "Lỗi",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            MessageBox.Show(
                $"Export xong!\n\nĐã ghi {result.Data} key vào:\n{dialog.FileName}",
                "Kết quả Export", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (OperationCanceledException)
        {
            MessageBox.Show("Đã hủy export.", "Thông báo",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        finally
        {
            SetUiBusy(false);
            _activeCts?.Dispose();
            _activeCts = null;
        }
    }

    private void SetUiBusy(bool busy)
    {
        foreach (ToolStripItem item in _toolStrip.Items)
        {
            if (item == _btnCancelImport || item == _progressBar) continue;
            item.Enabled = !busy;
        }
        _btnCancelImport.Visible = busy;
        _btnCancelImport.Enabled = busy;
        _progressBar.Visible = busy;
        if (busy) _progressBar.Value = 0;
    }

    private void ShowQrDialog(string keyValue, byte[] qrBytes)
    {
        using var dialog = new Form
        {
            Text = "QR Code",
            ClientSize = new Size(360, 420),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            Font = new Font("Segoe UI", 9F)
        };

        using var ms = new MemoryStream(qrBytes);
        var pic = new PictureBox
        {
            Image = Image.FromStream(ms),
            SizeMode = PictureBoxSizeMode.Zoom,
            Location = new Point(30, 20),
            Size = new Size(300, 300),
            BorderStyle = BorderStyle.FixedSingle
        };

        var lblKey = new Label
        {
            Text = keyValue,
            Location = new Point(30, 330),
            Size = new Size(300, 40),
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Consolas", 11F, FontStyle.Bold)
        };

        var btnClose = new Button
        {
            Text = "Đóng",
            DialogResult = DialogResult.OK,
            Location = new Point(140, 380),
            Size = new Size(80, 30)
        };

        dialog.Controls.AddRange(new Control[] { pic, lblKey, btnClose });
        dialog.AcceptButton = btnClose;
        dialog.CancelButton = btnClose;
        dialog.ShowDialog(this);
    }
}
