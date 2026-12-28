using System.Drawing;
using System.Windows.Forms;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Controls;

/// <summary>
/// Thẻ game kiểu capsule của Steam: ảnh bìa chiếm phần lớn thẻ,
/// tiêu đề + nhà phát hành, giá sale nổi bật kèm chip giảm giá và mức đánh giá.
/// Bấm vào thẻ mở chi tiết game (qua callback do form cha truyền vào).
/// </summary>
public class SteamGameCard : UserControl
{
    private readonly int _gameId;
    private readonly Action<int> _onClicked;

    /// <summary>Game của thẻ — form cha dùng để phát trailer khi hover.</summary>
    public GameDto Game { get; }

    /// <summary>Di chuột vào thẻ (ảnh bìa) — form cha mở preview trailer.</summary>
    public event EventHandler? HoverStarted;

    /// <summary>Form cha kiểm tra vị trí con trỏ trước khi tắt preview.</summary>
    public event EventHandler? HoverEnded;
    private readonly PictureBox _cover = new() { Dock = DockStyle.Top, Height = 118, SizeMode = PictureBoxSizeMode.Normal };
    private readonly ImageCache? _cache;
    private bool _hovered;
    private double _zoomFactor = 1.0;
    private readonly System.Windows.Forms.Timer _zoomTimer = new() { Interval = 30 };
    // PERF: giới hạn số truy vấn badge đánh giá chạy đồng thời (tránh ~150 query dồn dập khi dựng lưới thẻ).
    private static readonly SemaphoreSlim BadgeGate = new(4);

    public SteamGameCard(GameDto game, Action<int> onClicked, IReviewService? reviewService = null, ImageCache? cache = null)
    {
        _gameId = game.Id;
        _onClicked = onClicked;
        _cache = cache;
        Game = game;
        GameTitleForPaint = game.Title;

        Size = new Size(232, 214); // cover 118 + tên 26 + NPH 17 + giá 26 + badge đánh giá 22 + đệm 5 — hết thanh rỗng đáy thẻ.
        Region = new Region(FrostyTheme.RoundedRect(new Rectangle(0, 0, Width, Height), 8));
        Margin = new Padding(8);
        BackColor = FrostyTheme.Panel;
        ForeColor = FrostyTheme.Text;
        Font = FrostyTheme.UiFont;
        Cursor = Cursors.Hand;

        _cover.BackColor = FrostyTheme.PanelSoft;
        _cover.Paint += Cover_Paint;
        TryLoadCover(game.CoverImagePath);

        var title = new Label
        {
            Dock = DockStyle.Top,
            Height = 26,
            Padding = new Padding(8, 3, 8, 0),
            Font = new Font("Segoe UI", 10F, FontStyle.Bold),
            ForeColor = FrostyTheme.Text,
            BackColor = FrostyTheme.Panel,
            Text = game.Title,
            AutoEllipsis = true
        };

        var publisher = new Label
        {
            Dock = DockStyle.Top,
            Height = 17,
            Padding = new Padding(8, 0, 8, 0),
            ForeColor = FrostyTheme.TextMuted,
            BackColor = FrostyTheme.Panel,
            Text = FrostyTheme.DisplayPublisher(game.PublisherName, string.Join(", ", game.GenreNames.Take(3))),
            AutoEllipsis = true
        };

        var now = DateTime.UtcNow;
        var hasSale = game.SalePrice.HasValue
            && (game.SaleStartAt is null || game.SaleStartAt.Value <= now)
            && (game.SaleEndAt is null || game.SaleEndAt.Value >= now)
            && game.Price > 0;
        var effective = hasSale ? game.SalePrice!.Value : game.Price;
        var discountPercent = hasSale
            ? (int)Math.Round((1 - (double)game.SalePrice!.Value / (double)game.Price) * 100)
            : 0;

        // Hàng giá kiểu Steam: chip giảm giá đứng trước, giá sale màu lime, giá gốc gạch ngang.
        var priceRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 26,
            BackColor = FrostyTheme.Panel,
            // T13 mục 2: thụt trái 8px thẳng với tiêu đề/badge để các hàng giá căn thẳng hàng.
            Padding = new Padding(8, 3, 8, 0),
            WrapContents = false
        };

