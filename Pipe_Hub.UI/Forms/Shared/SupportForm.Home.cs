using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Forms.Main;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Shared;

public partial class SupportForm
{
    private SplitContainer _split = null!;
    private DarkScrollPanel _details = null!;
    private ToolStripTextBox _search = null!;
    private ToolStripButton _back = null!;
    private TableLayoutPanel _replyButtons = null!;
    private Button _send = null!;
    private readonly Dictionary<int, (string Text, string? File)> _drafts = [];
    private int _listVersion, _detailVersion;
    private bool _rebinding, _fitting;
    private int Px(int n) => FrostyTheme.StorePixels(n, DeviceDpi);

    private static string PriorityLabel(string value) => value switch
    {
        "High" => "Cao", "Medium" => "Vừa", "Low" => "Thấp", "Urgent" => "Khẩn cấp", _ => value
    };

    private void FormatTicket(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.ColumnIndex < 0) return;
        if (e.Value is DateTime time) e.Value = time.ToLocalTime();
        if (e.Value is not string value) return;
        e.Value = _gridTickets.Columns[e.ColumnIndex].DataPropertyName switch
        {
            "Category" => CategoryLabel(value),
            "Status" => StatusLabel(value),
            "Priority" => PriorityLabel(value),
            _ => value
        };
    }

    private void BuildSupportHome()
    {
        _split.Panel2Collapsed = true;
        var fonts = FrostyTheme.StoreText(DeviceDpi);
        var topics = new TableLayoutPanel
        {
            Dock = DockStyle.Top, ColumnCount = 2, RowCount = 3, Height = Px(172),
            BackColor = FrostyTheme.Panel, Tag = FrostyTheme.StoreStyled
        };
        for (int i = 0; i < 2; i++) topics.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        for (int i = 0; i < 3; i++) topics.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / 3));
        void Topic(string text, Action click, bool shortcut = false)
        {
            var button = new Button
            {
                Dock = DockStyle.Fill, Text = text, TextAlign = ContentAlignment.MiddleLeft,
                Font = fonts.ProductMenu, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
                Padding = new Padding(Px(14), 0, 0, 0), Margin = new Padding(Px(3)),
                ForeColor = shortcut ? FrostyTheme.Accent : FrostyTheme.StoreWhite,
                BackColor = shortcut ? FrostyTheme.DetailSide : FrostyTheme.DetailRail
            };
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.MouseOverBackColor = FrostyTheme.AccentDark;
            button.Click += (_, _) => click();
            topics.Controls.Add(button);
        }
        Topic("Trò chơi và lỗi kỹ thuật   ›", () => ShowCreateDialog(2));
        Topic("Thanh toán và đơn hàng   ›", () => ShowCreateDialog(0));
        Topic("Tài khoản và đăng nhập   ›", () => ShowCreateDialog(1));
        Topic("Yêu cầu hoàn tiền   ›", () => ShowCreateDialog(3));
        Topic("Hỏi trợ lý ảo   ›", () => (TopLevelControl as MainForm)?.OpenChatPage(), true);
        Topic("Kiểm tra cấu hình PC   ›", () => (TopLevelControl as MainForm)?.OpenSpecsPage(), true);

        Label Heading(string text) => new()
        {
            Dock = DockStyle.Top, Font = fonts.Section, Text = text, Height = Px(44),
            ForeColor = FrostyTheme.Text, TextAlign = ContentAlignment.MiddleLeft
        };
        _split.Panel1.Controls.AddRange([Heading("Yêu cầu của tôi   ·   Chọn một dòng để xem trao đổi"),
            topics, Heading("Bạn cần trợ giúp về vấn đề gì?")]);
        _gridTickets.CellClick += async (_, e) => { if (e.RowIndex >= 0) await OpenTicketAsync(); };
        _gridTickets.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            await OpenTicketAsync();
        };
        _gridTickets.Cursor = Cursors.Hand;
    }

    private async Task OpenTicketAsync()
    {
        if (GetSelectedTicket() == null || _split.Panel1Collapsed) return;
        _split.Panel2Collapsed = false;
        _split.Panel1Collapsed = true;
        _search.Visible = _btnNew.Visible = false;
        _back.Visible = true;
        _details.AutoScrollPosition = Point.Empty;
        await LoadSelectedDetailAsync();
    }

    private void ReturnToList()
    {
        SaveDraft();
        ++_detailVersion;
        _current = null;
        _split.Panel1Collapsed = false;
        _split.Panel2Collapsed = true;
        _search.Visible = _btnNew.Visible = true;
        _back.Visible = false;
        _gridTickets.Focus();
    }

    private void SaveDraft()
    {
        if (_current == null) return;
        if (_txtReply.TextLength > 0 || _pendingAttachment != null)
            _drafts[_current.Id] = (_txtReply.Text, _pendingAttachment);
        else _drafts.Remove(_current.Id);
    }

    private void SetAttachment(string? file)
    {
        _pendingAttachment = file;
        _lblAttach.Text = file == null ? "Chưa có tệp đính kèm" : $"{Path.GetFileName(file)}   ·   Bấm để gỡ";
        _lblAttach.Cursor = file == null ? Cursors.Default : Cursors.Hand;
    }

    private void FitConversation()
    {
        if (!_currentUser.HasPlayerAccess || _fitting || _split.Panel2Collapsed || _details.Width < 100) return;
        _fitting = true;
        try
        {
            _gridMessages.AutoResizeRows(DataGridViewAutoSizeRowsMode.AllCellsExceptHeaders);
            _gridMessages.Height = Math.Max(Px(112), _gridMessages.ColumnHeadersHeight +
                _gridMessages.Rows.GetRowsHeight(DataGridViewElementStates.Visible) + Px(5));
            _lblMeta.Height = Math.Max(Px(30), _lblMeta.GetPreferredSize(new Size(_lblMeta.Width, 0)).Height + Px(6));
            _lblTitle.Height = Math.Max(Px(38), _lblTitle.GetPreferredSize(new Size(_lblTitle.Width, 0)).Height + Px(6));
        }
        finally { _fitting = false; }
    }
}
