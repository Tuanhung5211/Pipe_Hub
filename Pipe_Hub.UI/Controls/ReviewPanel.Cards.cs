using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Controls;

public partial class ReviewPanel
{
    private void ReadReview(ReviewDto review)
    {
        using var dialog = new Form
        {
            Text = $"{review.Username}   ·   {review.CreatedAt:dd/MM/yyyy}",
            ClientSize = new Size(Px(680), Px(400)), Padding = new Padding(Px(16)),
            StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false,
            MinimizeBox = false, BackColor = FrostyTheme.Panel
        };
        var content = new TextBox
        {
            Dock = DockStyle.Fill, Text = (review.Content ?? "").ReplaceLineEndings(),
            Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
            BackColor = FrostyTheme.PanelSoft, ForeColor = FrostyTheme.Text, Font = Fonts.Body,
            BorderStyle = BorderStyle.None
        };
        DarkScrollPanel.ApplyDarkScrollTheme(content);
        var close = new FrostyButton { Dock = DockStyle.Bottom, Text = "Đóng", Height = Px(36), DialogResult = DialogResult.OK };
        dialog.Controls.AddRange([content, close]);
        dialog.CancelButton = close;
        FrostyTheme.Apply(dialog);
        dialog.Shown += (_, _) => content.Select(0, 0);
        dialog.ShowDialog(this);
    }

    private void LayoutRecent()
    {
        _recent.Width = Width * 28 / 100;
        _recent.Visible = _cards && Width >= Px(940) && _reviews.Count > PageSize;
    }

    private void BuildRecent()
    {
        _recent.SuspendLayout();
        while (_recent.Controls.Count > 0) _recent.Controls[0].Dispose();
        var shown = _grid.Rows.Cast<DataGridViewRow>().Select(row => (ReviewDto)row.DataBoundItem!).ToHashSet();
        var recent = _reviews.Where(r => !shown.Contains(r)).OrderByDescending(r => r.CreatedAt).Take(4);
        foreach (var review in recent.Reverse())
        {
            var card = new BufferedPanel
            {
                Dock = DockStyle.Top, Height = Px(154), Padding = new Padding(Px(14), 0, 0, Px(14)),
                BackColor = FrostyTheme.Panel
            };
            var title = new Label
            {
                Text = $"{review.Username}   ·   {review.CreatedAt:dd/MM/yyyy}",
                ForeColor = (review.IsRecommended ?? review.Rating >= 4) ? FrostyTheme.Accent : FrostyTheme.ReviewNegative,
                Dock = DockStyle.Top, Height = Px(32), Font = Fonts.Nav, TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(Px(10), 0, 0, 0), BackColor = FrostyTheme.ReviewCard,
                UseMnemonic = false, AutoEllipsis = true, Cursor = Cursors.Hand
            };
            var body = new Label
            {
                Text = PreviewText(review), Dock = DockStyle.Fill, BackColor = FrostyTheme.PanelSoft,
                Font = Fonts.Body, Padding = new Padding(Px(10)), ForeColor = FrostyTheme.Text,
                AutoEllipsis = true, UseMnemonic = false, Cursor = Cursors.Hand
            };
            title.Click += (_, _) => ReadReview(review);
            body.Click += (_, _) => ReadReview(review);
            card.Controls.AddRange([body, title]);
            _recent.Controls.Add(card);
        }
        _recent.Controls.Add(new Label
        {
            Text = "MỚI ĐĂNG", Dock = DockStyle.Top, Height = Px(34), ForeColor = FrostyTheme.StoreWhite,
            Font = Fonts.Nav, Padding = new Padding(Px(14), Px(6), 0, 0)
        });
        _recent.ResumeLayout(true);
        LayoutRecent();
    }

    private static string PreviewText(ReviewDto review) =>
        string.Join(" ", (review.Content ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private void ApplyView()
    {
        _grid.ColumnHeadersVisible = !_cards;
        _grid.RowTemplate.Height = Px(_cards ? 168 : 34);
        foreach (DataGridViewRow row in _grid.Rows) row.Height = _grid.RowTemplate.Height;
        _grid.Invalidate();
        LayoutChanged?.Invoke();
    }

    private void PaintReview(object? sender, DataGridViewRowPrePaintEventArgs e)
    {
        if (!_cards || _grid.Rows[e.RowIndex].DataBoundItem is not ReviewDto review) return;
        e.Handled = true;
        var g = e.Graphics;
        var row = e.RowBounds;
        var fonts = Fonts;
        int pad = Px(12);
        bool positive = review.IsRecommended ?? review.Rating >= 4;
        var accent = positive ? FrostyTheme.Accent : FrostyTheme.ReviewNegative;
        const TextFormatFlags line = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding |
            TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
        using var gap = new SolidBrush(FrostyTheme.Panel);
        using var card = new SolidBrush(_grid.Rows[e.RowIndex].Selected ? FrostyTheme.ReviewSelected : FrostyTheme.PanelSoft);
        using var stripe = new SolidBrush(FrostyTheme.ReviewCard);
        using var badge = new SolidBrush(FrostyTheme.StoreWishlist);
        g.FillRectangle(gap, row);
        row.Height -= Px(10);
        g.FillRectangle(card, row);
        row.Inflate(-pad, -pad);
        int userW = Math.Min(Px(238), row.Width / 4);
        var avatar = new Rectangle(row.X, row.Y, Px(36), Px(36));
        g.FillRectangle(badge, avatar);
        var name = string.IsNullOrWhiteSpace(review.Username) ? "Người chơi" : review.Username;
        TextRenderer.DrawText(g, System.Globalization.StringInfo.GetNextTextElement(name), fonts.Price, avatar,
            FrostyTheme.StoreWhite, line | TextFormatFlags.HorizontalCenter);
        var username = new Rectangle(avatar.Right + Px(8), row.Y, userW - avatar.Width - pad, Px(20));
        TextRenderer.DrawText(g, name, fonts.Nav, username, FrostyTheme.Text, line);
        username.Offset(0, Px(20));
        TextRenderer.DrawText(g, new string('★', Math.Clamp(review.Rating, 0, 5)), fonts.Caption, username, accent, line);
        int x = row.Left + userW, w = row.Width - userW;
        var heading = new Rectangle(x, row.Top, w, Px(32));
        g.FillRectangle(stripe, heading);
        heading.Inflate(-Px(8), 0);
        TextRenderer.DrawText(g, positive ? "▲   Khuyên dùng" : "▼   Không khuyên dùng", fonts.Section,
            heading, accent, line);
        TextRenderer.DrawText(g, review.CreatedAt.ToString("dd/MM/yyyy HH:mm"), fonts.Caption, heading,
            FrostyTheme.TextMuted, line | TextFormatFlags.Right);
        int footer = row.Bottom - Px(22);
        var body = new Rectangle(x, heading.Bottom + Px(6), w, footer - heading.Bottom - Px(10));
        body.Height -= body.Height % fonts.Body.Height;
        TextRenderer.DrawText(g, PreviewText(review), fonts.Body, body, FrostyTheme.Text,
            TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        using var rule = new Pen(FrostyTheme.StoreDivider);
        g.DrawLine(rule, x, footer, row.Right, footer);
        TextRenderer.DrawText(g, $"{review.HelpfulCount:N0} người thấy hữu ích     ·     {review.FunnyCount:N0} lượt vui cười",
            fonts.Caption, new Rectangle(x, footer, w, Px(22)), FrostyTheme.TextMuted, line);
    }
}
