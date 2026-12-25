using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Shared;

/// <summary>
/// Form thử nghiệm T3c: hiện cả 4 control dùng chung (ImageCache, ReviewBadge,
/// PriceBlock, DarkScrollPanel). Chỉ chạy khi biến môi trường PIPEHUB_DEMO=1
/// (xem Program.cs) — không gắn vào điều hướng chính của app.
/// </summary>
public sealed class ControlsDemoForm : Form
{
    private readonly ImageCache _cache = new(ImageCacheCapacity);
    private const int ImageCacheCapacity = 200;

    private readonly PictureBox[] _demoPics =
    {
        new() { Size = new Size(232, 118), BackColor = FrostyTheme.PanelSoft, SizeMode = PictureBoxSizeMode.Zoom },
        new() { Size = new Size(232, 118), BackColor = FrostyTheme.PanelSoft, SizeMode = PictureBoxSizeMode.Zoom },
        new() { Size = new Size(232, 118), BackColor = FrostyTheme.PanelSoft, SizeMode = PictureBoxSizeMode.Zoom },
    };
    private static readonly string[] DemoCoverPaths =
    {
        "/images/games/steam/730/cover.jpg",
        "/images/games/steam/1245620/cover.jpg",
        "/images/games/steam/620/cover.jpg",
    };

    public ControlsDemoForm()
    {
        Text = "Demo control dùng chung (T3c)";
        ClientSize = new Size(1280, 800);
        MinimumSize = new Size(900, 600);
        Font = FrostyTheme.UiFont;
        AutoScaleMode = AutoScaleMode.Dpi;
        if (Environment.GetEnvironmentVariable("PIPEHUB_OFFSCREEN") == "1")
        {
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-3200, -200);
            WindowState = FormWindowState.Normal;
        }

        var title = new Label
        {
            Text = "Demo control dùng chung — T3c",
            Dock = DockStyle.Top,
            Height = 36,
            Padding = new Padding(16, 10, 0, 0),
            Font = new Font("Segoe UI", 14F, FontStyle.Bold),
            ForeColor = Color.White
        };

