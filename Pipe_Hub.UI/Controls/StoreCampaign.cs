using System.Drawing.Drawing2D;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Controls;

internal static class StorePromotion
{
    internal const string DeepSale = "deep-sale";
    internal const int MinimumDiscount = 80;
    internal static string Heading => $"Giảm từ {MinimumDiscount}% trở lên";

    internal static bool IsSaleActive(GameDto game, DateTime now) =>
        game.SalePrice.HasValue && game.Price > 0 && game.SalePrice.Value < game.Price
        && (game.SaleStartAt is null || game.SaleStartAt <= now)
        && (game.SaleEndAt is null || game.SaleEndAt >= now);

    internal static decimal EffectivePrice(GameDto game) =>
        IsSaleActive(game, DateTime.UtcNow) ? game.SalePrice!.Value : game.Price;

    // So sánh giá gốc, không làm tròn phần trăm trước khi lọc.
    internal static bool IsDeepSale(GameDto game, DateTime now) =>
        IsSaleActive(game, now) && game.SalePrice * 100 <= game.Price * (100 - MinimumDiscount);
}

/// <summary>Băng sự kiện dẫn đến danh sách ưu đãi. Nền được vẽ một lần cho mỗi kích thước.</summary>
internal sealed class StoreCampaign : Button
{
    private Bitmap? _sky;
    private readonly bool _winter = DateTime.Today.Month is 12 or 1 or 2;

    public StoreCampaign()
    {
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        AccessibleName = "Xem tất cả ưu đãi";
        Text = _winter ? "ƯU ĐÃI MÙA ĐÔNG" : "TÂM ĐIỂM ƯU ĐÃI";
        BackColor = FrostyTheme.CampaignBase;
        DoubleBuffered = true;
    }

    private Bitmap PaintSky()
    {
        var sky = new Bitmap(Width, Height);
        using var g = Graphics.FromImage(sky);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var gradient = new LinearGradientBrush(ClientRectangle, FrostyTheme.Twilight,
            FrostyTheme.CampaignHorizon, LinearGradientMode.Vertical);
        gradient.InterpolationColors = new ColorBlend
        {
            Colors = [FrostyTheme.Twilight, FrostyTheme.SkyGlow, FrostyTheme.Ice, FrostyTheme.CampaignHorizon],
            Positions = [0f, .32f, .64f, 1f]
        };
        g.FillRectangle(gradient, ClientRectangle);
        var random = new Random(2401);
        using var moon = new SolidBrush(FrostyTheme.Ice);
        int radius = Math.Min(Height / 8, Width / 15);
        g.FillEllipse(moon, Width * 3 / 4, Height / 8, radius * 2, radius * 2);
        using var mist = new SolidBrush(Color.FromArgb(36, FrostyTheme.Ice));
        for (int i = 1; i <= 3; i++)
        {
            int halo = radius * i / 4;
            g.FillEllipse(mist, Width * 3 / 4 - halo, Height / 8 - halo, 2 * (radius + halo), 2 * (radius + halo));
        }

        // Đỉnh núi hai bên và sườn núi sáng hướng về mặt trăng.
        using var mountain = new SolidBrush(Color.FromArgb(145, FrostyTheme.Twilight));
        using var snow = new SolidBrush(Color.FromArgb(190, FrostyTheme.CampaignSnow));
        for (int x = 0; x < Width + Height; x += Math.Max(1, Height / 3))
        {
            int peak = (int)(Height * (.32 + .28 * Math.Sin(Math.PI * x / Width) + random.NextDouble() * .12));
            int span = (int)(Height * (.45 + random.NextDouble() * .55));
            var top = new Point(x, peak);
            g.FillPolygon(mountain, new Point[] { new(x - span, Height), top, new(x + span, Height) });
            g.FillPolygon(snow, new Point[] { top, new(x + span, Height), new(x + span / 3, Height),
                new(x + span / 7, peak + (Height - peak) / 3), new(x, peak + (Height - peak) / 4) });
        }

        // Ba lớp rừng thông. Chừa khoảng trống chính giữa cho tiêu đề và nút.
        for (int layer = 0; layer < 3; layer++)
        {
            using var pines = new SolidBrush(layer switch
            {
                0 => FrostyTheme.DistantPines, 1 => FrostyTheme.StoreTab, _ => FrostyTheme.CampaignBase
            });
            int stride = Math.Max(5, Height * (layer + 1) / 17);
            for (int x = -stride; x < Width + stride; x += stride)
            {
                double edge = Math.Pow(Math.Abs(2.0 * x / Width - 1), 2);
                int h = (int)(Height * (.16 + .085 * (2 - layer) + edge * (.32 + random.NextDouble() * .38)));
                int spread = Math.Max(stride, h / 4);
                for (int tier = 0; tier < 4; tier++)
                {
                    int top = Height - h + h * tier / 5;
                    int bottom = top + h * 2 / 5;
                    int half = spread * (tier + 2) / 5;
                    g.FillPolygon(pines, new Point[] { new(x, top), new(x - half, bottom), new(x + half, bottom) });
                    if (_winter && layer > 0 && h > Height / 3)
                    {
                        int tip = top + h / 5;
                        g.FillPolygon(snow, new Point[] { new(x, top), new(x - half / 2, tip),
                            new(x - half / 6, tip - h / 26), new(x + half / 4, tip), new(x + half / 2, tip) });
                    }
                }
            }
        }

        using var stars = new SolidBrush(Color.FromArgb(160, FrostyTheme.StoreWhite));
        for (int i = 0; i < Width / 4; i++)
        {
            int x = random.Next(Width), y = random.Next(Height);
            if (Math.Abs(x - Width / 2) < Width / 4 && y > Height / 8) continue;
            int size = random.Next(1, _winter ? 5 : 3);
            g.FillEllipse(stars, x, y, size, size);
        }
        using var fade = new LinearGradientBrush(new Rectangle(0, Height * 3 / 4, Width, Height / 4 + 1),
            Color.FromArgb(0, FrostyTheme.CampaignBase), FrostyTheme.CampaignBase, LinearGradientMode.Vertical);
        g.FillRectangle(fade, 0, Height * 3 / 4, Width, Height / 4 + 1);
        PaintHeading(g);
        return sky;
    }

