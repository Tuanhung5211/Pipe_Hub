using System.ComponentModel;
using System.Text.RegularExpressions;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Shared;

/// <summary>
/// AI Check cấu hình PC (tương đương modal trên web):
/// chọn game + CPU/GPU/RAM, nút "Tự động quét máy tôi" bằng HardwareScanner (thay WebGL/WebGPU),
/// nút "Check ngay" gửi qua IChatService (Frosty AI ở BLL, fallback local khi không có Gemini key).
/// </summary>
public class AiSpecsForm : Form
{
    private readonly ImageCache _covers = new(6);
    private readonly PictureBox _cover = new() { Dock = DockStyle.Left, Width = 210, BackColor = FrostyTheme.DetailBackdrop };
    private readonly Label _gameTitle = new() { Dock = DockStyle.Top, Height = 40, AutoEllipsis = true, UseMnemonic = false,
        TextAlign = ContentAlignment.MiddleLeft, ForeColor = FrostyTheme.StoreWhite };
    private readonly Label _gameInfo = new() { Dock = DockStyle.Fill, AutoEllipsis = true, UseMnemonic = false, ForeColor = FrostyTheme.Text };
    private readonly IAiService _aiService;
    private readonly IGameService _gameService;

    private ComboBox _cboGame = null!;
    private ComboBox _cboCpu = null!;
    private ComboBox _cboGpu = null!;
    private ComboBox _cboRam = null!;
    private Label _lblGpuNote = null!;
    private Label _lblHint = null!;
    private TextBox _txtResult = null!;
    private Label _reportTitle = null!;
    private string _requirements = "";
    private FrostyButton _btnScan = null!;
    private FrostyButton _btnCheck = null!;

    private List<GameDto> _games = new();

    /// <summary>Đặt trước khi Show() để mở sẵn đúng game (dùng từ GameDetailForm).</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int? GameIdToCheck { get; set; }

    public AiSpecsForm(IAiService aiService, IGameService gameService)
    {
        _aiService = aiService;
        _gameService = gameService;
        InitializeComponents();
        Load += async (s, e) => await LoadGamesAsync();
    }

