using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Shared;

/// <summary>
/// Khung chat với trợ lý ảo (rule-based FAQ). Mở dạng MDI Child từ MainForm.
/// </summary>
public class ChatForm : Form
{
    private readonly IChatService _chatService;

    private readonly TableLayoutPanel _prompts = new()
    {
        Dock = DockStyle.Top, ColumnCount = 3, RowCount = 1, Height = 62,
        Padding = new Padding(8, 8, 8, 8), BackColor = FrostyTheme.PanelSoft, Tag = FrostyTheme.StoreStyled
    };
    private FlowLayoutPanel _flowMessages = null!;
    private TextBox _txtInput = null!;
    private Button _btnSend = null!;
    private StatusStrip _statusStrip = null!;
    private ToolStripStatusLabel _lblStatus = null!;

    public ChatForm(IChatService chatService)
    {
        _chatService = chatService;
        InitializeComponents();
        FrostyTheme.ApplyAll(this); // T12 Buoc 3: dong bo theme quan tri (giu kieu quan tri, khong doi bo cuc)

        // Tin nhắn chào mừng của Bot
        AppendMessage("Chào bạn! Mình là Frosty. Bạn muốn tìm hiểu điều gì về Pipe Hub?", isUser: false);
    }

    private void InitializeComponents()
    {
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "Trợ lý ảo Pipe Hub";
        ClientSize = new Size(600, 700);
        StartPosition = FormStartPosition.CenterParent;
        Font = FrostyTheme.UiFont;
        _flowMessages = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, AutoScroll = true, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, BackColor = FrostyTheme.PanelSoft, Tag = FrostyTheme.StoreStyled,
            Padding = new Padding(12)
        };
        DarkScrollPanel.ApplyDarkScrollTheme(_flowMessages);
        _flowMessages.ClientSizeChanged += (_, _) => AlignMessages();
        var input = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 68, ColumnCount = 2, RowCount = 1,
            Padding = new Padding(12), BackColor = FrostyTheme.SearchToolbar, Tag = FrostyTheme.StoreStyled };
        input.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        input.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 112));
        input.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _btnSend = new FrostyButton(secondary: true) { Text = "Gửi", Dock = DockStyle.Fill };
        _btnSend.Click += BtnSend_Click;
        _txtInput = new TextBox { Anchor = AnchorStyles.Left | AnchorStyles.Right,
            Font = FrostyTheme.BodyFont, BackColor = FrostyTheme.StoreSearch, ForeColor = FrostyTheme.StoreWhite,
            PlaceholderText = "Nhập câu hỏi và nhấn Enter để gửi", BorderStyle = BorderStyle.FixedSingle };
        _txtInput.KeyDown += TxtInput_KeyDown;
        input.Controls.Add(_txtInput, 0, 0);
        input.Controls.Add(_btnSend, 1, 0);
        _statusStrip = new StatusStrip { Visible = false };
        _lblStatus = new ToolStripStatusLabel("Sẵn sàng");
        _statusStrip.Items.Add(_lblStatus);
        foreach (var (title, question) in new[]
        {
            ("Mua trò chơi", "Làm thế nào để mua trò chơi và xem game trong thư viện?"),
            ("Nạp tiền vào ví", "Làm thế nào để nạp tiền vào ví Pipe Hub?"),
            ("Hoàn tiền", "Tôi có thể yêu cầu hoàn tiền cho đơn hàng bằng cách nào?")
        })
        {
            _prompts.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 3));
            var prompt = new FrostyButton { Text = title, Dock = DockStyle.Fill, AccessibleDescription = question };
            prompt.Click += (_, _) =>
            {
                _txtInput.Text = question;
                _txtInput.SelectionStart = question.Length;
                _txtInput.Focus();
            };
            _prompts.Controls.Add(prompt);
        }
        var tools = new Panel { Dock = DockStyle.Bottom, Height = 48, Padding = new Padding(10, 5, 10, 5),
            BackColor = FrostyTheme.PanelSoft, Tag = FrostyTheme.StoreStyled };
        var support = new FrostyButton { Text = "Trung tâm hỗ trợ", Dock = DockStyle.Right, Width = 190 };
        support.Click += (_, _) => (TopLevelControl as Pipe_Hub.UI.Forms.Main.MainForm)?.OpenSupportPage();
        tools.Controls.Add(new Label { Text = "Tránh gửi mật khẩu, mã xác minh hoặc mã kích hoạt game.",
            Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true,
            Font = FrostyTheme.StoreText(DeviceDpi).Caption, ForeColor = FrostyTheme.TextMuted });
        tools.Controls.Add(support);
        Controls.AddRange([_flowMessages, _prompts, input, tools, _statusStrip]);
        Load += (_, _) =>
        {
            support.Visible = TopLevelControl is Pipe_Hub.UI.Forms.Main.MainForm;
            var status = WorkspaceStyle.Heading(this, Text, 1040);
            status.Text = _lblStatus.Text;
            _lblStatus.TextChanged += (_, _) => status.Text = _lblStatus.Text;
        };
    }

    private void AlignMessages()
    {
        int width = Math.Max(200, _flowMessages.ClientSize.Width - _flowMessages.Padding.Horizontal - 16);
        _flowMessages.SuspendLayout();
        foreach (Control message in _flowMessages.Controls)
        {
            message.MaximumSize = new Size(width * 3 / 4, 0);
            int offset = message.Tag is "user" ? Math.Max(0, width - message.PreferredSize.Width) : 0;
            message.Margin = new Padding(offset, 6, 0, 6);
        }
        _flowMessages.ResumeLayout();
    }

    private void AppendMessage(string text, bool isUser)
    {
        var message = new Label
        {
            AutoSize = true, UseMnemonic = false, Text = text, Padding = new Padding(14, 10, 14, 10),
            Font = FrostyTheme.BodyFont, BackColor = isUser ? FrostyTheme.StoreTab : FrostyTheme.StoreSearch,
            ForeColor = FrostyTheme.StoreWhite, Tag = isUser ? "user" : "bot"
        };
        _flowMessages.Controls.Add(message);
        AlignMessages();
        _flowMessages.ScrollControlIntoView(message);
    }

    private async void BtnSend_Click(object? sender, EventArgs e)
    {
        await SendMessageAsync();
    }

    private async void TxtInput_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Enter)
        {
            return;
        }

        e.SuppressKeyPress = true; // Không phát tiếng "ding"
        await SendMessageAsync();
    }

    private async Task SendMessageAsync()
    {
        var text = _txtInput.Text.Trim();
        if (text.Length == 0 || !_btnSend.Enabled)
        {
            return;
        }

        AppendMessage(text, isUser: true);
        _txtInput.Clear();

        _prompts.Visible = false;
        _btnSend.Enabled = false;
        _lblStatus.Text = "Đang trả lời...";

        try
        {
            await this.RunSafeAsync(async () =>
            {
                var reply = await _chatService.GetResponseAsync(text);
                if (!IsDisposed) AppendMessage(reply, isUser: false);
            });
        }
        finally
        {
            if (!IsDisposed)
            {
                _btnSend.Enabled = true;
                _lblStatus.Text = "Sẵn sàng";
                _txtInput.Focus();
            }
        }
    }
}
