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

    private FlowLayoutPanel _flow = null!;
    private Panel _emptyPanel = null!;
    private FlowLayoutPanel _emptyFlow = null!;
    private StatusStrip _statusStrip = null!;
    private ToolStripStatusLabel _lblCount = null!;

    private readonly List<Panel> _cards = new();

    public MyNotificationsForm(INotificationService notificationService)
    {
        _notificationService = notificationService;
        InitializeComponents();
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
        var topPanel = new Panel { Dock = DockStyle.Top, Height = 38, BackColor = FrostyTheme.Panel };
        var btnRefresh = new FrostyButton { Text = "Làm mới", Size = new Size(110, 28), Location = new Point(8, 5) };
        btnRefresh.Click += async (s, e) => await LoadAsync();
        topPanel.Controls.Add(btnRefresh);

        _emptyPanel = BuildEmptyPanel();

        _flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = FrostyTheme.Page,
            Padding = new Padding(14)
        };
        _flow.Resize += (s, e) => LayoutCards();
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
            Text = "Chưa có thông báo nào.\nHãy khám phá cửa hàng để không bỏ lỡ ưu đãi.",
            AutoSize = true,
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = FrostyTheme.TextMuted,
            Margin = new Padding(0, 0, 0, 12)
        };
        var btnStore = new FrostyButton(primary: true) { Text = "Về cửa hàng", Size = new Size(160, 34) };
        btnStore.Click += (s, e) => TryOpenStorefront();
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

    private void TryOpenStorefront()
    {
        for (Control? c = this; c is not null; c = c.Parent)
        {
            if (c is Pipe_Hub.UI.Forms.Main.MainForm main)
            {
                main.OpenStorefrontPage();
                return;
            }
        }
        Close();
    }

    private async Task LoadAsync()
    {
        await this.RunSafeAsync(async () =>
        {
            var items = await _notificationService.GetForUserAsync(50);

            _flow.SuspendLayout();
            foreach (var card in _cards) card.Dispose();
            _cards.Clear();
            _flow.Controls.Clear();

            _flow.Visible = items.Count > 0;
            _emptyPanel.Visible = items.Count == 0;
            if (_emptyPanel.Visible)
            {
                // Hiện panel không phát sinh Resize nên tự căn giữa khối trống.
                _emptyFlow.Location = new Point(
                    Math.Max(0, (_emptyPanel.ClientSize.Width - _emptyFlow.Width) / 2),
                    Math.Max(0, (_emptyPanel.ClientSize.Height - _emptyFlow.Height) / 2));
            }
            foreach (var item in items)
            {
                _flow.Controls.Add(BuildCard(item));
            }

            _flow.ResumeLayout();
            LayoutCards();
            _lblCount.Text = $"{items.Count} thông báo";
        });
    }

    private Panel BuildCard(LogEntryDto item)
    {
        var card = new Panel
        {
            Height = 56,
            Margin = new Padding(0, 0, 0, 6),
            BackColor = FrostyTheme.Panel,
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
            BackColor = FrostyTheme.Panel,
            AutoEllipsis = true,
            Text = !string.IsNullOrWhiteSpace(item.Details) ? item.Details : item.Action
        };

        var time = new Label
        {
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(720, 14),
            Size = new Size(140, 20),
            TextAlign = ContentAlignment.TopRight,
            ForeColor = FrostyTheme.TextMuted,
            BackColor = FrostyTheme.Panel,
            Text = RelativeTime(item.CreatedAt.ToLocalTime())
        };

        card.Controls.AddRange(new Control[] { dot, text, time });
        card.Tag = time;
        _cards.Add(card);
        return card;
    }

    private void LayoutCards()
    {
        if (_flow is null || _cards.Count == 0) return;
        var width = Math.Max(320, _flow.ClientSize.Width - 28);
        foreach (var card in _cards)
        {
            card.Width = width;
            if (card.Tag is Label timeLabel)
            {
                timeLabel.Location = new Point(width - 150, 14);
            }
            if (card.Controls.Count > 1 && card.Controls[1] is Label textLabel)
            {
                textLabel.Width = Math.Max(200, width - 190);
            }
        }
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
