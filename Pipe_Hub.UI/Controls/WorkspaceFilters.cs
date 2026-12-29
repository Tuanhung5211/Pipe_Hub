using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Controls;

/// <summary>Nhóm lọc nhanh của bảng, kèm lựa chọn dành thêm chỗ cho các dòng dữ liệu.</summary>
internal sealed class WorkspaceFilters : Panel
{
    private readonly Dictionary<string, Button> _buttons = new();
    private readonly Button _chart;
    private readonly string _chartName;
    private string _selected = "";

    internal string Selected => _selected;
    internal bool? ShowChart { get; private set; }
    internal event Action? FilterChanged;
    internal event Action? ChartChanged;

    internal WorkspaceFilters(string chartName, params (string Key, string Caption)[] choices)
    {
        _chartName = chartName;
        Dock = DockStyle.Top;
        BackColor = FrostyTheme.SearchToolbar;
        var group = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        foreach (var (key, caption) in choices)
        {
            var button = CreateButton(caption);
            button.Tag = caption;
            button.Click += (_, _) =>
            {
                if (key == _selected) return;
                SelectFilter(key);
                FilterChanged?.Invoke();
            };
            _buttons.Add(key, button);
            group.Controls.Add(button);
        }
        _chart = CreateButton(chartName);
        _chart.Dock = DockStyle.Right;
        _chart.Click += (_, _) =>
        {
            ShowChart = !_expanded;
            ChartChanged?.Invoke();
        };
        Controls.AddRange([group, _chart]);
        SelectFilter("");
        ResizeButtons();
        DpiChangedAfterParent += (_, _) => ResizeButtons();
    }

    private bool _expanded;

    internal void ChartState(bool expanded, bool available = true)
    {
        _expanded = expanded;
        _chart.Visible = available;
        _chart.Text = expanded ? $"Ẩn {_chartName}" : $"Hiện {_chartName}";
    }

    internal void SelectFilter(string key)
    {
        _selected = key;
        foreach (var (id, button) in _buttons)
        {
            button.BackColor = id == key ? FrostyTheme.StoreTab : FrostyTheme.SearchToolbar;
            button.ForeColor = id == key ? FrostyTheme.StoreWhite : FrostyTheme.Text;
            button.AccessibleDescription = id == key ? "Đang chọn" : null;
        }
    }

    internal void Count(string key, int? count)
    {
        var button = _buttons[key];
        button.Text = count.HasValue ? $"{button.Tag}   {count:N0}" : (string)button.Tag!;
    }

    private static Button CreateButton(string caption) => new()
    {
        Text = caption, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
        FlatStyle = FlatStyle.Flat, UseVisualStyleBackColor = false,
        FlatAppearance = { BorderSize = 0, MouseOverBackColor = FrostyTheme.StoreWishlist },
        BackColor = FrostyTheme.SearchToolbar, ForeColor = FrostyTheme.Accent, UseMnemonic = false
    };

    private void ResizeButtons()
    {
        int Px(int n) => FrostyTheme.StorePixels(n, DeviceDpi);
        var fonts = FrostyTheme.StoreText(DeviceDpi);
        Padding = new Padding(Px(8), Px(4), Px(8), Px(5));
        foreach (var button in _buttons.Values.Append(_chart))
        {
            button.Font = fonts.Nav;
            button.Margin = new Padding(0, 0, Px(3), 0);
            button.Padding = new Padding(Px(8), Px(3), Px(8), Px(3));
        }
        Height = _chart.PreferredSize.Height + Padding.Vertical;
    }
}
