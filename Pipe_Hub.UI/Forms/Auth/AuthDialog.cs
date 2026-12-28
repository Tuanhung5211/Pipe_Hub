using System.Drawing.Drawing2D;
using System.Net.Mail;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Forms.Main;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Auth;

public abstract class AuthDialog : Form
{
    private readonly ErrorProvider _errors;
    private readonly Dictionary<TextBox, Label> _feedback = [];
    private readonly Label _notice;
    private readonly Label _capsLock;
    private readonly TableLayoutPanel _layout;
    private bool _busy;

    protected AuthDialog(string title, int columns, int rows)
    {
        Text = $"Pipe Hub — {title}";
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        AutoValidate = AutoValidate.EnableAllowFocusChange;
        StartPosition = columns == 1 ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent;
        if (Environment.GetEnvironmentVariable("PIPEHUB_OFFSCREEN") == "1")
        {
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-4200, -1600);
            ShowInTaskbar = false;
        }
        Font = FrostyTheme.BodyFont;
        BackColor = FrostyTheme.StoreNav;
        ForeColor = FrostyTheme.Text;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ClientSize = new Size(columns == 1 ? 468 : 712, 268 + rows * 94);
        _errors = new ErrorProvider(this) { BlinkStyle = ErrorBlinkStyle.NeverBlink };

        var banner = new Panel { Dock = DockStyle.Top, Height = 102 };
        banner.Paint += (_, e) =>
        {
            var bounds = banner.ClientRectangle;
            if (bounds.IsEmpty) return;
            using var brush = new LinearGradientBrush(bounds, FrostyTheme.ChartPanel, BackColor, 12f);
            e.Graphics.FillRectangle(brush, bounds);
        };
        var icon = new Panel { Dock = DockStyle.Left, Width = 28, BackColor = Color.Transparent };
        icon.Paint += MainForm.DrawPipeLogo;
        var brand = new Panel { Dock = DockStyle.Top, Height = 28, BackColor = Color.Transparent };
        brand.Controls.AddRange([Caption("  P I P E   H U B", FrostyTheme.StoreLogoFont, FrostyTheme.StoreWhite), icon]);
        banner.Padding = new Padding(36, 18, 36, 4);
        banner.Controls.AddRange([Caption(title, FrostyTheme.StoreText(DeviceDpi).ProductTitle, FrostyTheme.StoreWhite), brand]);