    private void InitializeComponents()
    {
        Text = "Kiểm tra cấu hình PC";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(880, 560);
        MinimumSize = new Size(560, 460);
        Font = FrostyTheme.UiFont;
        AutoScaleMode = AutoScaleMode.None;
        var panel = new DarkScrollPanel { Dock = DockStyle.Fill, Tag = FrostyTheme.StoreStyled };
        var settings = new TableLayoutPanel { ColumnCount = 2, RowCount = 7, Dock = DockStyle.Top,
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = FrostyTheme.PanelSoft,
            Padding = new Padding(16) };
        settings.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        settings.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        ComboBox Field(string label, int col, int row)
        {
            var title = new Label { AutoSize = true, Text = label, Font = FrostyTheme.HeaderFont,
                ForeColor = FrostyTheme.Text, Margin = new Padding(7, 6, 7, 5) };
            var box = new DarkChoiceBox { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat, BackColor = FrostyTheme.StoreSearch, ForeColor = FrostyTheme.StoreWhite,
                Margin = new Padding(8, 0, 8, 10), Font = FrostyTheme.BodyFont, AccessibleName = label };
            DarkScrollPanel.ApplyDarkScrollTheme(box);
            settings.Controls.Add(title, col, row);
            settings.Controls.Add(box, col, row + 1);
            return box;
        }
        _cboGame = Field("Trò chơi", 0, 0);
        _cboRam = Field("Bộ nhớ RAM", 1, 0);
        _cboCpu = Field("Bộ xử lý CPU", 0, 2);
        _cboGpu = Field("Card đồ họa GPU", 1, 2);
        _cboCpu.Items.AddRange(CpuOptions);
        _cboGpu.Items.AddRange(GpuOptions);
        foreach (var ram in RamOptions) _cboRam.Items.Add(ram + " GB");
        _cboRam.SelectedIndex = RamOptions.IndexOf(16);
        Label Note(int row, Color color)
        {
            var note = new Label { AutoSize = true, Dock = DockStyle.Top, ForeColor = color, UseMnemonic = false,
                Margin = new Padding(8, 4, 8, 4), Visible = false };
            note.TextChanged += (_, _) => note.Visible = note.Text.Length > 0;
            settings.Controls.Add(note, 0, row);
            settings.SetColumnSpan(note, 2);
            return note;
        }
        _lblGpuNote = Note(4, FrostyTheme.Accent);
        _lblHint = Note(6, FrostyTheme.TextMuted);
        _btnScan = new FrostyButton(secondary: true) { Text = "Tự động quét máy", Dock = DockStyle.Top, Height = 42 };
        _btnCheck = new FrostyButton(primary: true, buy: true) { Text = "Kiểm tra ngay", Dock = DockStyle.Top, Height = 42 };
        _btnScan.Margin = _btnCheck.Margin = new Padding(8, 6, 8, 6);
        _btnScan.Click += (_, _) => RunScan();
        _btnCheck.Click += async (_, _) => await RunCheckAsync();
        settings.Controls.Add(_btnScan, 0, 5);
        settings.Controls.Add(_btnCheck, 1, 5);
        _reportTitle = new Label { Text = "Yêu cầu hệ thống", Dock = DockStyle.Top,
            Font = FrostyTheme.SectionTitleFont, Height = 50, ForeColor = FrostyTheme.StoreWhite,
            TextAlign = ContentAlignment.MiddleLeft };
        _txtResult = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true,
            BackColor = FrostyTheme.PanelSoft, ForeColor = FrostyTheme.Text, BorderStyle = BorderStyle.None,
            Font = FrostyTheme.BodyFont, ScrollBars = ScrollBars.Vertical,
            Text = "Chọn game và cấu hình, sau đó nhấn Kiểm tra ngay. Bạn cũng có thể tự động quét máy để điền thông tin." };
        DarkScrollPanel.ApplyDarkScrollTheme(_txtResult);
        var report = new BufferedPanel { Dock = DockStyle.Fill, Padding = new Padding(16),
            BackColor = FrostyTheme.PanelSoft };
        report.Controls.Add(_txtResult);
        var summary = new BufferedPanel { Dock = DockStyle.Top, Height = 112, BackColor = FrostyTheme.DetailRail };
        var overview = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 6, 16, 6) };
        _gameTitle.Font = FrostyTheme.StoreText(DeviceDpi).Price;
        _gameInfo.Font = FrostyTheme.StoreText(DeviceDpi).Body;
        _cover.Paint += (_, e) =>
        {
            if (_cover.Image is { } art) FrostyTheme.DrawStoreImage(e.Graphics, art, _cover.ClientRectangle);
            else GeneratedCover.Draw(e.Graphics, _cover.ClientRectangle, _gameTitle.Text);
        };
        _cboGame.SelectedIndexChanged += (_, _) => ShowRequirements();
        foreach (var selector in new[] { _cboRam, _cboCpu, _cboGpu })
            selector.SelectedIndexChanged += (_, _) =>
            {
                if (_requirements.Length > 0) DisplayRequirements();
            };
        overview.Controls.AddRange([_gameInfo, _gameTitle]);
        summary.Controls.AddRange([overview, _cover]);
        var body = new BufferedPanel { Dock = DockStyle.Top, BackColor = FrostyTheme.Panel };
        body.Controls.AddRange([report, _reportTitle, settings, summary]);
        panel.Controls.Add(body);
        void Fit() => body.Height = Math.Max(panel.ClientSize.Height, settings.Height + _reportTitle.Height + summary.Height + 140);
        panel.ClientSizeChanged += (_, _) => Fit();
        settings.SizeChanged += (_, _) => Fit();
        Controls.Add(panel);
        FrostyTheme.ApplyAll(this);
        Load += (_, _) => { WorkspaceStyle.Heading(this, Text, 1040); Fit(); };
    }

    private void ShowRequirements()
    {
        if (_cboGame.SelectedIndex < 0 || _cboGame.SelectedIndex >= _games.Count) return;
        var game = _games[_cboGame.SelectedIndex];
        _gameTitle.Text = game.Title;
        _gameInfo.Text = string.Join("   ·   ", new[] { game.GenresText, game.Platform, game.PublisherName }
            .Where(text => !string.IsNullOrWhiteSpace(text)));
        _ = _covers.LoadIntoAsync(_cover, game.CoverImagePath);
        var (minimum, recommended) = Pipe_Hub.UI.Forms.Player.GameDetailForm.ParseRequirements(game.SystemRequirementsJson);
        var sections = new List<string>();
        if (minimum.Length > 0) sections.Add("CẤU HÌNH TỐI THIỂU\r\n" + minimum);
        if (recommended.Length > 0) sections.Add("CẤU HÌNH KHUYẾN NGHỊ\r\n" + recommended);
        _requirements = sections.Count == 0
            ? "Chưa có yêu cầu cấu hình cho trò chơi này. Chọn cấu hình máy và nhấn Kiểm tra ngay để hỏi trợ lý."
            : string.Join("\r\n\r\n", sections);
        DisplayRequirements();
    }

    private void DisplayRequirements()
    {
        _reportTitle.Text = "Yêu cầu hệ thống";
        _txtResult.Text = _requirements;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _cover.Image?.Dispose(); _covers.Dispose(); }
        base.Dispose(disposing);
    }

    private async Task LoadGamesAsync()
    {
        await this.RunSafeAsync(async () =>
        {
            _games = (await _gameService.GetAllVisibleAsync()).ToList();
            if (IsDisposed) return;
            _cboGame.Items.Clear();
            foreach (var g in _games) _cboGame.Items.Add(g.Title);
            var idx = GameIdToCheck.HasValue
                ? _games.FindIndex(g => g.Id == GameIdToCheck.Value)
                : -1;
            _cboGame.SelectedIndex = idx >= 0 ? idx : (_games.Count > 0 ? 0 : -1);

            if (_cboCpu.SelectedIndex < 0) _cboCpu.SelectedIndex = _cboCpu.Items.IndexOf("Intel Core i5-12400F");
            if (_cboGpu.SelectedIndex < 0) _cboGpu.SelectedIndex = _cboGpu.Items.IndexOf("GeForce RTX 4060");
        });
    }

    private void RunScan()
    {
        var scan = HardwareScanner.Scan();

        PickCombo(_cboCpu, CleanCpuName(scan.CpuName));
        PickCombo(_cboGpu, scan.BestGpu != null ? CleanGpuName(scan.BestGpu) : null);
        PickRam(scan.RamGb > 0 ? (int)scan.RamGb : 8);

        _lblHint.Text = $"Đã quét: {scan.Cores} nhân CPU ({CleanCpuName(scan.CpuName)}) · RAM ~{scan.RamGb:0} GB · GPU {(scan.BestGpu ?? "không xác định")}";

        if (scan.OnlyIntegratedDetected)
        {
            _lblGpuNote.Text = "💡 Đã nhận diện Card tích hợp. Nếu máy bạn có Card rời (NVIDIA/AMD/Intel Arc), hãy chọn đúng Card rời trong danh sách GPU để AI đánh giá FPS chính xác nhất!";
        }
        else if (scan.HasDiscreteGpu)
        {
            _lblGpuNote.Text = $"💡 Đã nhận diện Card rời: {scan.BestGpu}.";
        }
        else
        {
            _lblGpuNote.Text = "Không đọc được GPU từ hệ thống — hãy chọn thủ công trong danh sách GPU.";
        }
    }

    private async Task RunCheckAsync()
    {
        var game = _cboGame.SelectedIndex >= 0 && _cboGame.SelectedIndex < _games.Count
            ? _games[_cboGame.SelectedIndex]
            : null;
        if (game is null)
        {
            MessageBox.Show("Vui lòng chọn game để đối chiếu cấu hình.", "Thông báo",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        _cboGame.Enabled = _cboCpu.Enabled = _cboGpu.Enabled = _cboRam.Enabled = false;
        _btnCheck.Enabled = false;
        _btnScan.Enabled = false;
        _reportTitle.Text = "Kết quả đối chiếu";
        _txtResult.Text = "Frosty AI đang so sánh cấu hình của bạn với yêu cầu của game…";

        try
        {
            var ramText = _cboRam.SelectedItem?.ToString() ?? "16 GB";
            var ramGb = int.TryParse(Regex.Replace(ramText, @"\D", ""), out var parsed) ? parsed : 16;

            var (status, analysis) = await _aiService.CheckSpecsAsync(
                _cboCpu.SelectedItem?.ToString(),
                _cboGpu.SelectedItem?.ToString(),
                ramGb,
                game.Title);

            if (IsDisposed) return;
            _txtResult.Text = string.IsNullOrWhiteSpace(analysis)
                ? "Chưa nhận được kết quả. Vui lòng thử lại."
                : $"{StatusLabel(status)}\r\n{analysis.Trim()}";
        }
        catch (Exception)
        {
            if (!IsDisposed) _txtResult.Text = "Không thể kết nối Frosty AI. Vui lòng thử lại sau.";
        }
        finally
        {
            if (!IsDisposed)
            {
                _cboGame.Enabled = _cboCpu.Enabled = _cboGpu.Enabled = _cboRam.Enabled = true;
                _btnCheck.Enabled = _btnScan.Enabled = true;
            }
        }
    }

    private static readonly string[] CpuOptions =
    {
        "Intel Core Ultra 9 285K", "Intel Core Ultra 7 265K", "Intel Core Ultra 5 245K",
        "Intel Core i9-14900K", "Intel Core i7-14700K", "Intel Core i5-14600K",
        "Intel Core i9-13900K", "Intel Core i7-13700K", "Intel Core i5-13600K",
        "Intel Core i7-12700H", "Intel Core i5-12400F", "Intel Core i5-11400H", "Intel Core i3-10100",
        "AMD Ryzen 9 9950X", "AMD Ryzen 9 7900X", "AMD Ryzen 7 9800X3D", "AMD Ryzen 7 7800X3D",
        "AMD Ryzen 7 5800H", "AMD Ryzen 5 7600", "AMD Ryzen 5 5600H",
        "Apple M4", "Apple M4 Pro", "Apple M3", "Apple M2"
    };

    private static readonly string[] GpuOptions =
    {
        "GeForce RTX 5090", "GeForce RTX 5080", "GeForce RTX 5070", "GeForce RTX 5060 Ti", "GeForce RTX 5060",
        "GeForce RTX 4090", "GeForce RTX 4080 Super", "GeForce RTX 4070 Ti Super", "GeForce RTX 4070 Super",
        "GeForce RTX 4070", "GeForce RTX 4060 Ti", "GeForce RTX 4060",
        "GeForce RTX 3090", "GeForce RTX 3080", "GeForce RTX 3070", "GeForce RTX 3060 Ti", "GeForce RTX 3060",
        "GeForce RTX 2060", "GeForce GTX 1660", "GeForce GTX 1060",
        "Radeon RX 9070 XT", "Radeon RX 9070", "Radeon RX 9060 XT",
        "Radeon RX 7900 XTX", "Radeon RX 7900 XT", "Radeon RX 7800 XT", "Radeon RX 7700 XT", "Radeon RX 7600",
        "Radeon RX 6700 XT", "Radeon RX 6600",
        "Intel Arc A770", "Intel Arc A750", "Intel Arc B580", "Intel Arc Graphics",
        "Intel Iris Xe Graphics", "Intel UHD Graphics", "AMD Radeon Graphics",
        "Apple M4 GPU", "Apple M3 GPU"
    };

    private static readonly List<int> RamOptions = new() { 4, 8, 12, 16, 24, 32, 48, 64, 96, 128 };

    private static string CleanCpuName(string raw)
    {
        var name = raw.Replace("(R)", "").Replace("(TM)", "").Trim();
        var at = name.IndexOf('@');
        if (at > 0) name = name[..at].Trim();
        return name;
    }

    private static string? CleanGpuName(string raw)
    {
        var value = Regex.Replace(raw, @"\(0x[0-9a-f]+\)", "", RegexOptions.IgnoreCase).Trim();

        var nvidia = Regex.Match(value, @"(?:RTX|GTX)\s+\d{4}(?:\s+(?:Ti|Super))?", RegexOptions.IgnoreCase);
        if (nvidia.Success) return "GeForce " + Regex.Replace(nvidia.Value, @"\s+", " ");

        var amd = Regex.Match(value, @"RX\s+\d{4}(?:\s+(?:XTX|XT))?", RegexOptions.IgnoreCase);
        if (amd.Success) return "Radeon " + Regex.Replace(amd.Value, @"\s+", " ").ToUpperInvariant().Replace("RX", "RX");

        var arc = Regex.Match(value, @"Arc\s*[AB]\d{3}", RegexOptions.IgnoreCase);
        if (arc.Success) return "Intel " + Regex.Replace(arc.Value, @"\s+", "").Replace("arc", "Arc").Replace("ARC", "Arc");

        if (value.Contains("Radeon", StringComparison.OrdinalIgnoreCase) && value.Contains("Graphics", StringComparison.OrdinalIgnoreCase))
            return "AMD Radeon Graphics";
        if (value.Contains("Iris", StringComparison.OrdinalIgnoreCase)) return "Intel Iris Xe Graphics";
        if (value.Contains("UHD", StringComparison.OrdinalIgnoreCase)) return "Intel UHD Graphics";
        if (value.Contains("Arc", StringComparison.OrdinalIgnoreCase)) return "Intel Arc Graphics";

        return value.Length > 0 ? value : null;
    }

    private static void PickCombo(ComboBox combo, string? displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName)) return;

        var normalized = Normalize(displayName);
        for (var i = 0; i < combo.Items.Count; i++)
        {
            if (Normalize(combo.Items[i]?.ToString() ?? "").Contains(normalized)
                || normalized.Contains(Normalize(combo.Items[i]?.ToString() ?? "")))
            {
                combo.SelectedIndex = i;
                return;
            }
        }

        if (!combo.Items.Contains(displayName)) combo.Items.Add(displayName);
        combo.SelectedItem = displayName;
    }

    private void PickRam(int ramGb)
    {
        var target = Math.Max(4, ramGb);
        var nearest = RamOptions.OrderBy(r => Math.Abs(r - target)).First();
        _cboRam.SelectedIndex = RamOptions.IndexOf(nearest);
    }

    private static string Normalize(string value) =>
        Regex.Replace(value.ToLowerInvariant(), @"[^a-z0-9]+", " ").Trim();

    private static string StatusLabel(string status) => status switch
    {
        "Green" => "Mượt 60+ FPS",
        "Yellow" => "Trung bình",
        "Red" => "Yếu",
        _ => "Trung bình"
    };
}
