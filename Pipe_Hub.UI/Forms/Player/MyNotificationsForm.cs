using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

/// <summary>
/// Thông báo của tôi dạng danh sách thẻ (như chuông thông báo trên web):
/// mỗi thẻ gồm chấm mốc thời gian, nội dung và nhãn thời gian tương đối.
/// </summary>
public class MyNotificationsForm : Form
{
    private readonly INotificationService _notificationService;

    private Panel _flow = null!;
    private Panel _emptyPanel = null!;
    private FlowLayoutPanel _emptyFlow = null!;
    private StatusStrip _statusStrip = null!;
    private ToolStripStatusLabel _lblCount = null!;

    private readonly TextBox _filter = new()
    {
        Dock = DockStyle.Right, Width = 300, PlaceholderText = "Tìm trong thông báo",
        BackColor = FrostyTheme.StoreSearch, ForeColor = FrostyTheme.Text, BorderStyle = BorderStyle.FixedSingle,
        Font = FrostyTheme.BodyFont
    };
    private int _version;
    private IReadOnlyList<LogEntryDto> _notifications = [];
    private readonly List<Panel> _cards = new();

    public MyNotificationsForm(INotificationService notificationService)
    {
        _notificationService = notificationService;
        InitializeComponents();
        Load += (_, _) =>
        {
            var count = WorkspaceStyle.Heading(this, Text, 1000);
            count.Text = _lblCount.Text;
            _lblCount.TextChanged += (_, _) => count.Text = _lblCount.Text;
        };
        Load += async (s, e) => await LoadAsync();
    }

    private void InitializeComponents()
    {
        Text = "Thông báo của tôi";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(980, 600);
        MinimumSize = new Size(720, 420);
        Font = FrostyTheme.UiFont;
        AutoScaleMode = AutoScaleMode.Dpi;

        // Nút Làm mới dùng FrostyButton của theme (trước đây là ToolStripButton bị theme làm hiện chữ trơn).
        var topPanel = new Panel { Dock = DockStyle.Top, Height = 50, Padding = new Padding(10, 7, 10, 7),
            Tag = FrostyTheme.StoreStyled, BackColor = FrostyTheme.SearchToolbar };
        var btnRefresh = new FrostyButton(secondary: true) { Text = "Làm mới", Width = 116, Dock = DockStyle.Left };
        btnRefresh.Click += async (s, e) => await LoadAsync();
        topPanel.Controls.Add(btnRefresh);
        topPanel.Controls.Add(_filter);
        _filter.TextChanged += (_, _) => RenderNotifications();
        this.RegisterShortcut(Keys.Control | Keys.F, () => _filter.Focus());

        _emptyPanel = BuildEmptyPanel();

        _flow = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = FrostyTheme.Page,
            Padding = new Padding(14)
        };
        DarkScrollPanel.ApplyDarkScrollTheme(_flow);

        // T14 mục 1: chỉ giữ StatusStrip của MainForm.
        _statusStrip = new StatusStrip { Dock = DockStyle.Bottom, Visible = false };
        _lblCount = new ToolStripStatusLabel { Text = "0 thông báo", Spring = true, TextAlign = ContentAlignment.MiddleLeft };
        _statusStrip.Items.Add(_lblCount);

        Controls.Add(_flow);
        Controls.Add(_emptyPanel);
        Controls.Add(topPanel);
        Controls.Add(_statusStrip);