        _layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = columns, RowCount = rows + 3,
            Padding = new Padding(26, 0, 26, 16), BackColor = BackColor
        };
        for (int i = 0; i < columns; i++) _layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / columns));
        for (int i = 0; i < rows; i++) _layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / rows));
        _layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        _layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
        _layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        Controls.AddRange([_layout, banner]);

        _capsLock = Caption("Caps Lock đang bật", FrostyTheme.CaptionFont, FrostyTheme.InputError);
        _capsLock.Dock = DockStyle.Right;
        _capsLock.AutoSize = true;
        _capsLock.TextAlign = ContentAlignment.MiddleRight;
        _capsLock.Visible = false;
        _notice = Caption("", FrostyTheme.BodyFont, FrostyTheme.InputError);
        _notice.TextAlign = ContentAlignment.MiddleCenter;
        _notice.Margin = new Padding(8, 0, 8, 0);
        _layout.Controls.Add(_notice, 0, rows + 2);
        _layout.SetColumnSpan(_notice, columns);
        KeyPreview = true;
        KeyUp += (_, _) => UpdateCapsLock();
        Activated += (_, _) => UpdateCapsLock();
    }

    private void UpdateCapsLock() => _capsLock.Visible = Control.IsKeyLocked(Keys.CapsLock);

    private static Label Caption(string text, Font font, Color color) => new()
    {
        Text = text, Font = font, ForeColor = color, Dock = DockStyle.Fill, Margin = Padding.Empty,
        TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false, BackColor = Color.Transparent
    };

    protected static LinkLabel Link(string text) => new()
    {
        Text = text, Dock = DockStyle.Right, AutoSize = true, TabStop = true, CausesValidation = false,
        TextAlign = ContentAlignment.MiddleRight, LinkBehavior = LinkBehavior.HoverUnderline,
        LinkColor = FrostyTheme.Accent, ActiveLinkColor = FrostyTheme.StoreWhite, Font = FrostyTheme.BodyFont
    };

    protected Label AddField(TextBox input, string caption, int column, int row, Func<string?> validate,
        string hint = "", Control? link = null, TextBox? recheckOn = null)
    {
        int tab = _feedback.Count;
        var block = new TableLayoutPanel
        {
            ColumnCount = 1, RowCount = 3, Margin = new Padding(10, 0, 10, 0), Dock = DockStyle.Fill, TabIndex = tab
        };
        block.RowStyles.Add(new RowStyle(SizeType.Percent, 31));
        block.RowStyles.Add(new RowStyle(SizeType.Percent, 42));
        block.RowStyles.Add(new RowStyle(SizeType.Percent, 27));
        var heading = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, TabIndex = 1 };
        var label = Caption(caption, FrostyTheme.HeaderFont, FrostyTheme.Accent);
        heading.Controls.Add(label);
        if (link != null) heading.Controls.Add(link);
        if (input.UseSystemPasswordChar && _capsLock.Parent == null) heading.Controls.Add(_capsLock);

        var box = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty,
            BackColor = FrostyTheme.DetailInput, Padding = new Padding(10, 0, 36, 0), TabIndex = 0 };
        input.AccessibleName = caption;
        input.BackColor = box.BackColor;
        input.ForeColor = FrostyTheme.StoreWhite;
        input.BorderStyle = BorderStyle.None;
        input.Font = FrostyTheme.BodyFont;
        input.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        box.Controls.Add(input);
        void Fit()
        {
            input.SetBounds(box.Padding.Left, Math.Max(0, (box.ClientSize.Height - input.Height) / 2),
                Math.Max(1, box.ClientSize.Width - box.Padding.Horizontal), input.Height);
        }
        box.Resize += (_, _) => Fit();
        Fit();
        _errors.SetIconPadding(input, 2);
        box.Click += (_, _) => input.Focus();
        label.Click += (_, _) => input.Focus();
        input.GotFocus += (_, _) => box.Invalidate();
        input.LostFocus += (_, _) => box.Invalidate();
        var feedback = Caption(hint, FrostyTheme.CaptionFont, FrostyTheme.TextMuted);
        _feedback.Add(input, feedback);
        box.Paint += (_, e) =>
        {
            var color = _errors.GetError(input).Length > 0 ? FrostyTheme.InputError :
                input.Focused ? FrostyTheme.Accent : FrostyTheme.DetailInput;
            ControlPaint.DrawBorder(e.Graphics, box.ClientRectangle, color, ButtonBorderStyle.Solid);
        };
        void Check()
        {
            string? error = validate();
            _errors.SetError(input, error ?? "");
            feedback.Text = error ?? hint;
            feedback.ForeColor = error == null ? FrostyTheme.TextMuted : FrostyTheme.InputError;
            box.Invalidate();
        }
        // Không hủy chuyển focus hoặc đóng cửa sổ. Chỉ chặn khi gửi.
        input.Validating += (_, _) => Check();
        input.TextChanged += (_, _) =>
        {
            _notice.Text = "";
            if (input.Text.Length != 0 || _errors.GetError(input).Length > 0) Check();
        };
        if (recheckOn != null)
            recheckOn.TextChanged += (_, _) => { if (input.TextLength > 0) Check(); };
        block.Controls.Add(heading, 0, 0);
        block.Controls.Add(box, 0, 1);
        block.Controls.Add(feedback, 0, 2);
        _layout.Controls.Add(block, column, row);
        return label;
    }

    protected void ClearFieldError(TextBox input)
    {
        _errors.SetError(input, "");
        input.Parent?.Invalidate();
        _feedback[input].Text = "";
    }

    protected void AddActions(CheckBox show, Button primary, Button secondary, CheckBox? remember = null)
    {
        int row = _layout.RowCount - 3;
        var options = new Panel { Dock = DockStyle.Fill, Margin = new Padding(10, 0, 10, 0), TabIndex = 10 };
        show.Dock = DockStyle.Left;
        show.AutoSize = true;
        show.CausesValidation = false;
        options.Controls.Add(show);
        if (remember != null)
        {
            remember.AutoSize = true;
            remember.Dock = DockStyle.Right;
            remember.CausesValidation = false;
            options.Controls.Add(remember);
        }
        foreach (CheckBox choice in options.Controls)
        {
            choice.FlatStyle = FlatStyle.Flat;
            choice.FlatAppearance.CheckedBackColor = FrostyTheme.AccentDark;
            choice.FlatAppearance.BorderColor = FrostyTheme.TextMuted;
        }
        var buttons = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, RowCount = 1, ColumnCount = 2, Margin = new Padding(10, 10, 10, 3), TabIndex = 11
        };
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 63));
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 37));
        primary.Dock = secondary.Dock = DockStyle.Fill;
        primary.Margin = new Padding(0, 0, 6, 0);
        secondary.Margin = new Padding(6, 0, 0, 0);
        secondary.CausesValidation = false;
        buttons.Controls.Add(primary, 0, 0);
        buttons.Controls.Add(secondary, 1, 0);
        _layout.Controls.Add(options, 0, row);
        _layout.Controls.Add(buttons, 0, row + 1);
        _layout.SetColumnSpan(options, _layout.ColumnCount);
        _layout.SetColumnSpan(buttons, _layout.ColumnCount);
        AcceptButton = primary;
    }

    protected static string? EmailError(string email)
    {
        email = email.Trim();
        return email.Length <= 100 && MailAddress.TryCreate(email, out var parsed) && parsed.Address == email
            ? null : "Nhập một địa chỉ email hợp lệ.";
    }

    protected void NotifyUser(string message, bool success = false)
    {
        _notice.ForeColor = success ? FrostyTheme.Accent : FrostyTheme.InputError;
        _notice.Text = message;
    }

    protected async Task SubmitAsync(Button button, Func<Task> submit)
    {
        if (_busy) return;
        ValidateChildren();
        var invalid = _feedback.Keys.FirstOrDefault(input => _errors.GetError(input).Length > 0);
        if (invalid != null)
        {
            invalid.Focus();
            return;
        }

        _busy = true;
        var caption = button.Text;
        button.Text = "Đang xử lý…";
        _layout.Enabled = false;
        try { await this.RunSafeAsync(submit); }
        finally
        {
            _busy = false;
            if (!IsDisposed)
            {
                button.Text = caption;
                _layout.Enabled = true;
            }
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        AutoValidate = AutoValidate.Disable;
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _errors?.Dispose();
        base.Dispose(disposing);
    }
}
