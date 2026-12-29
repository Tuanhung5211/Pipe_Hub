using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Controls;

/// <summary>Thông tin của đúng dòng đang được xét duyệt. Không giữ nội dung cũ khi hết kết quả.</summary>
internal sealed class ReviewDetails : Panel
{
    private readonly Label _title = new()
    {
        Dock = DockStyle.Top, ForeColor = FrostyTheme.Accent, AutoEllipsis = true, UseMnemonic = false
    };
    private readonly TextBox _body = new()
    {
        Dock = DockStyle.Fill, ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Vertical,
        BorderStyle = BorderStyle.None, ForeColor = FrostyTheme.Text, BackColor = FrostyTheme.DetailBackdrop
    };

    internal ReviewDetails(string name)
    {
        Dock = DockStyle.Bottom;
        Visible = false;
        BackColor = FrostyTheme.DetailBackdrop;
        _body.AccessibleName = name;
        Controls.AddRange([_body, _title]);
    }

    internal void Configure(DataGridView grid)
    {
        int Px(int n) => FrostyTheme.StorePixels(n, DeviceDpi);
        grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.DisplayedCellsExceptHeaders;
        grid.DefaultCellStyle.Padding = new Padding(Px(8));
        Height = Px(172);
        Padding = new Padding(Px(14), Px(10), Px(12), Px(8));
        _title.Font = FrostyTheme.StoreText(DeviceDpi).Nav;
        _title.Height = Px(28);
        _body.Font = FrostyTheme.StoreText(DeviceDpi).Body;
        DarkScrollPanel.ApplyDarkScrollTheme(_body);
    }

    internal void Display(string title, string body)
    {
        _title.Text = title;
        _body.Text = body;
        Visible = title.Length > 0;
    }
}
