using System.Drawing.Drawing2D;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

// Biểu tượng minh họa cục bộ khi vật phẩm chưa có ảnh.
internal static class MarketIcon
{
    internal static void Draw(Graphics g, Rectangle box, int id)
    {
        var state = g.Save();
        try
        {
            g.TranslateTransform(box.X, box.Y);
            g.ScaleTransform(box.Width / 50f, box.Height / 50f);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color ink = (id % 5) switch
            {
                0 => FrostyTheme.Lime, 1 => FrostyTheme.Accent, 2 => FrostyTheme.InputError,
                3 => FrostyTheme.SkyGlow, _ => FrostyTheme.Ice
            };
            using var bg = new LinearGradientBrush(new Rectangle(0, 0, 50, 50),
                FrostyTheme.ChartRow, FrostyTheme.StorePrice, 60f);
            using var border = new Pen(Color.FromArgb(140, ink), 1f);
            using var light = new SolidBrush(FrostyTheme.Ice);
            using var color = new SolidBrush(ink);
            using var shade = new SolidBrush(Color.FromArgb(130, ink));
            g.FillRectangle(bg, 0, 0, 50, 50);
            g.DrawRectangle(border, 0, 0, 49, 49);
            void Face(Brush brush, params Point[] pts) => g.FillPolygon(brush, pts);
            switch (id % 4)
            {
                case 0:
                    Face(color, new(25,6),new(41,15),new(25,24),new(9,15));
                    Face(shade, new(9,17),new(24,26),new(24,44),new(9,35));
                    Face(color, new(26,26),new(41,17),new(41,35),new(26,44));
                    Face(light, new(15,12),new(19,10),new(35,19),new(31,21));
                    break;
                case 1:
                    Face(shade, new(25,5),new(39,19),new(25,45),new(11,19));
                    Face(color, new(25,5),new(39,19),new(11,19));
                    Face(color, new(19,21),new(31,21),new(25,44));
                    Face(light, new(25,5),new(30,18),new(20,18));
                    break;
                case 2:
                    Face(shade, new(15,24),new(35,24),new(38,44),new(25,38),new(12,44));
                    g.FillEllipse(color, 10, 6, 30, 30);
                    g.FillEllipse(bg, 14, 10, 22, 22);
                    Face(light,new(25,12),new(31,21),new(25,30),new(19,21));
                    break;
                default:
                    Face(color,new(8,13),new(18,24),new(25,8),new(32,24),new(42,13),new(37,34),new(13,34));
                    g.FillRectangle(shade, 13, 36, 24, 4);
                    Face(light,new(25,20),new(29,26),new(25,32),new(21,26));
                    break;
            }
        }
        finally { g.Restore(state); }
    }
}
