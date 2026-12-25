using System.ComponentModel;
using System.Drawing.Drawing2D;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Controls;

/// <summary>Dữ liệu một hàng game cho <see cref="GameRowControl"/> (UI tự gom từ DTO sẵn có, không đổi BLL).</summary>
public sealed record GameRowData
{
    public required int Id { get; init; }
    public required string Title { get; init; }
    public string GenresText { get; init; } = string.Empty;
    /// <summary>Dòng ngày hiển thị: ngày phát hành (Tìm kiếm) hoặc ngày thêm (Wishlist). Null = ẩn dòng.</summary>
    public string? DateText { get; init; }
    public string? CoverImagePath { get; init; }
    public required decimal Price { get; init; }
    /// <summary>Giá hiệu lực khi giảm (đã tính sale), null nếu không giảm.</summary>
    public decimal? SalePrice { get; init; }
    public int SteamReviewCount { get; init; }
    /// <summary>Khóa Steam (vd steam-pubg-battlegrounds) để lấy tỉ lệ tích cực từ steam-meta.json; null nếu DTO không có.</summary>
    public string? FrostyKey { get; init; }
    public int? RecommendedCount { get; init; }
    public int? TotalReviews { get; init; }
}

/// <summary>
/// Hàng game kiểu Steam (T4): capsule 184x69 bên trái (cover-crop, không méo, hiển thị
/// nhỏ hơn ảnh gốc 616px nên không phóng), ở giữa tên/thể loại/ngày, bên phải badge
/// đánh giá + khối giá. Hover đổi nền; bấm vào hàng phát <see cref="GameClicked"/>.
/// Ảnh tải qua <see cref="ImageCache"/>; khi đang tải chỉ có nền PanelStyle, không trắng.
/// </summary>
public sealed class GameRowControl : UserControl
{
    private readonly PictureBox _cover = new() { Size = new Size(184, 69), BackColor = FrostyTheme.PanelSoft, SizeMode = PictureBoxSizeMode.Normal };
    private readonly Label _lblTitle = new();
    private readonly Label _lblGenres = new();
    private readonly Label _lblDate = new();
    private readonly ReviewBadge _badge = new();
    private readonly PriceBlock _price = new();
    private readonly Button _btnDelete = new();
    private readonly Font _titleFont = new("Segoe UI", 11F, FontStyle.Bold);

    private GameRowData? _data;
    private bool _hovered;

    public event Action<int>? GameClicked;
    public event Action<int>? DeleteClicked;

    public GameRowControl()
    {
        Height = FrostyTheme.SearchRowHeight;
        BackColor = FrostyTheme.SearchRowBgSolid;
        Cursor = Cursors.Hand;

        _cover.Location = new Point(8, (FrostyTheme.SearchRowHeight - 69) / 2);
        _cover.Paint += Cover_Paint;
        Controls.Add(_cover);

        _lblTitle.Location = new Point(204, 8);
        _lblTitle.Font = _titleFont;
        _lblTitle.ForeColor = FrostyTheme.Text;
        _lblTitle.AutoEllipsis = true;
        Controls.Add(_lblTitle);

        _lblGenres.Location = new Point(204, 32);
        _lblGenres.Font = FrostyTheme.UiFont;
        _lblGenres.ForeColor = FrostyTheme.TextMuted;
        _lblGenres.AutoEllipsis = true;
        Controls.Add(_lblGenres);

        _lblDate.Location = new Point(204, 51);
        _lblDate.Font = FrostyTheme.UiFont;
        _lblDate.ForeColor = FrostyTheme.TextMuted;
        _lblDate.Visible = false;
        Controls.Add(_lblDate);

        _badge.Font = FrostyTheme.HeaderFont;
        _badge.AutoSize = false; // Đo chiều rộng bằng TextRenderer trong LayoutRight (AutoSize cập nhật chậm).
        Controls.Add(_badge);

        _price.Location = new Point(0, 20);
        Controls.Add(_price);

        _btnDelete.Text = "Xóa";
        _btnDelete.Size = new Size(64, 28);
        _btnDelete.FlatStyle = FlatStyle.Flat;
        _btnDelete.FlatAppearance.BorderColor = FrostyTheme.Border;
        _btnDelete.BackColor = FrostyTheme.Panel;
        _btnDelete.ForeColor = FrostyTheme.Text;
        _btnDelete.Font = FrostyTheme.UiFont;
        _btnDelete.Cursor = Cursors.Hand;
        _btnDelete.Visible = false;
        _btnDelete.Click += (_, _) => { if (_data is not null) DeleteClicked?.Invoke(_data.Id); };
        Controls.Add(_btnDelete);

        foreach (Control child in Controls)
            AttachRowEvents(child);

        MouseEnter += (_, _) => SetHovered(true);
        MouseLeave += (_, _) => SetHovered(false);
        Click += (_, _) => RaiseClicked();

        Resize += (_, _) => LayoutRight();
    }

    /// <summary>Hiện nút Xóa (gốc phải) — dùng cho Wishlist.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool ShowDeleteButton
    {
        get => _btnDelete.Visible;
        set { _btnDelete.Visible = value; LayoutRight(); }
    }

