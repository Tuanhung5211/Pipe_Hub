using System.ComponentModel;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Publisher;

/// <summary>
/// Studio Editor thêm mới / chỉnh sửa game dành cho Publisher.
/// existingGame == null -> chế độ Thêm mới; existingGame != null -> chế độ Sửa.
/// </summary>
public partial class GameEditForm : Form
{
    private static readonly string[] AllowedImageExtensions =
    {
        ".jpg", ".jpeg", ".png", ".bmp", ".gif"
    };

    private readonly IGameService _gameService;
    private readonly GameDto? _existingGame;
    private readonly bool _isEdit;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal int? SavedGameId { get; private set; }

    private ErrorProvider _errorProvider = null!;
    private DarkScrollPanel _scrollPanel = null!;
    private TableLayoutPanel _rootContent = null!;

    // Header
    private Label _lblBreadcrumb = null!;
    private TextBox _txtTitle = null!;
    private DarkChoiceBox _cboStatus = null!;
    private Button _btnSave = null!;
    private Button _btnCancel = null!;

    // Media & Sidebar
    private PictureBox _picMediaPreview = null!;
    private Label _lblMediaEmpty = null!;
    private FlowLayoutPanel _flpThumbnails = null!;
    private Button _btnAddMedia = null!;
    private readonly List<string> _mediaPaths = new();
    private int _selectedMediaIndex = -1;

    private Panel _pnlCoverDrop = null!;
    private PictureBox _picCover = null!;
    private Label _lblCoverHint = null!;
    private Button _btnClearCover = null!;
    private string? _selectedCoverPath;

    private TextBox _txtShortDesc = null!;
    private TextBox _txtReleaseDate = null!;
    private TextBox _txtDeveloper = null!;
    private TextBox _txtPublisher = null!;
    private FlowLayoutPanel _flpTags = null!;
    private Button _btnAddTag = null!;
    private readonly List<string> _tags = new();

    // Pricing
    private NumericUpDown _nudPrice = null!;
    private TextBox _txtSalePrice = null!;

    // About this game
    private TextBox _txtDescription = null!;

    // System requirements
    private readonly Dictionary<string, (CheckBox Toggle, Panel MinRow, TextBox MinBox, Panel RecRow, TextBox RecBox)> _reqFields = new();

    public GameEditForm(IGameService gameService, GameDto? existingGame = null)
    {
        _gameService = gameService;
        _existingGame = existingGame;
        _isEdit = existingGame is not null;

        InitializeComponents();
        FrostyTheme.ApplyAll(this);
        ApplyStudioStyling();
        LoadExistingData();
    }

    private void InitializeComponents()
    {
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoValidate = AutoValidate.EnableAllowFocusChange;

        Text = _isEdit ? "Pipe Hub — Sửa game (Studio Editor)" : "Pipe Hub — Thêm game (Studio Editor)";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
        MinimizeBox = false;
        ClientSize = new Size(1180, 760);
        MinimumSize = new Size(920, 620);
        BackColor = FrostyTheme.Page;
        ForeColor = FrostyTheme.Text;
        Font = FrostyTheme.UiFont;

        _errorProvider = new ErrorProvider { BlinkStyle = ErrorBlinkStyle.NeverBlink };

        var header = BuildHeaderPanel();

        _scrollPanel = new DarkScrollPanel
        {
            Dock = DockStyle.Fill,
            BackColor = FrostyTheme.Page,
            Padding = new Padding(20, 12, 20, 24)
        };

        _rootContent = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            BackColor = FrostyTheme.Page,
            Margin = new Padding(0),
            Padding = new Padding(0, 0, 0, 16)
        };
        _rootContent.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        _rootContent.Controls.Add(BuildTopHeroSection());
        _rootContent.Controls.Add(BuildPricingSection());
        _rootContent.Controls.Add(BuildAboutSection());
        _rootContent.Controls.Add(BuildSystemRequirementsSection());

        _scrollPanel.Content.Controls.Add(_rootContent);

        Controls.Add(_scrollPanel);
        Controls.Add(header);

