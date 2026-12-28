using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.IO;

// Standalone .NET Framework WinForms demo for the Pipe Hub release workflow.
sealed class Orbit : Form
{
#if BOOST
    const string Version = "1.1.0";
    static readonly bool Boost = true;
#else
    const string Version = "1.0.0";
    static readonly bool Boost = false;
#endif
    readonly Timer timer = new Timer { Interval = 16 };
    readonly Stopwatch clock = new Stopwatch();
    readonly Random random = new Random(83);
    readonly Point[] stars = new Point[140];
    int score, combo;
    double origin;
    readonly Color aqua = Color.FromArgb(98,235,220);
    readonly Color amber = Color.FromArgb(255,171,89);
    readonly bool test = Environment.GetEnvironmentVariable("PIPEHUB_OFFSCREEN") == "1";
    double Now { get { return clock.Elapsed.TotalSeconds; } }
    PointF Target()
    {
        double a = origin + Now * (0.94 + Math.Min(1.7, score * .013));
        return new PointF((float)(430 + 214 * Math.Cos(a)), (float)(260 + 148 * Math.Sin(a)));
    }
    void Fire(PointF p)
    {
        if (!clock.IsRunning || Now >= 30)
        {
            score = combo = 0; origin = -1.5; clock.Restart(); return;
        }
        PointF t = Target();
        if (Math.Pow(p.X - t.X, 2) + Math.Pow(p.Y - t.Y, 2) <= 900)
        {
            ++combo; score += Boost ? Math.Min(5,combo) * 10 : 10;
            origin += 1.25 + random.NextDouble()*3.7;
        }
        else combo = 0;
        Invalidate();
    }
    Orbit()
    {
        ClientSize = new Size(860,520);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        Text = "Orbit Dash   /   " + Version;
        MaximizeBox = false;
        DoubleBuffered = true;
        Cursor = Cursors.Cross;
        for (int i=0; i<stars.Length; ++i) stars[i] = new Point(random.Next(860), random.Next(520));
        MouseDown += delegate(object sender, MouseEventArgs e) { Fire(e.Location); };
        KeyDown += delegate(object sender, KeyEventArgs e) {
            if(e.KeyCode == Keys.Escape) Close();
            if(e.KeyCode == Keys.Space && (!clock.IsRunning || Now >= 30)) Fire(PointF.Empty);
        };
        if (test) { ShowInTaskbar=false; StartPosition=FormStartPosition.Manual; Location=new Point(-4900,-3200); }
        Shown += delegate { if(test){ Fire(PointF.Empty); Fire(Target()); Fire(Target()); } timer.Start(); };
        timer.Tick += delegate {
            Invalidate();
            if(test && Now > 1.2)
            {
                timer.Stop();
                if (score != (Boost ? 30 : 20)) Environment.ExitCode = 1;
                if (Environment.GetEnvironmentVariable("PIPEHUB_CAPTURE") == "1")
                {
                    using(var image=new Bitmap(Width,Height))
                    using(var graphics=Graphics.FromImage(image))
                    {
                        IntPtr dc=graphics.GetHdc();
                        try { if(!PrintWindow(Handle,dc,2)) Environment.ExitCode=2; }
                        finally { graphics.ReleaseHdc(dc); }
                        image.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Orbit-"+Version+".png"),System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
                Close();
            }
        };
        FormClosed += delegate { timer.Dispose(); };
    }
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr handle, IntPtr dc, uint flags);
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var bg=new LinearGradientBrush(ClientRectangle,Color.FromArgb(8,15,33),Color.FromArgb(27,51,85),45))
            g.FillRectangle(bg,ClientRectangle);
        using(var star=new SolidBrush(Color.FromArgb(100,171,207,249)))
            foreach(Point p in stars)g.FillEllipse(star,p.X,p.Y,2,2);
        using(var line=new Pen(Color.FromArgb(70,aqua),2))
        {
            g.DrawEllipse(line,216,112,428,296);
            g.DrawEllipse(line,196,92,468,336);
        }
        using(var planet=new LinearGradientBrush(new Rectangle(356,186,148,148),aqua,Color.FromArgb(31,46,120),65))
            g.FillEllipse(planet,356,186,148,148);
        using(var ring=new Pen(Color.FromArgb(160,220,250,255),5))
        {
            var state=g.Save();
            g.TranslateTransform(430,260);g.RotateTransform(-23);
            g.DrawArc(ring,-122,-28,244,56,-53,285);g.Restore(state);
        }
        using(var heading=new Font("Segoe UI",20,FontStyle.Bold))
        using(var body=new Font("Segoe UI",12))
        using(var cyan=new SolidBrush(aqua))
        using(var gold=new SolidBrush(amber))
        using(var center=new StringFormat { Alignment=StringAlignment.Center })
        {
            g.DrawString("ORBIT  DASH",heading,Brushes.White,28,18);
            g.DrawString(Version+(Boost ? "   /   COMBO" : "   /   CLASSIC"),body,cyan,32,58);
            g.DrawString(Math.Max(0,30-Now).ToString("00.0")+" s",heading,Brushes.White,713,18);
            g.DrawString(score.ToString("0000"),heading,Brushes.White,430,23,center);
            if (Boost)g.DrawString("×"+Math.Max(1,Math.Min(5,combo)),body,gold,430,60,center);
            if (clock.IsRunning && Now < 30)
            {
                PointF t=Target();
                using(var glow=new SolidBrush(Color.FromArgb(60,amber))) g.FillEllipse(glow,t.X-35,t.Y-35,70,70);
                g.FillEllipse(gold,t.X-23,t.Y-23,46,46);
                g.FillEllipse(Brushes.White,t.X-9,t.Y-9,18,18);
                g.DrawString("Bấm vào mục tiêu màu cam   /   Esc để thoát",body,cyan,430,463,center);
            }
            else g.DrawString(clock.IsRunning ? "Hết giờ!   •   Space để chơi lại" : "Bấm Space để bắt đầu   •   30 giây săn mục tiêu",body,Brushes.White,430,463,center);
        }
    }
    [STAThread] static void Main() { Application.EnableVisualStyles(); Application.Run(new Orbit()); }
}