    /// <summary>T9c/T7: ẩn badge đánh giá (dùng cho Giỏ hàng — không có số review để tránh cắt tên game ở 1280).</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool HideReviewBadge
    {
        get => !_badge.Visible;
        set { _badge.Visible = !value; LayoutRight(); }
    }

    public GameRowData? Data => _data;

    public void Bind(GameRowData data, ImageCache cache)
    {
        _data = data;
        _lblTitle.Text = data.Title;
        _lblGenres.Text = data.GenresText;
        // Không có nhà phát hành thật để hiển thị (chưa map) thì ẩn hẳn dòng thay vì để khoảng trống (T8b).
        _lblGenres.Visible = !string.IsNullOrWhiteSpace(data.GenresText);
        _lblDate.Visible = !string.IsNullOrWhiteSpace(data.DateText);
        _lblDate.Text = data.DateText ?? string.Empty;
        _price.SetPrice(data.Price, data.SalePrice);
        if (data.RecommendedCount.HasValue && data.TotalReviews.HasValue)
            SetReviewCounts(data.RecommendedCount.Value, data.TotalReviews.Value);
        else
            _badge.Text = "Chưa đủ đánh giá";

        _ = cache.LoadIntoAsync(_cover, CapsulePath(data.CoverImagePath));
        LayoutRight();
    }

    /// <summary>Cập nhật badge sau khi đã tải số review thật (UI gọi bất đồng bộ).</summary>
    public void SetReviewCounts(int recommended, int total)
    {
        if (_data is null || IsDisposed) return;
        // Không có tổng Steam (vd WishlistItemDto) thì hiện tổng mẫu thay vì 0.
        var displayTotal = _data.SteamReviewCount > 0 ? _data.SteamReviewCount : total;
        double? ratio = SteamMeta.TryGetPositiveRatio(_data.FrostyKey, out var byKey) ? byKey : null;
        ratio ??= SteamMeta.TryGetPositiveRatioForCoverPath(_data.CoverImagePath, out var byAppId) ? byAppId : null;
        _badge.SetReviews(recommended, total, displayTotal, ratio);
        LayoutRight();
    }

    private void LayoutRight()
    {
        var right = ClientSize.Width - 12;
        if (_btnDelete.Visible)
        {
            _btnDelete.Location = new Point(right - _btnDelete.Width, 22);
            right -= _btnDelete.Width + 12;
        }
        // T10 Bước 2 (vòng 2): PriceBlock rộng đúng nội dung giá; tên game chiếm phần còn lại của hàng.
        _price.Width = Math.Max(90, _price.ContentWidth);
        _price.Location = new Point(right - _price.Width, 19);
        // Badge tự đo và tự vẽ bằng cùng TextRenderer/NoPadding (ReviewBadge.MeasureWidth) — T4b-1.
        _badge.Width = _badge.MeasureWidth() + 4;
        _badge.Height = 18;
        _badge.Location = new Point(right - _badge.Width, 1);

        // Phần giữa kết thúc trước cả badge lẫn khối giá: tránh nhãn tiêu đề (z-order trước)
        // chồng lên mép trái badge và xóa chữ khi vẽ nền trong suốt (T4b-1 tìm ra qua ảnh chụp).
        var middleRight = Math.Min(_price.Left, _badge.Left) - 12;
        var middleW = Math.Max(80, middleRight - 204);
        _lblTitle.Width = middleW;
        _lblGenres.Width = middleW;
        _lblDate.Width = middleW;
    }

    private void SetHovered(bool hovered)
    {
        if (_hovered == hovered) return;
        _hovered = hovered;
        BackColor = hovered ? FrostyTheme.AccentDark : FrostyTheme.SearchRowBgSolid;
        _cover.Invalidate();
    }

    private void AttachRowEvents(Control control)
    {
        if (control == _btnDelete) return; // Nút Xóa không kích hoạt mở chi tiết.
        control.Click += (_, _) => RaiseClicked();
        control.MouseEnter += (_, _) => SetHovered(true);
        control.MouseLeave += (_, _) => SetHovered(false);
        control.Cursor = Cursors.Hand;
        foreach (Control child in control.Controls)
            AttachRowEvents(child);
    }

    private void RaiseClicked()
    {
        if (_data is not null) GameClicked?.Invoke(_data.Id);
    }

    /// <summary>Đường dẫn capsule 616x353 nếu đã tải ở T1, không có thì giữ cover.jpg.</summary>
    private static string? CapsulePath(string? cover)
    {
        if (string.IsNullOrWhiteSpace(cover)) return null;
        var capsule = cover.Replace("cover.jpg", "capsule_616x353.jpg");
        return SteamGameCard.ResolveImagePath(capsule) is not null ? capsule : cover;
    }

    private void Cover_Paint(object? sender, PaintEventArgs e)
    {
        var bounds = _cover.ClientRectangle;
        if (_cover.Image is not null)
        {
            // Cover-crop giữa ảnh như capsule Steam: không méo; hiển thị 184px < gốc 616px nên không phóng.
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

        // T9c Bước 1: thiếu ảnh thật thì dùng bìa sinh tự động thay ô xanh phẳng.
        GeneratedCover.Draw(e.Graphics, bounds, _data?.Title);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _titleFont.Dispose();
        base.Dispose(disposing);
    }
}