        FrostyTheme.ApplyAll(this);
        this.RegisterShortcut(Keys.F5, async () => await LoadAsync());
    }

    private Panel BuildEmptyPanel()
    {
        var panel = new Panel
        {
            // Chiếm toàn bộ vùng nội dung khi trống (lưới được ẩn) để nền liền mạch,
            // tránh dải trống trong suốt lộ nền đen của form chủ.
            Dock = DockStyle.Fill,
            BackColor = FrostyTheme.Page,
            Visible = false
        };
        var flow = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            BackColor = Color.Transparent
        };
        var lbl = new Label
        {
            Text = "Bạn chưa có thông báo mới", Font = FrostyTheme.SectionTitleFont,
            AutoSize = true,
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = FrostyTheme.TextMuted,
            Margin = new Padding(0, 0, 0, 12)
        };
        var btnStore = new FrostyButton(secondary: true) { Text = "Về trang chính", Size = new Size(252, 38) };
        btnStore.Click += (_, _) =>
        {
            if (_filter.TextLength > 0) _filter.Clear();
            else OpenHome();
        };
        lbl.AutoSize = false;
        lbl.Size = new Size(252, 68);
        lbl.Margin = btnStore.Margin = Padding.Empty;
        flow.Controls.Add(lbl);
        flow.Controls.Add(btnStore);
        _emptyFlow = flow;
        panel.Controls.Add(flow);
        panel.Resize += (_, _) =>
        {
            flow.Location = new Point(
                Math.Max(0, (panel.ClientSize.Width - flow.Width) / 2),
                Math.Max(0, (panel.ClientSize.Height - flow.Height) / 2));
        };
        return panel;
    }

    private void OpenHome()
    {
        for (Control? c = this; c is not null; c = c.Parent)
        {
            if (c is Pipe_Hub.UI.Forms.Main.MainForm main)
            {
                main.OpenRoleHome();
                return;
            }
        }
        Close();
    }

    private async Task LoadAsync()
    {
        int version = ++_version;
        await this.RunSafeAsync(async () =>
        {
            var items = await _notificationService.GetForUserAsync(50);
            if (IsDisposed || version != _version) return;
            _notifications = items.ToList();
            RenderNotifications();
        });
    }

    private void RenderNotifications()
    {
        var term = StoreSearch.Normalize(_filter.Text);
        var items = _notifications.Where(n => term.Length == 0 ||
            StoreSearch.Normalize($"{n.Action} {n.Details}").Contains(term)).ToList();
        _flow.SuspendLayout();
        try
        {
            foreach (var card in _cards) card.Dispose();
            _cards.Clear();
            _flow.Controls.Clear();

            _flow.Visible = items.Count > 0;
            _emptyPanel.Visible = items.Count == 0;
            if (_emptyPanel.Visible)
            {
                _emptyFlow.Controls[0].Text = _filter.TextLength == 0 ? "Bạn chưa có thông báo mới" : "Không tìm thấy thông báo";
                _emptyFlow.Controls[1].Text = _filter.TextLength == 0 ? "Về trang chính" : "Xóa từ khóa";
                _emptyFlow.Location = new Point(
                    Math.Max(0, (_emptyPanel.ClientSize.Width - _emptyFlow.Width) / 2),
                    Math.Max(0, (_emptyPanel.ClientSize.Height - _emptyFlow.Height) / 2));
            }
            foreach (var item in items.AsEnumerable().Reverse())
            {
                _flow.Controls.Add(BuildCard(item));
            }

            _lblCount.Text = $"{items.Count} thông báo";
        }
        finally { _flow.ResumeLayout(true); }
    }

    private Panel BuildCard(LogEntryDto item)
    {
        var card = new Panel
        {
            Height = 56, Dock = DockStyle.Top,
            BackColor = FrostyTheme.PanelSoft,
            Padding = new Padding(10, 6, 10, 6)
        };

        var age = DateTime.Now - item.CreatedAt.ToLocalTime();
        var isRecent = age.TotalDays < 7;

        var dot = new Label
        {
            Text = "●",
            Location = new Point(10, 18),
            Size = new Size(20, 20),
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = isRecent ? FrostyTheme.Accent : FrostyTheme.TextMuted,
            BackColor = FrostyTheme.Panel
        };

        var text = new Label
        {
            Location = new Point(34, 8),
            Size = new Size(680, 40),
            ForeColor = FrostyTheme.Text,
            BackColor = FrostyTheme.PanelSoft,
            AutoEllipsis = true, UseMnemonic = false,
            Text = !string.IsNullOrWhiteSpace(item.Details) ? item.Details : item.Action
        };

        var time = new Label
        {
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(720, 14),
            Size = new Size(140, 20),
            TextAlign = ContentAlignment.TopRight,
            ForeColor = FrostyTheme.TextMuted,
            BackColor = FrostyTheme.PanelSoft,
            Text = RelativeTime(item.CreatedAt.ToLocalTime())
        };

        card.Controls.AddRange(new Control[] { dot, text, time });
        if (item.EntityId is int id && item.EntityName is "Game" or "GameBuild" or "Order" && TopLevelControl is Main.MainForm main)
        {
            var open = new FrostyButton(secondary: true)
            {
                Text = item.EntityName == "GameBuild" ? "Phát hành" : item.EntityName == "Game" ? "Mở game" : "Xem đơn",
                Font = FrostyTheme.StoreText(DeviceDpi).Body
            };
            open.Click += (_, _) => main.OpenNotificationTarget(item.EntityName, id);
            card.Controls.Add(open);
        }
        int Px(int n) => FrostyTheme.StorePixels(n, DeviceDpi);
        void Fit()
        {
            int width = card.ClientSize.Width;
            if (width < Px(280)) return;
            int timeWidth = Px(148);
            int contentWidth = Math.Max(Px(100), width - timeWidth - Px(60));
            int textHeight = text.GetPreferredSize(new Size(contentWidth, 0)).Height;
            card.Height = Math.Max(Px(card.Controls.Count > 3 ? 84 : 64), textHeight + Px(22));
            time.SetBounds(width - timeWidth - Px(10), Px(8), timeWidth, time.Font.Height + Px(8));
            text.SetBounds(Px(36), Px(8), contentWidth, card.Height - Px(16));
            if (card.Controls.Count > 3)
                card.Controls[3].SetBounds(time.Left, card.Height - Px(42), timeWidth, Px(34));
        }
        card.Resize += (_, _) => Fit();
        card.Paint += (_, e) =>
        {
            using var brush = new SolidBrush(FrostyTheme.Page);
            e.Graphics.FillRectangle(brush, 0, card.Height - Px(5), card.Width, Px(5));
        };
        _cards.Add(card);
        return card;
    }

    private static string RelativeTime(DateTime localTime)
    {
        var diff = DateTime.Now - localTime;
        if (diff.TotalMinutes < 1) return "vừa xong";
        if (diff.TotalMinutes < 60) return $"{(int)diff.TotalMinutes} phút trước";
        if (diff.TotalHours < 24) return $"{(int)diff.TotalHours} giờ trước";
        if (diff.TotalDays < 30) return $"{(int)diff.TotalDays} ngày trước";
        return localTime.ToString("dd/MM/yyyy");
    }
}
