using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Controls;

/// <summary>Mỗi dòng giữ ảnh, giá, trạng thái bán và thao tác riêng cho một game.</summary>
public sealed class CartRowControl : UserControl
{
    private readonly PictureBox _cover = new() { Dock = DockStyle.Left };
    private readonly Label _title;
    private readonly Label _status;
    private readonly PriceBlock _price = new();
    private readonly Button _move;
    private readonly Button _delete;
    private readonly Panel _body = new() { Dock = DockStyle.Fill };
    private readonly Panel _actions = new() { Dock = DockStyle.Bottom };

    public event Action<int>? DeleteClicked;
    internal event Action<int>? GameClicked;
    internal event Action<int>? MoveClicked;
    public int GameId { get; private set; }

    public CartRowControl()
    {
        Tag = FrostyTheme.StoreStyled;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = FrostyTheme.SearchResult;
        DoubleBuffered = true;
        var fonts = FrostyTheme.StoreText(DeviceDpi);
        _title = new Label { Font = fonts.Section, ForeColor = FrostyTheme.StoreWhite, AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false, Cursor = Cursors.Hand };
        _status = new Label { Font = fonts.Caption, AutoEllipsis = true, UseMnemonic = false };
        _move = Link("Chuyển sang Yêu thích");
        _delete = Link("Xóa");
        _move.Click += (_, _) => MoveClicked?.Invoke(GameId);
        _delete.Click += (_, _) => DeleteClicked?.Invoke(GameId);
        _actions.Controls.AddRange([_move, _delete]);
        _body.Controls.AddRange([_title, _status, _price, _actions]);
        Controls.AddRange([_body, _cover]);
        _cover.Width = Px(222);
        _cover.Cursor = Cursors.Hand;
        _cover.Paint += (_, e) =>
        {
            var bounds = _cover.ClientRectangle;
            if (_cover.Image is not { } image)
            {
                GeneratedCover.Draw(e.Graphics, bounds, _title.Text);
                return;
            }
            // Giữ trọn logo ở mép bìa, kể cả khi tỷ lệ ảnh khác khung.
            var scale = Math.Min(1.2, Math.Min((double)bounds.Width / image.Width, (double)bounds.Height / image.Height));
            int w = (int)Math.Round(image.Width * scale);
            int h = (int)Math.Round(image.Height * scale);
            e.Graphics.Clear(FrostyTheme.StorePrice);
            if (w == 0 || h == 0) return;
            e.Graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            e.Graphics.DrawImage(image, (bounds.Width - w) / 2, (bounds.Height - h) / 2, w, h);
        };
        foreach (var surface in new Control[] { this, _body, _cover, _title, _status, _actions })
        {
            surface.Click += (_, _) => GameClicked?.Invoke(GameId);
            surface.MouseEnter += (_, _) => BackColor = FrostyTheme.StoreTab;
            surface.MouseLeave += (_, _) =>
            {
                if (!ClientRectangle.Contains(PointToClient(Cursor.Position))) BackColor = FrostyTheme.SearchResult;
            };
        }
        Resize += (_, _) => _cover.Width = Math.Min(Px(222), Width / 3);
        _body.Resize += (_, _) => Arrange();
        Width = Px(720);
        DpiChangedAfterParent += (_, _) => Arrange();
        Height = Px(104);
    }

    private int Px(int value) => FrostyTheme.StorePixels(value, DeviceDpi);

    private Button Link(string text)
    {
        var link = new Button
        {
            Dock = DockStyle.Right, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlatStyle = FlatStyle.Flat, Font = FrostyTheme.StoreText(DeviceDpi).Caption,
            ForeColor = FrostyTheme.StoreAction, Text = text, Cursor = Cursors.Hand,
            Padding = new Padding(Px(6), 0, Px(6), 0), UseVisualStyleBackColor = false
        };
        link.FlatAppearance.BorderSize = 0;
        link.FlatAppearance.MouseOverBackColor = FrostyTheme.StoreWishlist;
        return link;
    }

    internal void Bind(CartItemDto item, GameDto? game, string? issue, ImageCache cache)
    {
        GameId = item.GameId;
        _title.Text = AccessibleName = item.Title;
        _move.Visible = game != null;
        _move.AccessibleName = $"Chuyển {item.Title} sang Yêu thích";
        _delete.AccessibleName = $"Xóa {item.Title} khỏi giỏ";
        _status.Text = issue ?? (item.UnitPrice == 0 ? "Miễn phí  ·  Thêm vào thư viện" :
            string.IsNullOrWhiteSpace(game?.Platform) ? "Bản kỹ thuật số" : game.Platform);
        _status.ForeColor = issue == null ? FrostyTheme.TextMuted : FrostyTheme.ReviewNegative;
        bool sale = game != null && item.UnitPrice < game.Price;
        _price.SetPrice(sale ? game!.Price : item.UnitPrice, sale ? item.UnitPrice : null);
        _ = cache.LoadIntoAsync(_cover, item.CoverImagePath);
        Arrange();
    }

    private void Arrange()
    {
        _actions.Height = Px(33);
        _price.LayoutCheckout(Px(39));
        int gap = Px(12);
        _price.Location = new Point(_body.Width - _price.Width - gap, Px(13));
        int width = Math.Max(1, _price.Left - 2 * gap);
        _title.SetBounds(gap, Px(6), width, Px(31));
        _status.SetBounds(gap, _title.Bottom, width, Px(26));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _cover.Image?.Dispose();
        base.Dispose(disposing);
    }
}