        var lblPrice = new Label
        {
            AutoSize = true,
            Margin = new Padding(0, 1, 4, 0),
            Font = new Font("Segoe UI", 10F, FontStyle.Bold),
            ForeColor = hasSale ? FrostyTheme.Lime : FrostyTheme.Text,
            BackColor = FrostyTheme.Panel,
            Text = effective <= 0 ? "Miễn phí" : $"{effective:N0}đ"
        };
        priceRow.Controls.Add(lblPrice);

        if (hasSale)
        {
            var original = new Label
            {
                AutoSize = true,
                Margin = new Padding(0, 3, 0, 0),
                Font = new Font("Segoe UI", 9F, FontStyle.Strikeout),
                ForeColor = FrostyTheme.TextMuted,
                BackColor = FrostyTheme.Panel,
                Text = $"{game.Price:N0}đ"
            };
            priceRow.Controls.Add(original);
        }

        var reviews = new ReviewBadge
        {
            // T13 mục 2: AutoSize=false để nền badge che kín cả hàng — tránh lộ bóng thẻ
            // thành ô tối thừa ở cuối dòng đánh giá (badge mặc định AutoSize co theo chữ).
            AutoSize = false,
            Dock = DockStyle.Top,
            Height = 22,
            Padding = new Padding(8, 1, 8, 0),
            BackColor = FrostyTheme.Panel,
            Font = FrostyTheme.UiFont
        };

        // T13 mục 2: badge ẩn (chưa đủ đánh giá) thì thu thẻ bớt 22px — không còn ô tối thừa ở đáy thẻ.
        reviews.VisibleChanged += (s, e) => Height = reviews.Visible ? 214 : 192;

        // Dock.Top xếp ngược thứ tự thêm: thêm từ dưới lên để ảnh bìa nằm trên cùng.
        Controls.Add(reviews);
        Controls.Add(priceRow);
        Controls.Add(publisher);
        Controls.Add(title);
        Controls.Add(_cover);

        // Badge giảm giá đè lên góc dưới-trái ảnh bìa như thẻ Ưu đãi đặc biệt của Steam.
        if (hasSale)
        {
            var badge = new Label
            {
                AutoSize = true,
                Location = new Point(8, 90),
                Padding = new Padding(5, 2, 5, 2),
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                // Chip sáng của trang chủ Steam (#a1cd44, chữ đen) — STEAM_REF đo DOM home discountPct.
                BackColor = FrostyTheme.DiscountBright,
                ForeColor = Color.Black,
                Text = $"-{discountPercent}%"
            };
            Controls.Add(badge);
            badge.BringToFront();
        }

        foreach (Control child in Controls) AttachClick(child);
        Click += (_, _) => _onClicked(_gameId);
        MouseEnter += (_, _) => { _hovered = true; _zoomTimer.Start(); Invalidate(); };
        MouseLeave += (_, _) => { _hovered = false; _zoomTimer.Start(); Invalidate(); };
        _zoomTimer.Tick += ZoomTimer_Tick;
        MouseEnter += (s, e) => HoverStarted?.Invoke(this, EventArgs.Empty);
        MouseLeave += (s, e) => HoverEnded?.Invoke(this, EventArgs.Empty);

