using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Windows.Forms;
using System.Reflection;

[assembly: AssemblyTitle("Rắn săn mồi")]
[assembly: AssemblyProduct("Pipe Hub • Rắn săn mồi")]
#if GOLD
[assembly: AssemblyVersion("1.1.0.0")]
#else
[assembly: AssemblyVersion("1.0.0.0")]
#endif

enum State { Ready, Playing, Paused, Over, Won }

sealed class Board
{
    public const int W = 30, H = 18;
    public readonly List<Point> Body = new List<Point>();
    public Point Fruit;
    public State Mode;
    public int Score;
    public Point Direction;
    readonly Queue<Point> turns = new Queue<Point>();
    readonly Random random = new Random();

    public int Speed { get { return Math.Max(65, 160 - (Body.Count - 7) * 4); } }
    public bool Golden
    {
        get
        {
#if GOLD
            return (Body.Count - 7) % 5 == 4;
#else
            return false;
#endif
        }
    }

    public Board() { Reset(); }
    public void Reset()
    {
        Body.Clear();
        Body.AddRange(new Point[] { new Point(13,8),new Point(12,8),new Point(11,8),new Point(10,8),
                                    new Point(10,9),new Point(10,10),new Point(9,10) });
        Fruit = new Point(18,8);
        Direction = new Point(1,0);
        Score = 0;
        turns.Clear();
        Mode = State.Ready;
    }

    public void Toggle()
    {
        if (Mode == State.Won || Mode == State.Over) Reset();
        Mode = Mode == State.Playing ? State.Paused : State.Playing;
    }

    public void Turn(int x, int y)
    {
        if (Mode == State.Ready) Mode = State.Playing;
        if (Mode != State.Playing || turns.Count == 2) return;
        var last = turns.Count == 0 ? Direction : turns.Peek();
        if (last.X * x + last.Y * y == 0) turns.Enqueue(new Point(x,y));
    }

    public void Step()
    {
        if (Mode != State.Playing) return;
        if (turns.Count != 0) Direction = turns.Dequeue();
        var next = new Point(Body[0].X + Direction.X, Body[0].Y + Direction.Y);
        bool eat = next == Fruit;
        // Khi không ăn, đuôi rời ô cùng lúc đầu đi vào.
        int hit = Body.IndexOf(next);
        if (next.X < 0 || next.Y < 0 || next.X >= W || next.Y >= H ||
            (hit >= 0 && (eat || hit != Body.Count - 1)))
        {
            Mode = State.Over;
            return;
        }
        if (!eat) Body.RemoveAt(Body.Count - 1);
        else Score += Golden ? 30 : 10;
        Body.Insert(0, next);
        if (!eat) return;
        if (Body.Count == W * H) { Mode = State.Won; return; }
        int empty = random.Next(W * H - Body.Count);
        var occupied = new HashSet<Point>(Body);
        for (int i = 0; i < W * H; i++)
        {
            var p = new Point(i % W, i / W);
            if (!occupied.Contains(p) && empty-- == 0) { Fruit = p; break; }
        }
    }
}

sealed class Snake : Form
{
    const int Width0 = 768, Height0 = 604;
    readonly Board board = new Board();
    readonly Timer clock = new Timer();
    readonly string recordPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PipeHub", "Snake", "best.txt");
    int best;
    static readonly string Version = Assembly.GetExecutingAssembly().GetName().Version.ToString(3);

