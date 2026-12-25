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
    private readonly IAiService _aiService;
    private readonly IGameService _gameService;

    private ComboBox _cboGame = null!;
    private ComboBox _cboCpu = null!;
    private ComboBox _cboGpu = null!;
    private ComboBox _cboRam = null!;
    private Label _lblGpuNote = null!;
    private Label _lblHint = null!;
    private TextBox _txtResult = null!;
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
        Text = "AI Check Cấu hình PC";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(620, 520);
        MinimumSize = new Size(560, 460);
        Font = FrostyTheme.UiFont;
        AutoScaleMode = AutoScaleMode.Dpi;

        var panel = new FrostyPanel { Dock = DockStyle.Fill, Padding = new Padding(16), AutoScroll = true };

        var lblTitle = new Label
        {
            Text = "Đối chiếu máy của bạn với yêu cầu của game",
            Location = new Point(16, 10),
            AutoSize = true,
            Font = FrostyTheme.HeaderFont
        };

        var lblGame = new Label { Text = "Game:", Location = new Point(16, 48), AutoSize = true };
        _cboGame = new ComboBox { Location = new Point(16, 72), Width = 560, DropDownStyle = ComboBoxStyle.DropDownList };

        var lblCpu = new Label { Text = "CPU", Location = new Point(16, 112), AutoSize = true };
        _cboCpu = new ComboBox { Location = new Point(16, 136), Width = 560, DropDownStyle = ComboBoxStyle.DropDownList };
        _cboCpu.Items.AddRange(CpuOptions);

        var lblGpu = new Label { Text = "GPU", Location = new Point(16, 176), AutoSize = true };
        _cboGpu = new ComboBox { Location = new Point(16, 200), Width = 560, DropDownStyle = ComboBoxStyle.DropDownList };
        _cboGpu.Items.AddRange(GpuOptions);

        _lblGpuNote = new Label
        {
            Location = new Point(16, 232),
            Size = new Size(560, 36),
            AutoSize = false,
            ForeColor = FrostyTheme.Lime,
            Text = ""
        };

        var lblRam = new Label { Text = "RAM", Location = new Point(16, 272), AutoSize = true };
        _cboRam = new ComboBox { Location = new Point(16, 296), Width = 560, DropDownStyle = ComboBoxStyle.DropDownList };
        foreach (var ram in RamOptions) _cboRam.Items.Add(ram + " GB");
        _cboRam.SelectedIndex = RamOptions.IndexOf(16);

        _btnScan = new FrostyButton(primary: true)
        {
            Text = "⚡ Tự động quét máy tôi",
            Location = new Point(16, 340),
            Size = new Size(240, 38)
        };
        _btnScan.Click += (s, e) => RunScan();

        _btnCheck = new FrostyButton
        {
            Text = "Check ngay",
            Location = new Point(270, 340),
            Size = new Size(200, 38)
        };
        _btnCheck.Click += async (s, e) => await RunCheckAsync();

        _lblHint = new Label { Location = new Point(16, 386), Size = new Size(560, 20), AutoSize = false, Text = "" };

        var lblResult = new Label { Text = "Kết quả", Location = new Point(16, 412), AutoSize = true, Font = FrostyTheme.HeaderFont };
        _txtResult = new TextBox
        {
            Location = new Point(16, 436),
            Size = new Size(560, 110),
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Text = "Chọn cấu hình rồi bấm \"Check ngay\", hoặc bấm \"Tự động quét máy tôi\" để điền nhanh CPU/GPU/RAM."
        };

        panel.Controls.AddRange(new Control[]
        {
            lblTitle, lblGame, _cboGame, lblCpu, _cboCpu, lblGpu, _cboGpu,
            _lblGpuNote, lblRam, _cboRam, _btnScan, _btnCheck, _lblHint, lblResult, _txtResult
        });
        Controls.Add(panel);

        FrostyTheme.ApplyAll(this);
    }

    private async Task LoadGamesAsync()
    {
        await this.RunSafeAsync(async () =>
        {
            _games = (await _gameService.GetAllVisibleAsync()).ToList();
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

        _btnCheck.Enabled = false;
        _btnScan.Enabled = false;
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

            _txtResult.Text = string.IsNullOrWhiteSpace(analysis)
                ? "Chưa nhận được kết quả. Vui lòng thử lại."
                : $"{StatusLabel(status)}\n{analysis.Trim()}";
        }
        catch (Exception)
        {
            _txtResult.Text = "Không thể kết nối Frosty AI. Vui lòng thử lại sau.";
        }
        finally
        {
            _btnCheck.Enabled = true;
            _btnScan.Enabled = true;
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
