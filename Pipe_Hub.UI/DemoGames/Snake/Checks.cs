using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

static class Checks
{
    static void Expect(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
    }

    static void Main(string[] args)
    {
        var b = new Board();
        b.Step();
        Expect(b.Mode == State.Ready && b.Body[0].X == 13, "Wait for first key");
        b.Turn(-1,0);
        b.Step();
        Expect(b.Body[0].X == 14, "No reversing");
        b.Toggle();
        b.Step();
        Expect(b.Body[0].X == 14 && b.Mode == State.Paused, "Pause");
        b.Toggle();
        for (int i=0; i<4; i++) b.Step();
        Expect(b.Score == 10 && b.Body.Count == 8 && !b.Body.Contains(b.Fruit), "Food");
        for (int i=0; i<4; i++) { b.Fruit = new Point(b.Body[0].X+1,8); b.Step(); }
#if GOLD
        Expect(b.Score == 70, "Gold");
#else
        Expect(b.Score == 50, "Classic");
        Cover(args[0]);
#endif
        Expect(b.Speed < 160, "Acceleration");
        for (int i=0;i<12;i++) b.Step();
        Expect(b.Mode == State.Over, "Wall");
        b.Reset();
        b.Turn(0,1); b.Turn(-1,0); b.Step(); b.Step(); b.Turn(0,-1); b.Step();
        Expect(b.Mode == State.Over, "Two queued corners and self collision");
        b.Reset(); b.Toggle();
        b.Body.Clear();
        b.Body.AddRange(new Point[] { new Point(0,0),new Point(0,1),new Point(1,1),new Point(1,0) });
        b.Step();
        Expect(b.Mode == State.Playing && b.Body.Count == 4, "Tail moves away");
        b.Reset(); b.Toggle(); b.Body.Clear();
        for (int y=0;y<Board.H;y++)
            for (int x=0;x<Board.W;x++)
                if (x!=1 || y!=0) b.Body.Add(new Point(x,y));
        b.Fruit = new Point(1,0); b.Step();
        Expect(b.Mode == State.Won, "Full board");
    }

    // Bìa vector riêng của game, tạo ngay khi đóng gói.
    static void Cover(string path)
    {
        using (var bmp = new Bitmap(1232,706))
        using (var g = Graphics.FromImage(bmp))
        using (var bg = new LinearGradientBrush(new Rectangle(0,0,1232,706),Theme.DetailBackdrop,Theme.Border,20))
        using (var dots = new SolidBrush(Color.FromArgb(65,Theme.SkyGlow)))
        using (var green = new SolidBrush(Theme.Lime))
        using (var white = new SolidBrush(Theme.StoreWhite))
        using (var dark = new SolidBrush(Theme.DetailBackdrop))
        using (var red = new SolidBrush(Theme.ReviewNegative))
        using (var title = new Font(Theme.Font,123,FontStyle.Bold,GraphicsUnit.Pixel))
        using (var tag = new Font(Theme.Font,30,FontStyle.Bold,GraphicsUnit.Pixel))
        using (var snake = new Pen(Theme.DiscountBright,84))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.FillRectangle(bg,0,0,1232,706);
            for(int y=13;y<706;y+=40) for(int x=15;x<1232;x+=40) g.FillEllipse(dots,x,y,4,4);
            snake.StartCap = snake.EndCap = LineCap.Round;
            using (var line = new GraphicsPath())
            {
                line.AddLine(1260,605,825,605);
                line.AddArc(740,435,170,170,90,180);
                line.AddLine(825,435,1060,435);
                line.AddArc(975,265,170,170,90,-180);
                line.AddLine(1060,265,865,265);
                g.DrawPath(snake,line);
            }
            g.FillEllipse(green,792,201,160,128);
            g.FillEllipse(white,817,212,43,43); g.FillEllipse(dark,819,222,24,24);
            g.FillEllipse(white,817,274,43,43); g.FillEllipse(dark,819,278,24,24);
            g.FillEllipse(red,609,223,70,88); g.FillEllipse(red,643,223,70,88);
            g.FillEllipse(green,658,193,41,25); g.FillEllipse(white,625,237,12,12);
            g.DrawString("P I P E    H U B     /     A R C A D E",tag,white,89,151);
            g.DrawString("RẮN",title,green,74,188);
            g.DrawString("SĂN MỒI",title,white,74,330);
            bmp.Save(path,System.Drawing.Imaging.ImageFormat.Png);
        }
    }
}