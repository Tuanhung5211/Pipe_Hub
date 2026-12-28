using System.ComponentModel;
using System.Drawing.Drawing2D;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Publisher;

/// <summary>
/// Studio Editor thêm mới / chỉnh sửa game dành cho Publisher.
/// existingGame == null -> chế độ Thêm mới; existingGame != null -> chế độ Sửa.
/// </summary>
public class GameEditForm : Form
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

    private Control BuildHeaderPanel()
    {
        var header = new Panel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = FrostyTheme.Page,
            Padding = new Padding(20, 12, 20, 10)
        };

        var stack = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            BackColor = FrostyTheme.Page
        };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        _lblBreadcrumb = new Label
        {
            Text = _isEdit ? "All Games > Edit Game > Studio Editor" : "All Games > New Release > Studio Editor",
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 6)
        };
        stack.Controls.Add(_lblBreadcrumb);

        var titleRow = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            BackColor = FrostyTheme.Page,
            Margin = new Padding(0)
        };
        titleRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        titleRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var titleBoxHost = new Panel
        {
            Dock = DockStyle.Fill,
            Height = 44,
            BackColor = FrostyTheme.PanelSoft,
            Padding = new Padding(12, 8, 12, 6),
            Margin = new Padding(0, 0, 14, 0)
        };
        titleBoxHost.Paint += (_, e) => PaintDashedBorder(e.Graphics, titleBoxHost.ClientRectangle, FrostyTheme.Border);

        _txtTitle = new TextBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            MaxLength = 200,
            PlaceholderText = "Nhập tên game (ví dụ: Dressmaker)..."
        };
        _txtTitle.Validating += TxtTitle_Validating;
        titleBoxHost.Controls.Add(_txtTitle);
        titleRow.Controls.Add(titleBoxHost, 0, 0);

        var actions = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(0, 4, 0, 0),
            BackColor = FrostyTheme.Page
        };

        _cboStatus = new DarkChoiceBox
        {
            Width = 175,
            DropDownStyle = ComboBoxStyle.DropDownList,
            DarkFrame = true,
            Margin = new Padding(0, 2, 8, 0),
            Enabled = false
        };
        _cboStatus.Items.AddRange(new object[]
        {
            "Draft (Bản nháp)",
            "Pending (Chờ duyệt)",
            "Approved (Hiển thị)",
            "Rejected (Từ chối)"
        });
        _cboStatus.SelectedIndex = 0;

        _btnSave = new Button
        {
            Text = "✓  Lưu Game",
            Size = new Size(124, 34),
            Margin = new Padding(0, 0, 8, 0),
            Cursor = Cursors.Hand
        };
        _btnSave.Click += BtnSave_Click;

        _btnCancel = new Button
        {
            Text = "Hủy",
            Size = new Size(76, 34),
            Margin = new Padding(0),
            Cursor = Cursors.Hand
        };
        _btnCancel.Click += (_, _) => Close();

        actions.Controls.Add(_cboStatus);
        actions.Controls.Add(_btnSave);
        actions.Controls.Add(_btnCancel);
        titleRow.Controls.Add(actions, 1, 0);

        stack.Controls.Add(titleRow);
        header.Controls.Add(stack);
        return header;
    }

    private Control BuildTopHeroSection()
    {
        var heroGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            BackColor = FrostyTheme.Page,
            Margin = new Padding(0, 0, 0, 14)
        };
        heroGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65F));
        heroGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35F));

        // Cột trái: Media preview + dải thumbnail
        var leftCol = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            BackColor = FrostyTheme.Page,
            Margin = new Padding(0, 0, 14, 0)
        };
        leftCol.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        var previewHost = new Panel
        {
            Dock = DockStyle.Top,
            Height = 400,
            BackColor = FrostyTheme.StorePrice,
            Margin = new Padding(0, 0, 0, 10)
        };

        _picMediaPreview = new PictureBox
        {
            Dock = DockStyle.Fill,
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = FrostyTheme.StorePrice,
            Visible = false
        };

        _lblMediaEmpty = new Label
        {
            Dock = DockStyle.Fill,
            Text = "🎬\r\nChưa có video hoặc ảnh. Nhấn dấu + bên dưới để thêm.",
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = FrostyTheme.StorePrice,
            Cursor = Cursors.Hand
        };
        _lblMediaEmpty.Click += (_, _) => AddMediaFromDialog();

        previewHost.Controls.Add(_picMediaPreview);
        previewHost.Controls.Add(_lblMediaEmpty);
        leftCol.Controls.Add(previewHost);

        _flpThumbnails = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            BackColor = FrostyTheme.Page,
            Margin = new Padding(0)
        };

        _btnAddMedia = new Button
        {
            Text = "+",
            Size = new Size(88, 52),
            Margin = new Padding(0, 0, 8, 6),
            Cursor = Cursors.Hand
        };
        _btnAddMedia.Paint += (_, e) => PaintDashedBorder(e.Graphics, _btnAddMedia.ClientRectangle, FrostyTheme.Border);
        _btnAddMedia.Click += (_, _) => AddMediaFromDialog();
        _flpThumbnails.Controls.Add(_btnAddMedia);

        leftCol.Controls.Add(_flpThumbnails);
        heroGrid.Controls.Add(leftCol, 0, 0);

        // Cột phải: Ảnh bìa, mô tả ngắn, metadata, tags
        var rightCard = new Panel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = FrostyTheme.PanelSoft,
            Padding = new Padding(14),
            Margin = new Padding(0)
        };
        rightCard.Paint += (_, e) => PaintSolidBorder(e.Graphics, rightCard.ClientRectangle, FrostyTheme.Border);

        var rightStack = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            BackColor = FrostyTheme.PanelSoft
        };
        rightStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        _pnlCoverDrop = new Panel
        {
            Dock = DockStyle.Top,
            Height = 164,
            BackColor = FrostyTheme.DetailBackdrop,
            AllowDrop = true,
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 0, 10)
        };
        _pnlCoverDrop.Paint += (_, e) => PaintDashedBorder(e.Graphics, _pnlCoverDrop.ClientRectangle, FrostyTheme.Border);
        _pnlCoverDrop.DragEnter += Cover_DragEnter;
        _pnlCoverDrop.DragDrop += Cover_DragDrop;
        _pnlCoverDrop.Click += (_, _) => BrowseCoverImage();

        _picCover = new PictureBox
        {
            Dock = DockStyle.Fill,
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = FrostyTheme.DetailBackdrop,
            Visible = false,
            Cursor = Cursors.Hand
        };
        _picCover.Click += (_, _) => BrowseCoverImage();

        _lblCoverHint = new Label
        {
            Dock = DockStyle.Fill,
            Text = "+\r\nThêm ảnh bìa",
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = Color.Transparent,
            Cursor = Cursors.Hand
        };
        _lblCoverHint.Click += (_, _) => BrowseCoverImage();

        _btnClearCover = new Button
        {
            Text = "×",
            Size = new Size(24, 24),
            Location = new Point(_pnlCoverDrop.Width - 28, 4),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Visible = false,
            Cursor = Cursors.Hand
        };
        _btnClearCover.Click += (_, _) => ClearCoverImage();

        _pnlCoverDrop.Controls.Add(_btnClearCover);
        _pnlCoverDrop.Controls.Add(_picCover);
        _pnlCoverDrop.Controls.Add(_lblCoverHint);
        rightStack.Controls.Add(_pnlCoverDrop);

        _txtShortDesc = new TextBox
        {
            Dock = DockStyle.Top,
            Height = 72,
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            MaxLength = 500,
            PlaceholderText = "Mô tả ngắn gọn về game (hiển thị ngay dưới ảnh bìa)...",
            Margin = new Padding(0, 0, 0, 10)
        };
        DarkScrollPanel.ApplyDarkScrollTheme(_txtShortDesc);
        rightStack.Controls.Add(_txtShortDesc);

        var metaTable = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            BackColor = FrostyTheme.PanelSoft,
            Margin = new Padding(0, 0, 0, 10)
        };
        metaTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 112));
        metaTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        _txtReleaseDate = AddMetaRow(metaTable, 0, "RELEASE DATE:", "VD: 21 Sep, 2026");
        _txtDeveloper = AddMetaRow(metaTable, 1, "DEVELOPER:", "Tên studio phát triển");
        _txtPublisher = AddMetaRow(metaTable, 2, "PUBLISHER:", "Nhà phát hành");
        rightStack.Controls.Add(metaTable);

        var lblTagsTitle = new Label
        {
            Text = "Popular user-defined tags for this product:",
            AutoSize = true,
            Margin = new Padding(0, 2, 0, 6)
        };
        rightStack.Controls.Add(lblTagsTitle);

        _flpTags = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            BackColor = FrostyTheme.PanelSoft,
            Margin = new Padding(0)
        };

        _btnAddTag = new Button
        {
            Text = "+",
            Size = new Size(28, 24),
            Margin = new Padding(0, 0, 4, 4),
            Cursor = Cursors.Hand
        };
        _btnAddTag.Click += (_, _) => AddTagPrompt();
        _flpTags.Controls.Add(_btnAddTag);
        rightStack.Controls.Add(_flpTags);

        rightCard.Controls.Add(rightStack);
        heroGrid.Controls.Add(rightCard, 1, 0);

        return heroGrid;
    }

    private TextBox AddMetaRow(TableLayoutPanel table, int row, string caption, string placeholder)
    {
        var lbl = new Label
        {
            Text = caption,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Tag = "muted-label",
            Margin = new Padding(0, 3, 6, 3)
        };
        var box = new TextBox
        {
            Dock = DockStyle.Fill,
            PlaceholderText = placeholder,
            Margin = new Padding(0, 3, 0, 3)
        };
        table.Controls.Add(lbl, 0, row);
        table.Controls.Add(box, 1, row);
        return box;
    }

    private Control BuildPricingSection()
    {
        var card = new Panel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = FrostyTheme.PanelSoft,
            Padding = new Padding(16, 12, 16, 12),
            Margin = new Padding(0, 0, 0, 16)
        };
        card.Paint += (_, e) => PaintSolidBorder(e.Graphics, card.ClientRectangle, FrostyTheme.Border);

        var row = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            BackColor = FrostyTheme.PanelSoft
        };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var leftInfo = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            BackColor = FrostyTheme.PanelSoft
        };
        leftInfo.Controls.Add(new Label
        {
            Text = "Cấu hình giá bán",
            AutoSize = true,
            Tag = "section-title",
            Margin = new Padding(0, 0, 0, 2)
        });
        leftInfo.Controls.Add(new Label
        {
            Text = "Nhập giá gốc và giá khuyến mãi (nếu có)",
            AutoSize = true,
            Tag = "muted-label",
            Margin = new Padding(0)
        });
        row.Controls.Add(leftInfo, 0, 0);

        var rightInputs = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = FrostyTheme.PanelSoft,
            Margin = new Padding(12, 6, 0, 0)
        };

        var lblPrice = new Label
        {
            Text = "Giá (đ)",
            AutoSize = true,
            Tag = "accent-label",
            Margin = new Padding(0, 5, 8, 0)
        };

        _nudPrice = new NumericUpDown
        {
            Width = 128,
            Minimum = 0,
            Maximum = 1_000_000_000,
            DecimalPlaces = 0,
            ThousandsSeparator = true,
            Margin = new Padding(0, 2, 16, 0)
        };
        _nudPrice.Validating += NudPrice_Validating;

        var lblSale = new Label
        {
            Text = "Giá khuyến mãi (đ)",
            AutoSize = true,
            Tag = "sale-label",
            Margin = new Padding(0, 5, 8, 0)
        };

        _txtSalePrice = new TextBox
        {
            Width = 148,
            PlaceholderText = "Để trống nếu ko sale",
            Margin = new Padding(0, 2, 0, 0)
        };

        rightInputs.Controls.Add(lblPrice);
        rightInputs.Controls.Add(_nudPrice);
        rightInputs.Controls.Add(lblSale);
        rightInputs.Controls.Add(_txtSalePrice);
        row.Controls.Add(rightInputs, 1, 0);

        card.Controls.Add(row);
        return card;
    }

    private Control BuildAboutSection()
    {
        var section = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            BackColor = FrostyTheme.Page,
            Margin = new Padding(0, 0, 0, 16)
        };
        section.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        section.Controls.Add(new Label
        {
            Text = "ABOUT THIS GAME (MÔ TẢ CHI TIẾT & HÌNH ẢNH)",
            AutoSize = true,
            Tag = "section-header",
            Margin = new Padding(0, 0, 0, 8)
        });

        var editorCard = new Panel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = FrostyTheme.PanelSoft,
            Padding = new Padding(10),
            Margin = new Padding(0)
        };
        editorCard.Paint += (_, e) => PaintSolidBorder(e.Graphics, editorCard.ClientRectangle, FrostyTheme.Border);

        var toolbar = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            BackColor = FrostyTheme.PanelSoft,
            Margin = new Padding(0, 0, 0, 8)
        };
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var formatButtons = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = FrostyTheme.PanelSoft
        };

        formatButtons.Controls.Add(CreateToolbarButton("B", 32, () => WrapSelection("[b]", "[/b]")));
        formatButtons.Controls.Add(CreateToolbarButton("I", 32, () => WrapSelection("[i]", "[/i]")));
        formatButtons.Controls.Add(CreateToolbarButton("Tiêu đề", 68, () => WrapSelection("[h2]", "[/h2]")));
        formatButtons.Controls.Add(CreateToolbarButton("Danh sách", 86, () => InsertAtCursor("• ")));
        toolbar.Controls.Add(formatButtons, 0, 0);

        var btnInsertImg = new Button
        {
            Text = "🖼  Chèn ảnh vào mô tả",
            Size = new Size(165, 28),
            Tag = "info-button",
            Cursor = Cursors.Hand
        };
        btnInsertImg.Click += (_, _) => InsertImageIntoDescription();
        toolbar.Controls.Add(btnInsertImg, 1, 0);

        _txtDescription = new TextBox
        {
            Dock = DockStyle.Top,
            Height = 180,
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            MaxLength = 4000,
            PlaceholderText = "Nhập nội dung giới thiệu chi tiết về cốt truyện, gameplay và các tính năng nổi bật tại đây..."
        };
        DarkScrollPanel.ApplyDarkScrollTheme(_txtDescription);

        editorCard.Controls.Add(_txtDescription);
        editorCard.Controls.Add(toolbar);
        section.Controls.Add(editorCard);
        return section;
    }

    private Button CreateToolbarButton(string text, int width, Action onClick)
    {
        var btn = new Button
        {
            Text = text,
            Size = new Size(width, 28),
            Margin = new Padding(0, 0, 6, 0),
            Cursor = Cursors.Hand
        };
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private Control BuildSystemRequirementsSection()
    {
        var section = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            BackColor = FrostyTheme.Page,
            Margin = new Padding(0)
        };
        section.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        var headerRow = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            BackColor = FrostyTheme.Page,
            Margin = new Padding(0, 0, 0, 8)
        };
        headerRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        headerRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        headerRow.Controls.Add(new Label
        {
            Text = "SYSTEM REQUIREMENTS (CẤU HÌNH)",
            AutoSize = true,
            Tag = "section-header",
            Margin = new Padding(0, 4, 0, 0)
        }, 0, 0);

        var toggles = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            BackColor = FrostyTheme.Page
        };
        toggles.Controls.Add(new Label
        {
            Text = "Hiển thị:",
            AutoSize = true,
            Tag = "muted-label",
            Margin = new Padding(0, 4, 6, 0)
        });

        var defs = new (string Key, string MinDefault, string RecDefault, bool Checked)[]
        {
            ("OS", "Windows 10 64-bit", "Windows 11 64-bit", true),
            ("Processor", "Intel Core i5 / AMD Ryzen 3", "Intel Core i7 / AMD Ryzen 5", true),
            ("Memory", "8 GB RAM", "16 GB RAM", true),
            ("Graphics", "GTX 1060 / RX 580", "RTX 2060 / RX 6600", true),
            ("DirectX", "Version 11", "Version 12", true),
            ("Storage", "20 GB available space", "20 GB available space", true),
            ("Additional Notes", "Ghi chú thêm (nếu có)...", "Ghi chú thêm (nếu có)...", false)
        };

        var columns = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            BackColor = FrostyTheme.Page
        };
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));

        var minCard = CreateRequirementCard("MINIMUM", out var minStack);
        minCard.Margin = new Padding(0, 0, 10, 0);
        var recCard = CreateRequirementCard("RECOMMENDED", out var recStack);
        recCard.Margin = new Padding(10, 0, 0, 0);

        foreach (var (key, minDefault, recDefault, isChecked) in defs)
        {
            var chk = new CheckBox
            {
                Text = key,
                AutoSize = true,
                Checked = isChecked,
                Margin = new Padding(0, 2, 10, 0)
            };
            toggles.Controls.Add(chk);

            var (minRow, minBox) = CreateRequirementRow(key, minDefault, isChecked);
            var (recRow, recBox) = CreateRequirementRow(key, recDefault, isChecked);
            minStack.Controls.Add(minRow);
            recStack.Controls.Add(recRow);

            chk.CheckedChanged += (_, _) =>
            {
                minRow.Visible = chk.Checked;
                recRow.Visible = chk.Checked;
            };

            _reqFields[key] = (chk, minRow, minBox, recRow, recBox);
        }

        headerRow.Controls.Add(toggles, 1, 0);
        section.Controls.Add(headerRow);

        columns.Controls.Add(minCard, 0, 0);
        columns.Controls.Add(recCard, 1, 0);
        section.Controls.Add(columns);
        return section;
    }

    private static Panel CreateRequirementCard(string title, out TableLayoutPanel stack)
    {
        var card = new Panel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = FrostyTheme.PanelSoft,
            Padding = new Padding(14)
        };
        card.Paint += (_, e) => PaintSolidBorder(e.Graphics, card.ClientRectangle, FrostyTheme.Border);

        stack = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            BackColor = FrostyTheme.PanelSoft
        };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        stack.Controls.Add(new Label
        {
            Text = title,
            AutoSize = true,
            Tag = "accent-label",
            Margin = new Padding(0, 0, 0, 8)
        });

        card.Controls.Add(stack);
        return card;
    }

    private static (Panel Row, TextBox Box) CreateRequirementRow(string label, string placeholder, bool visible)
    {
        var row = new Panel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = FrostyTheme.PanelSoft,
            Visible = visible,
            Margin = new Padding(0, 0, 0, 8)
        };

        var stack = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            BackColor = FrostyTheme.PanelSoft
        };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        stack.Controls.Add(new Label
        {
            Text = label,
            AutoSize = true,
            Tag = "muted-label",
            Margin = new Padding(0, 0, 0, 3)
        });

        var box = new TextBox
        {
            Dock = DockStyle.Top,
            PlaceholderText = placeholder,
            Margin = new Padding(0)
        };
        stack.Controls.Add(box);
        row.Controls.Add(stack);
        return (row, box);
    }

    private void ApplyStudioStyling()
    {
        BackColor = FrostyTheme.Page;
        _txtTitle.Font = FrostyTheme.StoreText(DeviceDpi).LongTitle;
        _txtTitle.BackColor = FrostyTheme.PanelSoft;
        _txtTitle.ForeColor = FrostyTheme.StoreWhite;

        // Nút Lưu màu xanh lá Steam
        _btnSave.FlatStyle = FlatStyle.Flat;
        _btnSave.BackColor = FrostyTheme.StoreCart;
        _btnSave.ForeColor = FrostyTheme.StoreWhite;
        _btnSave.FlatAppearance.BorderColor = FrostyTheme.DiscountBright;
        _btnSave.Font = FrostyTheme.HeaderFont;

        _btnCancel.FlatStyle = FlatStyle.Flat;
        _btnCancel.BackColor = FrostyTheme.Panel;
        _btnCancel.ForeColor = FrostyTheme.Text;
        _btnCancel.FlatAppearance.BorderColor = FrostyTheme.Border;

        _lblBreadcrumb.ForeColor = FrostyTheme.TextMuted;
        _lblBreadcrumb.Font = FrostyTheme.CaptionFont;

        _lblMediaEmpty.ForeColor = FrostyTheme.TextMuted;
        _lblMediaEmpty.BackColor = FrostyTheme.StorePrice;

        _lblCoverHint.ForeColor = FrostyTheme.Accent;
        _lblCoverHint.Font = FrostyTheme.HeaderFont;

        _btnClearCover.FlatStyle = FlatStyle.Flat;
        _btnClearCover.BackColor = FrostyTheme.StoreOverlay;
        _btnClearCover.ForeColor = FrostyTheme.StoreWhite;
        _btnClearCover.FlatAppearance.BorderColor = FrostyTheme.Border;

        _btnAddMedia.FlatStyle = FlatStyle.Flat;
        _btnAddMedia.BackColor = FrostyTheme.PanelSoft;
        _btnAddMedia.ForeColor = FrostyTheme.Accent;
        _btnAddMedia.FlatAppearance.BorderSize = 0;

        _btnAddTag.FlatStyle = FlatStyle.Flat;
        _btnAddTag.BackColor = FrostyTheme.AccentDark;
        _btnAddTag.ForeColor = FrostyTheme.Accent;
        _btnAddTag.FlatAppearance.BorderColor = FrostyTheme.Border;

        ApplyTaggedColors(this);
    }

    private static void ApplyTaggedColors(Control root)
    {
        foreach (Control c in root.Controls)
        {
            switch (c.Tag as string)
            {
                case "muted-label":
                    c.ForeColor = FrostyTheme.TextMuted;
                    break;
                case "accent-label":
                    c.ForeColor = FrostyTheme.Accent;
                    c.Font = FrostyTheme.HeaderFont;
                    break;
                case "sale-label":
                    c.ForeColor = FrostyTheme.DiscountBright;
                    c.Font = FrostyTheme.HeaderFont;
                    break;
                case "section-title":
                    c.ForeColor = FrostyTheme.StoreWhite;
                    c.Font = FrostyTheme.HeaderFont;
                    break;
                case "section-header":
                    c.ForeColor = FrostyTheme.StoreWhite;
                    c.Font = FrostyTheme.HeaderFont;
                    break;
                case "info-button":
                    if (c is Button btn)
                    {
                        btn.FlatStyle = FlatStyle.Flat;
                        btn.BackColor = FrostyTheme.DetailAction;
                        btn.ForeColor = FrostyTheme.StoreWhite;
                        btn.FlatAppearance.BorderColor = FrostyTheme.Accent;
                        btn.Font = FrostyTheme.CaptionFont;
                    }
                    break;
            }
            if (c.HasChildren) ApplyTaggedColors(c);
        }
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

    private void AddMediaFromDialog()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Chọn ảnh screenshot cho game",
            Filter = "Ảnh (*.jpg;*.jpeg;*.png;*.bmp;*.gif)|*.jpg;*.jpeg;*.png;*.bmp;*.gif",
            Multiselect = true
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        foreach (var file in dialog.FileNames)
        {
            if (!_mediaPaths.Contains(file))
                _mediaPaths.Add(file);
        }
        if (_selectedMediaIndex < 0 && _mediaPaths.Count > 0)
            _selectedMediaIndex = 0;
        RefreshThumbnails();
    }

    private void RefreshThumbnails()
    {
        while (_flpThumbnails.Controls.Count > 1)
        {
            var old = _flpThumbnails.Controls[0];
            _flpThumbnails.Controls.RemoveAt(0);
            old.Dispose();
        }

        for (int i = 0; i < _mediaPaths.Count; i++)
        {
            int idx = i;
            var thumb = new PictureBox
            {
                Size = new Size(88, 52),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = FrostyTheme.StorePrice,
                BorderStyle = BorderStyle.FixedSingle,
                Margin = new Padding(0, 0, 8, 6),
                Cursor = Cursors.Hand
            };
            LoadImageSafe(thumb, _mediaPaths[idx]);
            thumb.Click += (_, _) =>
            {
                _selectedMediaIndex = idx;
                UpdateMediaPreview();
            };
            _flpThumbnails.Controls.Add(thumb);
            _flpThumbnails.Controls.SetChildIndex(thumb, idx);
        }

        UpdateMediaPreview();
    }

    private void UpdateMediaPreview()
    {
        if (_selectedMediaIndex >= 0 && _selectedMediaIndex < _mediaPaths.Count && File.Exists(_mediaPaths[_selectedMediaIndex]))
        {
            LoadImageSafe(_picMediaPreview, _mediaPaths[_selectedMediaIndex]);
            _picMediaPreview.Visible = true;
            _lblMediaEmpty.Visible = false;
        }
        else
        {
            _picMediaPreview.Visible = false;
            _lblMediaEmpty.Visible = true;
        }
    }

    private void BrowseCoverImage()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Chọn ảnh bìa",
            Filter = "Ảnh (*.jpg;*.jpeg;*.png;*.bmp;*.gif)|*.jpg;*.jpeg;*.png;*.bmp;*.gif",
            Multiselect = false
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
            SetCoverImage(dialog.FileName);
    }

    private void Cover_DragEnter(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true)
            e.Effect = DragDropEffects.Copy;
    }

    private void Cover_DragDrop(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetData(DataFormats.FileDrop) is not string[] files || files.Length == 0) return;
        var file = files[0];
        if (!AllowedImageExtensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase))
        {
            MessageBox.Show(this, "Chỉ hỗ trợ file ảnh JPG, PNG, BMP, GIF.", "Thông báo",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        SetCoverImage(file);
    }

    private void SetCoverImage(string path)
    {
        _selectedCoverPath = path;
        LoadImageSafe(_picCover, path);
        _picCover.Visible = true;
        _lblCoverHint.Visible = false;
        _btnClearCover.Visible = true;
        _btnClearCover.BringToFront();
    }

    private void ClearCoverImage()
    {
        _selectedCoverPath = null;
        _picCover.Image?.Dispose();
        _picCover.Image = null;
        _picCover.Visible = false;
        _lblCoverHint.Visible = true;
        _btnClearCover.Visible = false;
    }

    private void AddTagPrompt()
    {
        using var prompt = new Form
        {
            Text = "Thêm Tag",
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            ClientSize = new Size(320, 115),
            BackColor = FrostyTheme.Panel,
            ForeColor = FrostyTheme.Text
        };
        var txt = new TextBox
        {
            Location = new Point(16, 16),
            Width = 288,
            PlaceholderText = "VD: Indie, Action, RPG..."
        };
        var btnOk = new Button { Text = "Thêm", Location = new Point(140, 62), Width = 78, DialogResult = DialogResult.OK };
        var btnNo = new Button { Text = "Hủy", Location = new Point(226, 62), Width = 78, DialogResult = DialogResult.Cancel };
        prompt.Controls.AddRange(new Control[] { txt, btnOk, btnNo });
        prompt.AcceptButton = btnOk;
        prompt.CancelButton = btnNo;
        FrostyTheme.ApplyAll(prompt);

        if (prompt.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(txt.Text))
            AddTagChip(txt.Text.Trim());
    }

    private void AddTagChip(string tag)
    {
        if (_tags.Contains(tag, StringComparer.OrdinalIgnoreCase)) return;
        _tags.Add(tag);

        var chip = new Button
        {
            Text = $"{tag} ×",
            AutoSize = true,
            Height = 24,
            Margin = new Padding(0, 0, 4, 4),
            FlatStyle = FlatStyle.Flat,
            BackColor = FrostyTheme.AccentDark,
            ForeColor = FrostyTheme.Accent,
            Font = FrostyTheme.CaptionFont,
            Cursor = Cursors.Hand
        };
        chip.FlatAppearance.BorderColor = FrostyTheme.Border;
        chip.Click += (_, _) =>
        {
            _tags.Remove(tag);
            _flpTags.Controls.Remove(chip);
            chip.Dispose();
        };

        _flpTags.Controls.Add(chip);
        _flpTags.Controls.SetChildIndex(chip, Math.Max(0, _flpTags.Controls.Count - 2));
    }

    private void WrapSelection(string prefix, string suffix)
    {
        int start = _txtDescription.SelectionStart;
        int len = _txtDescription.SelectionLength;
        string selected = len > 0 ? _txtDescription.Text.Substring(start, len) : "nội dung";
        string replacement = $"{prefix}{selected}{suffix}";
        _txtDescription.SelectedText = replacement;
        _txtDescription.Focus();
    }

    private void InsertAtCursor(string text)
    {
        _txtDescription.SelectedText = text;
        _txtDescription.Focus();
    }

    private void InsertImageIntoDescription()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Chèn ảnh vào mô tả",
            Filter = "Ảnh (*.jpg;*.jpeg;*.png;*.bmp;*.gif)|*.jpg;*.jpeg;*.png;*.bmp;*.gif"
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
            InsertAtCursor($"\r\n[img]{dialog.FileName}[/img]\r\n");
    }

    private static void LoadImageSafe(PictureBox box, string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var img = Image.FromStream(stream);
            box.Image?.Dispose();
            box.Image = new Bitmap(img);
        }
        catch
        {
            // Bỏ qua file ảnh lỗi để không làm văng Editor
        }
    }

    private static void PaintDashedBorder(Graphics g, Rectangle rect, Color color)
    {
        if (rect.Width < 2 || rect.Height < 2) return;
        using var pen = new Pen(color, 1F) { DashStyle = DashStyle.Dash };
        g.DrawRectangle(pen, 0, 0, rect.Width - 1, rect.Height - 1);
    }

    private static void PaintSolidBorder(Graphics g, Rectangle rect, Color color)
    {
        if (rect.Width < 2 || rect.Height < 2) return;
        using var pen = new Pen(color, 1F);
        g.DrawRectangle(pen, 0, 0, rect.Width - 1, rect.Height - 1);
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
