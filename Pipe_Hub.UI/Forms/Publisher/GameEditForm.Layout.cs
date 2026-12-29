using System.Drawing.Drawing2D;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Publisher;

public partial class GameEditForm
{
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
}
