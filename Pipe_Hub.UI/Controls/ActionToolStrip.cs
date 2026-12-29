using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Controls;

/// <summary>Thanh tác vụ dùng cho cả trang danh sách và Form độc lập.</summary>
public sealed class ActionToolStrip : ToolStrip
{
    public ActionToolStrip()
    {
        Dock = DockStyle.Top;
        GripStyle = ToolStripGripStyle.Hidden;
        Padding = new Padding(4);
        FrostyTheme.ApplyToolStrip(this);
    }

    public ToolStripButton AddButton(string text, Action onClick, ToolStripItem? before = null)
    {
        var button = new ToolStripButton(text) { DisplayStyle = ToolStripItemDisplayStyle.Text };
        button.Click += (_, _) => onClick();
        if (before == null) Items.Add(button);
        else InsertBefore(before, button);
        return button;
    }

    public ToolStripButton AddAsyncButton(string text, Func<Task> onClick, ToolStripItem? before = null) =>
        AddButton(text, async () => await this.RunSafeAsync(onClick), before);

    public ToolStripSeparator AddSeparator()
    {
        var separator = new ToolStripSeparator();
        Items.Add(separator);
        return separator;
    }

    // Dùng nút mốc để giữ thứ tự khi một vai trò bị ẩn bớt nút.
    public void InsertBefore(ToolStripItem anchor, params ToolStripItem[] items) =>
        InsertGroup(anchor, items, after: false);

    public void InsertAfter(ToolStripItem anchor, params ToolStripItem[] items) =>
        InsertGroup(anchor, items, after: true);

    private void InsertGroup(ToolStripItem anchor, ToolStripItem[] items, bool after)
    {
        int index = Items.IndexOf(anchor);
        if (index < 0) throw new ArgumentException("Nút mốc phải thuộc thanh tác vụ này.", nameof(anchor));
        if (after) index++;
        foreach (var item in items) Items.Insert(index++, item);
    }
}