        CancelButton = _btnCancel;
    }

    private void LoadExistingData()
    {
        if (_existingGame is null)
        {
            _cboStatus.SelectedIndex = 0;
            return;
        }

        _txtTitle.Text = _existingGame.Title;
        _txtDescription.Text = _existingGame.Description ?? string.Empty;
        _nudPrice.Value = Math.Clamp(_existingGame.Price, _nudPrice.Minimum, _nudPrice.Maximum);

        if (_existingGame.SalePrice.HasValue && _existingGame.SalePrice.Value > 0)
        {
            _txtSalePrice.Text = ((long)_existingGame.SalePrice.Value).ToString();
        }

        _cboStatus.SelectedIndex = _existingGame.Status switch
        {
            "Pending" => 1,
            "Approved" => 2,
            "Rejected" => 3,
            _ => 0
        };

        if (!string.IsNullOrWhiteSpace(_existingGame.ReleaseDate))
            _txtReleaseDate.Text = _existingGame.ReleaseDate;

        if (!string.IsNullOrWhiteSpace(_existingGame.PublisherName))
            _txtPublisher.Text = _existingGame.PublisherName;

        if (!string.IsNullOrWhiteSpace(_existingGame.CoverImagePath) && File.Exists(_existingGame.CoverImagePath))
            SetCoverImage(_existingGame.CoverImagePath);

        foreach (var tag in _existingGame.TagNames.Take(10))
            AddTagChip(tag);
    }

    private void TxtTitle_Validating(object? sender, CancelEventArgs e)
    {
        var title = _txtTitle.Text.Trim();
        e.Cancel = !_errorProvider.Check(_txtTitle,
            !string.IsNullOrWhiteSpace(title),
            "Vui lòng nhập tên game.");
    }

    private void NudPrice_Validating(object? sender, CancelEventArgs e)
    {
        e.Cancel = !_errorProvider.Check(_nudPrice,
            _nudPrice.Value >= 0,
            "Giá không được âm.");
    }

    private async void BtnSave_Click(object? sender, EventArgs e)
    {
        var title = _txtTitle.Text.Trim();
        if (string.IsNullOrWhiteSpace(title))
        {
            _errorProvider.SetError(_txtTitle, "Vui lòng nhập tên game.");
            MessageBox.Show(this, "Vui lòng nhập tên game.", "Thông báo",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _txtTitle.Focus();
            return;
        }
        _errorProvider.SetError(_txtTitle, string.Empty);

        if (!ValidateChildren()) return;

        var price = _nudPrice.Value;
        var description = _txtDescription.Text.Trim();
        if (string.IsNullOrWhiteSpace(description))
            description = _txtShortDesc.Text.Trim();

        decimal? salePrice = null;
        var rawSale = _txtSalePrice.Text.Trim();
        if (!string.IsNullOrEmpty(rawSale))
        {
            if (!decimal.TryParse(rawSale, out var parsedSale) || parsedSale <= 0 || parsedSale >= price)
            {
                MessageBox.Show(this, "Giá khuyến mãi phải là số dương và nhỏ hơn giá gốc.", "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtSalePrice.Focus();
                return;
            }
            salePrice = parsedSale;
        }

        await this.RunSafeAsync(async () =>
        {
            try
            {
                _btnSave.Enabled = false;
                _btnSave.Text = "Đang lưu...";

                var result = _isEdit
                    ? await _gameService.UpdateAsync(_existingGame!.Id, title, price, description)
                    : await _gameService.CreateAsync(title, price, description);

                if (!result.IsSuccess || result.Data is null)
                {
                    MessageBox.Show(this, result.ErrorMessage ?? "Lưu game thất bại.", "Thông báo",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                int gameId = result.Data.Id;

                if (salePrice.HasValue)
                {
                    var pricingRes = await _gameService.UpdatePricingAsync(
                        gameId, price, salePrice, DateTime.UtcNow, DateTime.UtcNow.AddDays(30));
                    if (!pricingRes.IsSuccess)
                    {
                        MessageBox.Show(this, pricingRes.ErrorMessage ?? "Cập nhật giá khuyến mãi thất bại.", "Thông báo",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                }

                if (!string.IsNullOrWhiteSpace(_selectedCoverPath) && File.Exists(_selectedCoverPath))
                {
                    var coverRes = await _gameService.UpdateStorePageAsync(gameId, description, _selectedCoverPath);
                    if (!coverRes.IsSuccess)
                    {
                        MessageBox.Show(this, coverRes.ErrorMessage ?? "Lưu ảnh bìa thất bại.", "Thông báo",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                }

                SavedGameId = gameId;
                DialogResult = DialogResult.OK;
                if (!Modal) Close();
            }
            finally
            {
                _btnSave.Enabled = true;
                _btnSave.Text = "✓  Lưu Game";
            }
        });
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        AutoValidate = AutoValidate.Disable;
        base.OnFormClosing(e);
    }
}
