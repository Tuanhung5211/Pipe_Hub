using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.BLL.Security;
using Pipe_Hub.UI.Forms.Base;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Publisher;

/// <summary>
/// Form quản lý GameKey cho Publisher:
/// - Sinh key ngẫu nhiên (NumericUpDown)
/// - Import CSV (Task.Run + ProgressBar + CancellationToken)
/// - Export CSV (SaveFileDialog + Task.Run + ProgressBar)
/// - Xem QR của key (QRCoder)
/// </summary>
public partial class KeyGeneratorForm : BaseCrudForm
{
    private readonly IKeyService _keyService;
    private readonly IGameService _gameService;
    private readonly ICsvKeyImporter _importer;
    private readonly ICsvKeyExporter _exporter;
    private readonly CurrentUserContext _currentUser;

    private readonly ToolStripComboBox _cboGames;
    private readonly ToolStripButton _btnCancelImport;
    private readonly ToolStripProgressBar _progressBar;
    private readonly ToolStripButton _btnExport;

    private List<GameKeyDto> _allKeys = new();
    private bool _loadingGames;
    private CancellationTokenSource? _activeCts;

    public KeyGeneratorForm(
        IKeyService keyService,
        IGameService gameService,
        ICsvKeyImporter importer,
        ICsvKeyExporter exporter,
        CurrentUserContext currentUser)
    {
        _keyService = keyService;
        _gameService = gameService;
        _importer = importer;
        _exporter = exporter;
        _currentUser = currentUser;

        Text = "Sinh key";
        _btnAdd.Text = "Sinh key ngẫu nhiên";
        _btnEdit.Text = "Import CSV";
        _btnDelete.Text = "Xem QR";

        _cboGames = new ToolStripComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 220
        };
        _cboGames.ComboBox.SelectedIndexChanged += async (s, e) =>
        {
            if (_loadingGames) return;
            await OnRefreshClickedAsync();
        };

        _btnCancelImport = new ToolStripButton("Hủy Import")
        {
            DisplayStyle = ToolStripItemDisplayStyle.Text,
            Visible = false
        };
        _btnCancelImport.Click += (s, e) => _activeCts?.Cancel();

        _progressBar = new ToolStripProgressBar
        {
            Width = 200,
            Style = ProgressBarStyle.Continuous,
            Visible = false
        };

        _btnExport = new ToolStripButton("Export CSV")
        {
            DisplayStyle = ToolStripItemDisplayStyle.Text
        };
        _btnExport.Click += async (s, e) => await ExportCsvAsync();

        // Chèn vào ToolStrip: Game combo + nút Export + Hủy + ProgressBar
        _toolStrip.InsertBefore(_btnAdd, new ToolStripLabel("Game:"), _cboGames);
        _toolStrip.AddSeparator();
        _toolStrip.Items.AddRange(new ToolStripItem[] { _btnExport, _btnCancelImport, _progressBar });

        Load += async (s, e) => await LoadGamesAsync();
    }

    private async Task LoadGamesAsync()
    {
        await this.RunSafeAsync(async () =>
        {
            if (_currentUser.UserId is not int publisherId)
            {
                MessageBox.Show("Bạn chưa đăng nhập.", "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var games = await _gameService.GetByPublisherAsync(publisherId);

            _loadingGames = true;
            try
            {
                _cboGames.ComboBox.DataSource = games.ToList();
                _cboGames.ComboBox.DisplayMember = "Title";
                _cboGames.ComboBox.ValueMember = "Id";
            }
            finally
            {
                _loadingGames = false;
            }

            await OnRefreshClickedAsync();
        });
    }

    protected override async void OnAddClicked()
    {
        var game = GetSelectedGame();
        if (game is null)
        {
            MessageBox.Show("Vui lòng chọn 1 game.", "Thông báo",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        int count = Shared.DecisionDialog.KeyCount(this, game.Title);
        if (count <= 0) return;

        await this.RunSafeAsync(async () =>
        {
            var result = await _keyService.GenerateKeysAsync(game.Id, count);
            if (!result.IsSuccess)
            {
                MessageBox.Show(result.ErrorMessage ?? "Sinh key thất bại.", "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            MessageBox.Show($"Đã sinh {result.Data!.Count} key cho game '{game.Title}'.",
                "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
            await OnRefreshClickedAsync();
        });
    }

    protected override async void OnEditClicked()
    {
        var game = GetSelectedGame();
        if (game is null)
        {
            MessageBox.Show("Vui lòng chọn 1 game trước khi import.", "Thông báo",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var dialog = new OpenFileDialog
        {
            Title = "Chọn file CSV chứa danh sách key",
            Filter = "CSV Files (*.csv)|*.csv|All Files (*.*)|*.*",
            FilterIndex = 1,
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        await ImportCsvAsync(game.Id, dialog.FileName);
    }

    protected override async void OnDeleteClicked()
    {
        var selected = GetSelectedKey();
        if (selected is null)
        {
            MessageBox.Show("Vui lòng chọn 1 key để xem QR.", "Thông báo",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        await this.RunSafeAsync(async () =>
        {
            var qrBytes = await _keyService.GenerateQrCodeAsync(selected.Id);
            ShowQrDialog(selected.Key, qrBytes);
        });
    }

    protected override async Task OnRefreshClickedAsync()
    {
        await this.RunSafeAsync(async () =>
        {
            var game = GetSelectedGame();
            if (game is null)
            {
                _allKeys = new List<GameKeyDto>();
                BindToGrid(_allKeys);
                SetCountLabel(0);
                return;
            }

            var keys = await _keyService.GetKeysByGameAsync(game.Id);
            _allKeys = keys.ToList();
            BindToGrid(_allKeys);
            SetCountLabel(_allKeys.Count);
        });
    }

    protected override void OnSearchChanged(string keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword))
        {
            BindToGrid(_allKeys);
            SetCountLabel(_allKeys.Count);
            return;
        }

        var filtered = _allKeys.Where(k =>
            k.Key.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
            k.Status.Contains(keyword, StringComparison.OrdinalIgnoreCase)
        ).ToList();

        BindToGrid(filtered);
        SetCountLabel(filtered.Count);
    }

    private void BindToGrid(List<GameKeyDto> keys)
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
            HeaderText = "Key",
            DataPropertyName = "Key",
            FillWeight = 40,
            DefaultCellStyle = new DataGridViewCellStyle { Font = new Font("Consolas", 9F) }
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Trạng thái",
            DataPropertyName = "Status",
            FillWeight = 15
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Kích hoạt lúc",
            DataPropertyName = "ActivatedAt",
            FillWeight = 20,
            DefaultCellStyle = new DataGridViewCellStyle { Format = "dd/MM/yyyy HH:mm" }
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Ngày tạo",
            DataPropertyName = "CreatedAt",
            FillWeight = 20,
            DefaultCellStyle = new DataGridViewCellStyle { Format = "dd/MM/yyyy HH:mm" }
        });

        _grid.DataSource = new SortableBindingList<GameKeyDto>(keys);
    }

    private GameDto? GetSelectedGame()
        => _cboGames.ComboBox.SelectedItem as GameDto;

    private GameKeyDto? GetSelectedKey()
    {
        if (_grid.SelectedRows.Count == 0) return null;
        var idCell = _grid.SelectedRows[0].Cells["colId"].Value;
        if (idCell is null) return null;
        var id = (int)idCell;
        return _allKeys.FirstOrDefault(k => k.Id == id);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _activeCts?.Cancel();
            _activeCts?.Dispose();
        }
        base.Dispose(disposing);
    }
}
