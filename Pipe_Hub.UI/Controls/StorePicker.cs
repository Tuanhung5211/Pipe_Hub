using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Controls;

internal sealed class StorePicker : Button
{
    private readonly ContextMenuStrip _menu = new() { ShowImageMargin = false };
    private string[] _items = [];
    internal int Index { get; private set; }
    internal int Count => _items.Length;
    internal string? Value => Index == 0 ? null : _items[Index];
    internal event Action? Changed;

    internal StorePicker(string label)
    {
        AccessibleName = label;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        BackColor = FrostyTheme.StoreSearch;
        ForeColor = FrostyTheme.Accent;
        Cursor = Cursors.Hand;
        UseMnemonic = false;
        AutoEllipsis = true;
        Click += (_, _) =>
        {
            if (Environment.GetEnvironmentVariable("PIPEHUB_OFFSCREEN") == "1" ||
                Environment.GetEnvironmentVariable("PIPEHUB_CAPTURE") == "1") return;
            _menu.MinimumSize = new Size(Width, 0);
            _menu.Show(this, new Point(0, Height));
        };
    }

    internal void SetItems(string[] items, Func<string, string>? display = null)
    {
        _items = items;
        while (_menu.Items.Count > 0) _menu.Items[0].Dispose();
        for (int i = 0; i < items.Length; i++)
        {
            int index = i;
            var option = new ToolStripMenuItem(display?.Invoke(items[i]) ?? items[i]);
            option.Click += (_, _) => { SelectIndex(index); Changed?.Invoke(); };
            _menu.Items.Add(option);
        }
        FrostyTheme.ApplyToolStrip(_menu);
        SelectIndex(0);
    }

    internal void SelectValue(string? value) => SelectIndex(Array.IndexOf(_items, value));

    internal void SelectIndex(int index)
    {
        if (_items.Length == 0) return;
        Index = Math.Clamp(index, 0, _items.Length - 1);
        Text = _menu.Items[Index].Text + "   ▾";
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _menu.Dispose();
        base.Dispose(disposing);
    }
}
