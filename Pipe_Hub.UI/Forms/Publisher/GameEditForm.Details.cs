using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Publisher;

public partial class GameEditForm
{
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
}