        if (reviewService is not null)
            _ = LoadBadgeCountsAsync(reviewService, reviews, game);
    }

    private async Task LoadBadgeCountsAsync(IReviewService reviewService, ReviewBadge badge, GameDto game)
    {
        await BadgeGate.WaitAsync();
        try
        {
            var items = await reviewService.GetByGameAsync(game.Id);
            if (IsDisposed) return;
            badge.SetReviews(
                items.Count(r => r.IsRecommended == true),
                items.Count,
                game.SteamReviewCount > 0 ? game.SteamReviewCount : null,
                SteamMeta.TryGetPositiveRatio(game.FrostyKey, out var ratio) ? ratio : null);
        }
        catch
        {
            // Giữ nguyên "Chưa đủ đánh giá" khi không tải được số review.
        }
        finally
        {
            BadgeGate.Release();
        }
    }

    public string GameTitleForPaint { get; private set; } = string.Empty;

    /// <summary>PictureBox ảnh bìa — form cha dùng để định vị preview trailer khi hover.</summary>
    public PictureBox CoverBox => _cover;

    private void AttachClick(Control control)
    {
        control.Click += (_, _) => _onClicked(_gameId);
        control.MouseEnter += (_, _) => HoverStarted?.Invoke(this, EventArgs.Empty);
        control.MouseLeave += (_, _) => HoverEnded?.Invoke(this, EventArgs.Empty);
        control.Cursor = Cursors.Hand;
        foreach (Control child in control.Controls) AttachClick(child);
    }

    private void TryLoadCover(string? path)
    {
        if (_cache is not null)
        {
            _ = _cache.LoadIntoAsync(_cover, path);
            return;
        }

        var resolved = ResolveImagePath(path);
        if (resolved is null) return;

        // Tải ảnh bìa bất đồng bộ để 150+ thẻ hiện ngay khung rồi ảnh hiện sau,
        // tránh đơ UI/thi thoảng chụp phải trang trống khi dựng cả lưới thẻ.
        _ = Task.Run(() =>
        {
            try
            {
                using var src = Image.FromFile(resolved);
                var copy = new Bitmap(src);
                if (!IsDisposed && !Disposing)
                {
                    BeginInvoke(() =>
                    {
                        _cover.Image?.Dispose();
                        _cover.Image = copy;
                    });
                }
                else
                {
                    copy.Dispose();
                }
            }
            catch
            {
                // Không đọc được ảnh bìa → Paint vẽ placeholder.
            }
        });
    }

    /// <summary>Đường dẫn ảnh trong DB có thể dạng web "/images/..." — thử thêm cạnh exe.</summary>
    internal static string? ResolveImagePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        if (File.Exists(path)) return path;

        var relative = path.TrimStart('/', '\\');
        var candidate = Path.Combine(AppContext.BaseDirectory, relative);
        return File.Exists(candidate) ? candidate : null;
    }

    private void ZoomTimer_Tick(object? sender, EventArgs e)
    {
        var target = _hovered ? 1.12 : 1.0;
        if (Math.Abs(_zoomFactor - target) < 0.001)
        {
            _zoomFactor = target;
            _zoomTimer.Stop();
        }
        else
        {
            _zoomFactor += Math.Sign(target - _zoomFactor) * 0.03;
            _zoomFactor = Math.Clamp(_zoomFactor, 1.0, 1.12);
        }
        _cover.Invalidate();
    }

    private void Cover_Paint(object? sender, PaintEventArgs e)
    {
        if (_cover.Image is not null)
        {
            // Zoom nhẹ khi hover: phóng ảnh bìa thêm tối đa 12% rồi cắt giữa khung (không méo hình).
            var img = _cover.Image;
            var bounds = _cover.ClientRectangle;
            if (img.Width > 0 && img.Height > 0 && bounds.Width > 0 && bounds.Height > 0)
            {
                var scale = Math.Max((double)bounds.Width / img.Width, (double)bounds.Height / img.Height) * _zoomFactor;
                var w = (int)(img.Width * scale);
                var h = (int)(img.Height * scale);
                var x = (bounds.Width - w) / 2;
                var y = (bounds.Height - h) / 2;
                e.Graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
                e.Graphics.DrawImage(img, x, y, w, h);
            }
            return;
        }

        // T9 Bước 7: game thiếu ảnh thật dùng bìa sinh tự động (gradient theo hash tên).
        GeneratedCover.Draw(e.Graphics, _cover.ClientRectangle, GameTitleForPaint);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        Region?.Dispose();
        Region = new Region(FrostyTheme.RoundedRect(new Rectangle(0, 0, Width, Height), 8));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);

        // Đổ bóng mềm dưới thẻ khi hover — cảm giác thẻ "nâng lên" như bản web.
        using (var shadowPath = FrostyTheme.RoundedRect(new Rectangle(3, 4, Width - 5, Height - 6), 8))
        using (var shadowBrush = new SolidBrush(Color.FromArgb(_hovered ? 90 : 50, 0, 0, 0)))
        {
            e.Graphics.FillPath(shadowBrush, shadowPath);
        }

        using var pen = new Pen(_hovered ? FrostyTheme.Accent : FrostyTheme.Border, _hovered ? 2f : 1f);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _zoomTimer?.Dispose();
            _cover.Image?.Dispose();
        }
        base.Dispose(disposing);
    }
}