    // Đo theo viền từng dòng để chừa chỗ cho dấu tiếng Việt.
    private void PaintHeading(Graphics g)
    {
        var font = FrostyTheme.StoreText(DeviceDpi).Campaign;
        using var family = new FontFamily(font.Name);
        using var format = StringFormat.GenericDefault;
        using var outline = new Pen(FrostyTheme.CampaignSnow, Math.Max(2, Height / 44f)) { LineJoin = LineJoin.Round };
        using var shade = new Pen(Color.FromArgb(120, FrostyTheme.Twilight), outline.Width * 1.4f) { LineJoin = LineJoin.Round };
        void Line(string text, float y, float height)
        {
            using var letters = new GraphicsPath();
            letters.AddString(text, family, (int)font.Style, 100, PointF.Empty, format);
            var rect = letters.GetBounds();
            float scale = Math.Min(Width * .72f / rect.Width, Height * height / rect.Height);
            float dx = Width / 2f - (rect.Left + rect.Width / 2f) * scale;
            float dy = Height * y - rect.Top * scale;
            using var fit = new Matrix(scale, 0, 0, scale, dx, dy);
            letters.Transform(fit);
            using var ink = new LinearGradientBrush(letters.GetBounds(), FrostyTheme.CampaignBerry,
                FrostyTheme.CampaignInk, LinearGradientMode.Vertical);
            var saved = g.Save();
            g.TranslateTransform(0, outline.Width * .5f);
            g.DrawPath(shade, letters);
            g.Restore(saved);
            g.DrawPath(outline, letters);
            g.FillPath(ink, letters);
        }
        Line(_winter ? "ƯU ĐÃI" : "TÂM ĐIỂM", .155f, .175f);
        Line(_winter ? "MÙA ĐÔNG" : "ƯU ĐÃI", .365f, .20f);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width < 2 || Height < 8) return;
        if (_sky?.Size != Size)
        {
            _sky?.Dispose();
            _sky = PaintSky();
        }
        var g = e.Graphics;
        g.DrawImageUnscaled(_sky, 0, 0);
        var fonts = FrostyTheme.StoreText(DeviceDpi);
        int Px(int n) => FrostyTheme.StorePixels(n, DeviceDpi);
        const TextFormatFlags align = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
            TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
        TextRenderer.DrawText(g, "P I P E   H U B", fonts.Section,
            new Rectangle(0, Height / 40, Width, Height / 10), FrostyTheme.CampaignSnow, align);
        var cta = new Rectangle((Width - Px(184)) / 2, Height * 63 / 100, Px(184), Px(32));
        using var button = new SolidBrush(Focused ? FrostyTheme.StoreWhite : FrostyTheme.CampaignSnow);
        g.FillRectangle(button, cta);
        TextRenderer.DrawText(g, "Xem tất cả ưu đãi   ›", fonts.Nav, cta, FrostyTheme.CampaignBase, align);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, cta);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _sky?.Dispose();
        base.Dispose(disposing);
    }
}
