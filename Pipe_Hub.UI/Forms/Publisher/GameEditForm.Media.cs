using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Publisher;

public partial class GameEditForm
{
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
}
