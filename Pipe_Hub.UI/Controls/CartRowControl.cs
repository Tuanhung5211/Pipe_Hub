using System.Drawing.Drawing2D;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Controls;

/// <summary>
/// Hàng giỏ hàng tự vẽ (T11 Bước 1, thay GameRowControl cho riêng Giỏ hàng):
/// ảnh bìa 184x69 trái, tên game chiếm toàn bộ bề rộng còn lại sau khi trừ đúng
/// bề rộng đo của khối giá và liên kết "Xóa", giá phải, liên kết Xóa ở mép phải.
/// Hover đổi nền theo SearchRowBg (đậm dần); thiếu ảnh dùng GeneratedCover.
/// </summary>
public sealed class CartRowControl : UserControl
{
    private readonly PictureBox _cover = new() { Location = new Point(8, 2), Size = new Size(184, 69), SizeMode = PictureBoxSizeMode.Normal };
    private readonly Font _titleFont = new("Segoe UI", 11F, FontStyle.Bold);
    private readonly Font _priceFont = new("Segoe UI", 11F, FontStyle.Bold);
    private readonly Font _deleteFont = FrostyTheme.UiFont;
    private bool _hovered;
    private string _title = string.Empty;
    private decimal _unitPrice;
    private string? _coverPath;

    public event Action<int>? DeleteClicked;
    public int GameId { get; private set; }

    public CartRowControl()
    {
        Height = FrostyTheme.SearchRowHeight;
        BackColor = FrostyTheme.SearchRowBgSolid;
        Cursor = Cursors.Hand;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);

        _cover.Paint += Cover_Paint;
        Controls.Add(_cover);

        MouseEnter += (_, _) => SetHovered(true);
        MouseLeave += (_, _) => SetHovered(false);
    }

    public void Bind(int gameId, string title, decimal unitPrice, string? coverImagePath, ImageCache cache)
    {
        GameId = gameId;
        _title = title;
        _unitPrice = unitPrice;
        _coverPath = coverImagePath;
        _ = cache.LoadIntoAsync(_cover, CapsulePath(coverImagePath));
        Invalidate();
    }

    private void SetHovered(bool hovered)
    {
        if (_hovered == hovered) return;
        _hovered = hovered;
        BackColor = hovered ? FrostyTheme.AccentDark : FrostyTheme.SearchRowBgSolid;
        Invalidate();
        _cover.Invalidate();
    }

    private static string? CapsulePath(string? cover)
    {
        if (string.IsNullOrWhiteSpace(cover)) return null;
        var capsule = cover.Replace("cover.jpg", "capsule_616x353.jpg");
        return SteamGameCard.ResolveImagePath(capsule) is not null ? capsule : cover;
    }

    private Rectangle DeleteRect
    {
        get
        {
            var w = TextRenderer.MeasureText("Xóa", _deleteFont, new Size(int.MaxValue, 0), TextFormatFlags.NoPadding).Width + 16;
            return new Rectangle(ClientSize.Width - 12 - w, (ClientSize.Height - 28) / 2, w, 28);
        }
    }

    private Rectangle PriceRect
    {
        get
        {
            var text = _unitPrice <= 0 ? "Miễn phí" : $"{_unitPrice:N0}đ";
            var w = TextRenderer.MeasureText(text, _priceFont, new Size(int.MaxValue, 0), TextFormatFlags.NoPadding).Width + 8;
            return new Rectangle(DeleteRect.Left - 12 - w, (ClientSize.Height - 24) / 2, w, 24);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.Clear(BackColor);

        // Tên game: toàn bộ phần còn lại sau ảnh bìa tới trước khối giá, căn giữa theo chiều dọc (T13 mục 4).
        var priceRect = PriceRect;
        var titleRect = new Rectangle(
            _cover.Right + 12,
            (ClientSize.Height - 24) / 2,
            Math.Max(40, priceRect.Left - 12 - (_cover.Right + 12)),
            24);
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
        TextRenderer.DrawText(e.Graphics, _title, _titleFont, titleRect, FrostyTheme.Text, flags);

        // Giá: căn phải trong PriceRect.
        var priceText = _unitPrice <= 0 ? "Miễn phí" : $"{_unitPrice:N0}đ";
        TextRenderer.DrawText(e.Graphics, priceText, _priceFont, priceRect,
            _unitPrice <= 0 ? FrostyTheme.Text : FrostyTheme.Lime,
            flags | TextFormatFlags.Right);

        // Liên kết Xóa ở mép phải.
        var deleteRect = DeleteRect;
        TextRenderer.DrawText(e.Graphics, "Xóa", _deleteFont,
            new Rectangle(deleteRect.X, deleteRect.Y + 4, deleteRect.Width, 20),
            _hovered ? Color.White : FrostyTheme.TextMuted,
            flags | TextFormatFlags.HorizontalCenter);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // OnPaint tự Clear(BackColor).
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (DeleteRect.Contains(e.Location))
            DeleteClicked?.Invoke(GameId);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _titleFont.Dispose();
            _priceFont.Dispose();
        }
        base.Dispose(disposing);
    }

    private void Cover_Paint(object? sender, PaintEventArgs e)
    {
        var bounds = _cover.ClientRectangle;
        if (_cover.Image is not null)
        {
            var img = _cover.Image;
            if (img.Width > 0 && img.Height > 0 && bounds.Width > 0 && bounds.Height > 0)
            {
                var scale = Math.Max((double)bounds.Width / img.Width, (double)bounds.Height / img.Height);
                var w = (int)(img.Width * scale);
                var h = (int)(img.Height * scale);
                var x = (bounds.Width - w) / 2;
                var y = (bounds.Height - h) / 2;
                e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                e.Graphics.DrawImage(img, x, y, w, h);
            }
            return;
        }

        GeneratedCover.Draw(e.Graphics, bounds, _title);
    }
}