        // ImageCache: 3 ảnh bìa tải qua cache.
        var cacheLabel = SectionLabel("ImageCache (tải bất đồng bộ, tối đa 200 ảnh)");
        var picRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 150,
            Padding = new Padding(16, 4, 0, 0),
            WrapContents = false
        };
        for (var i = 0; i < _demoPics.Length; i++)
        {
            _demoPics[i].Margin = new Padding(0, 0, 12, 0);
            picRow.Controls.Add(_demoPics[i]);
        }

        // ReviewBadge: các mức theo tỉ lệ mẫu.
        var badgeLabel = SectionLabel("ReviewBadge (mức theo tỉ lệ đề xuất của mẫu review)");
        var badgeRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 34,
            Padding = new Padding(16, 4, 0, 0),
            WrapContents = false
        };
        var badges = new (int Rec, int Total, int? Display)[]
        {
            (19, 20, 843737),
            (16, 20, 1234),
            (14, 20, null),
            (11, 20, null),
            (5, 20, null),
            (1, 3, null),
        };
        var badgeControls = new List<(ReviewBadge Badge, int Rec, int Total, int? Display)>();
        foreach (var (rec, total, display) in badges)
        {
            var badge = new ReviewBadge { Margin = new Padding(0, 0, 18, 0) };
            badgeRow.Controls.Add(badge);
            badgeControls.Add((badge, rec, total, display));
        }

        // PriceBlock: giảm giá / không giảm / miễn phí.
        var priceLabel = SectionLabel("PriceBlock (chip #4c6b22 + giá lime khi giảm)");
        var priceRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 72,
            Padding = new Padding(16, 10, 0, 0),
            WrapContents = false
        };
        var pb1 = new PriceBlock { Margin = new Padding(0, 0, 16, 0) };
        pb1.SetPrice(990000, 643500);
        var pb2 = new PriceBlock { Margin = new Padding(0, 0, 16, 0) };
        pb2.SetPrice(240000, null);
        var pb3 = new PriceBlock { Margin = new Padding(0, 0, 16, 0) };
        pb3.SetPrice(0, null);
        priceRow.Controls.AddRange(new Control[] { pb1, pb2, pb3 });

        // GameRowControl: hàng game 72px kiểu Steam (chưa gắn trang thật ở bước này).
        var rowLabel = SectionLabel("GameRowControl (hàng 72px, capsule + badge + giá)");
        var rowHost = new Panel { Dock = DockStyle.Top, Height = 172, Padding = new Padding(16, 4, 0, 0) };
        var demoRow1 = new GameRowControl
        {
            Location = new Point(16, 4),
            Width = 940,
            Margin = new Padding(0)
        };
        demoRow1.Bind(new GameRowData
        {
            Id = 730,
            Title = "Counter-Strike 2",
            GenresText = "FPS · Nhiều người chơi",
            DateText = "Phát hành: 21/08/2012",
            CoverImagePath = "/images/games/steam/730/cover.jpg",
            Price = 0,
            SalePrice = null,
            SteamReviewCount = 2657766,
            RecommendedCount = 19,
            TotalReviews = 20,
        }, _cache);
        var demoRow2 = new GameRowControl
        {
            Location = new Point(16, 84),
            Width = 940,
            Margin = new Padding(0)
        };
        demoRow2.Bind(new GameRowData
        {
            Id = 1245620,
            Title = "ELDEN RING",
            GenresText = "Nhập vai · Hành động",
            DateText = "Phát hành: 25/02/2022",
            CoverImagePath = "/images/games/steam/1245620/cover.jpg",
            Price = 990000,
            SalePrice = 643500,
            SteamReviewCount = 843737,
            RecommendedCount = 17,
            TotalReviews = 20,
        }, _cache);
        rowHost.Controls.Add(demoRow1);
        rowHost.Controls.Add(demoRow2);

        // DarkScrollPanel: vùng cuộn tối với nhiều dòng mẫu.
        var scrollLabel = SectionLabel("DarkScrollPanel (cuộn chuột / kéo thumb bên phải)");
        var scroller = new DarkScrollPanel { Dock = DockStyle.Fill, Margin = new Padding(16, 4, 16, 16) };
        for (var i = 1; i <= 40; i++)
        {
            scroller.Content.Controls.Add(new Label
            {
                Text = $"Dòng mẫu {i:00}",
                Location = new Point(12, (i - 1) * 32),
                Size = new Size(500, 24),
                ForeColor = FrostyTheme.Text
            });
        }

        // Dock.Top xếp ngược thứ tự thêm: thêm từ dưới lên trên.
        Controls.Add(scroller);
        Controls.Add(scrollLabel);
        Controls.Add(rowHost);
        Controls.Add(rowLabel);
        Controls.Add(priceRow);
        Controls.Add(priceLabel);
        Controls.Add(badgeRow);
        Controls.Add(badgeLabel);
        Controls.Add(picRow);
        Controls.Add(cacheLabel);
        Controls.Add(title);

        FrostyTheme.ApplyAll(this);

        // ApplyAll ghi đè ForeColor của label — áp lại màu mức đánh giá sau cùng.
        foreach (var (badge, rec, total, display) in badgeControls)
            badge.SetReviews(rec, total, display);

        Load += async (_, _) =>
        {
            for (var i = 0; i < _demoPics.Length; i++)
                await _cache.LoadIntoAsync(_demoPics[i], DemoCoverPaths[i]);
        };
    }

    private static Label SectionLabel(string text) => new()
    {
        Dock = DockStyle.Top,
        Height = 28,
        Padding = new Padding(16, 8, 0, 0),
        Text = text,
        Font = new Font("Segoe UI", 11F, FontStyle.Bold),
        ForeColor = FrostyTheme.Text
    };

    protected override void Dispose(bool disposing)
    {
        if (disposing) _cache.Dispose();
        base.Dispose(disposing);
    }
}