    Snake()
    {
        Text = "Rắn săn mồi   /   " + Version;
        DoubleBuffered = true;
        BackColor = Theme.DetailBackdrop;
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(480,400);
        ClientSize = new Size(Width0, Height0);
        ResizeRedraw = true;
        try { if (File.Exists(recordPath)) int.TryParse(File.ReadAllText(recordPath), out best); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        clock.Tick += delegate {
            board.Step();
            if (board.Score > best)
            {
                best = board.Score;
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(recordPath));
                    File.WriteAllText(recordPath, best.ToString());
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            RefreshPlay();
        };
        Deactivate += delegate { if (board.Mode == State.Playing) { board.Toggle(); RefreshPlay(); } };
        FormClosed += delegate { clock.Dispose(); };
    }

    void RefreshPlay()
    {
        clock.Interval = board.Speed;
        clock.Enabled = board.Mode == State.Playing;
        Invalidate();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        switch (e.KeyCode)
        {
            case Keys.W: case Keys.Up: board.Turn(0,-1); break;
            case Keys.S: case Keys.Down: board.Turn(0,1); break;
            case Keys.A: case Keys.Left: board.Turn(-1,0); break;
            case Keys.D: case Keys.Right: board.Turn(1,0); break;
            case Keys.Space: case Keys.Enter: board.Toggle(); break;
            case Keys.R: board.Reset(); board.Toggle(); break;
            case Keys.Escape: Close(); return;
            default: base.OnKeyDown(e); return;
        }
        e.SuppressKeyPress = true;
        RefreshPlay();
    }

    static void LabelAt(Graphics g, string text, int size, Color ink, int x, int y, bool center)
    {
        using (var f = new Font(Theme.Font, size, FontStyle.Bold, GraphicsUnit.Pixel))
        using (var b = new SolidBrush(ink))
        using (var format = new StringFormat { LineAlignment = StringAlignment.Center,
            Alignment = center ? StringAlignment.Center : StringAlignment.Near })
            g.DrawString(text, f, b, x, y, format);
    }

    static void Disc(Graphics g, Color c, float x, float y, float r)
    {
        using (var brush = new SolidBrush(c)) g.FillEllipse(brush,x-r,y-r,r*2,r*2);
    }

    static void Apple(Graphics g, float x, float y, bool gold)
    {
        Color color = gold ? Color.Gold : Theme.ReviewNegative;
        Disc(g, Color.FromArgb(38,color), x,y,16);
        Disc(g, color, x-3,y+1,7);
        Disc(g, color, x+3,y+1,7);
        Disc(g, Theme.CampaignSnow,x-5,y-2,1.6f);
        using (var pen = new Pen(Theme.DiscountBright,3)) g.DrawLine(pen,x,y-6,x+4,y-10);
    }

    static Point Cell(Point p) { return new Point(36 + 24*p.X,108 + 24*p.Y); }

    static void DrawSnake(Graphics g, IList<Point> body, Point d)
    {
        for (int i = body.Count - 1; i > 0; --i)
        {
            var p = Cell(body[i]);
            var q = Cell(body[i-1]);
            float thickness = 19 - Math.Max(0, i - body.Count + 5) * 1.7f;
            using (var pen = new Pen(i < 3 ? Theme.Lime : Theme.DiscountBright,thickness))
            {
                pen.StartCap = pen.EndCap = LineCap.Round;
                g.DrawLine(pen,p,q);
            }
            Disc(g,Color.FromArgb(64,Theme.Panel),p.X,p.Y,2.3f);
        }
        var h = Cell(body[0]);
        Disc(g,Theme.Lime,h.X,h.Y,11.5f);
        foreach (int side in new int[] {-1,1})
        {
            float x = h.X + d.X*4 + d.Y*side*5, y = h.Y + d.Y*4 + d.X*side*5;
            Disc(g,Theme.StoreWhite,x,y,3.8f);
            Disc(g,Theme.DetailBackdrop,x+d.X,y+d.Y,2.3f);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        if (ClientSize.Width < 1 || ClientSize.Height < 1) return;
        float s = Math.Min(ClientSize.Width/(float)Width0, ClientSize.Height/(float)Height0);
        g.TranslateTransform((ClientSize.Width-s*Width0)/2,(ClientSize.Height-s*Height0)/2);
        g.ScaleTransform(s,s);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        LabelAt(g,"PIPE HUB    /    v" + Version,13,Theme.Accent,23,24,false);
        LabelAt(g,"RẮN SĂN MỒI",32,Theme.CampaignSnow,21,58,false);
        LabelAt(g,"ĐIỂM",13,Theme.TextMuted,552,25,true);
        LabelAt(g,board.Score.ToString("D4"),30,Theme.Lime,552,57,true);
        LabelAt(g,"KỶ LỤC",13,Theme.TextMuted,690,25,true);
        LabelAt(g,best.ToString("D4"),30,Theme.CampaignSnow,690,57,true);
        using (var fill = new LinearGradientBrush(new Rectangle(24,96,720,432), Theme.Panel, Theme.PanelSoft, 90))
            g.FillRectangle(fill,24,96,720,432);
        using (var pen = new Pen(Theme.Border,2)) g.DrawRectangle(pen,23,95,722,434);
        using (var dots = new SolidBrush(Theme.Border))
            for (int x=48;x<744;x+=24)
                for (int y=120;y<528;y+=24) g.FillRectangle(dots,x-1,y-1,2,2);
        if (board.Mode != State.Won)
        {
            var apple = Cell(board.Fruit);
            Apple(g,apple.X,apple.Y,board.Golden);
        }
        DrawSnake(g,board.Body,board.Direction);
        if (board.Mode != State.Playing)
        {
            bool ready = board.Mode == State.Ready;
            string title = ready ? "Nhấn Space để bắt đầu" : board.Mode == State.Paused ? "Tạm dừng" :
                board.Mode == State.Won ? "Bạn đã thắng!" : "Kết thúc lượt chơi";
            if (!ready)
            {
                using (var dim = new SolidBrush(Color.FromArgb(198,Theme.DetailBackdrop))) g.FillRectangle(dim,24,96,720,432);
                LabelAt(g,board.Mode == State.Paused ? "Space để tiếp tục" : "Space để chơi lại",17,Theme.Text,384,336,true);
            }
            LabelAt(g,title,ready ? 21 : 30,Theme.CampaignSnow,384,ready ? 433 : 292,true);
        }
        LabelAt(g,"WASD / Mũi tên   Di chuyển",15,Theme.Text,22,566,false);
        LabelAt(g,"Space   Tạm dừng     R   Chơi lại",15,Theme.Text,255,566,false);
        Apple(g,566,566,false);
        LabelAt(g,"+10",15,Theme.Text,584,566,false);
#if GOLD
        Apple(g,665,566,true);
        LabelAt(g,"+30",15,Theme.Text,684,566,false);
#endif
    }

    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        Application.Run(new Snake());
    }
}