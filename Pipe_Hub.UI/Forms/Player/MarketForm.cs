using Pipe_Hub.BLL.Common;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Forms.Main;
using Pipe_Hub.UI.Forms.Shared;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

public sealed partial class MarketForm : Form
{
    private const string Store = "store", Inventory = "inventory", Selling = "selling", History = "history";
    private readonly IMarketService _market;
    private readonly IInGameItemService _items;
    private readonly WorkspaceFilters _tabs = new("", ("", "Đang bán"), (Store, "Nhà phát hành"),
        (Inventory, "Kho của tôi"), (Selling, "Tin của tôi"), (History, "Lịch sử chợ"));
    private readonly TextBox _search = new() { PlaceholderText = "Tìm vật phẩm hoặc game", AccessibleName = "Tìm vật phẩm hoặc game" };
    private readonly DarkChoiceBox _games = new() { DropDownStyle = ComboBoxStyle.DropDownList, DarkFrame = true, AccessibleName = "Lọc theo game" };
    private readonly DataGridView _grid = new();
    private readonly FrostyButton _wallet = new(secondary: true);
    private readonly FrostyButton _refresh = new() { Text = "Làm mới" };
    private readonly FrostyButton _sell = new(primary: true, buy: true) { Text = "Bán vật phẩm" };
    private readonly FrostyButton _action = new(primary: true) { Enabled = false };
    private readonly Label _selectedName = Caption(), _detail = Caption(), _status = Caption();
    private MarketSnapshot? _data;
    private bool _busy;
    private string Tab => _tabs.Selected;
    private Row? Selected => _grid.CurrentRow?.DataBoundItem as Row;
    private int Px(int n) => FrostyTheme.StorePixels(n, DeviceDpi);
    private static Label Caption() => new()
    {
        AutoEllipsis = true, UseMnemonic = false, TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill
    };

    public MarketForm(IMarketService market, IInGameItemService items)
    {
        (_market, _items) = (market, items);
        Text = "Chợ vật phẩm";
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size(1200, 720);
        FrostyTheme.Apply(this);
        _tabs.ChartState(false, false);
        _tabs.MinimumSize = new Size(0, Px(46));
        _tabs.FilterChanged += () => Bind();
        _grid.SelectionChanged += (_, _) => Preview();
        _grid.CellDoubleClick += async (_, e) => { if (e.RowIndex >= 0) await ActAsync(); };
        _wallet.Click += (_, _) => (TopLevelControl as MainForm)?.OpenWalletPage();
        _refresh.Click += async (_, _) => await ReloadAsync();
        _sell.Click += (_, _) => Switch(Inventory);
        _action.Click += async (_, _) => await ActAsync();
        _search.TextChanged += (_, _) => Bind();
        _games.SelectedIndexChanged += (_, _) => Bind();
        this.RegisterShortcut(Keys.F5, async () => await ReloadAsync());
        this.RegisterShortcut(Keys.Control | Keys.F, () => { _search.Focus(); _search.SelectAll(); });
        Load += async (_, _) =>
        {
            LayoutPage();
            await ReloadAsync();
        };
    }

    private void LayoutPage()
    {
        var font = FrostyTheme.StoreText(DeviceDpi);
        void Fit()
        {
            int side = Math.Max(Px(20), (ClientSize.Width - 1200) / 2);
            Padding = new Padding(side, Px(14), side, Px(15));
        }
        ClientSizeChanged += (_, _) => Fit();
        Fit();
        var heading = new BufferedPanel
        {
            Dock = DockStyle.Top, Height = Px(86), BackColor = FrostyTheme.ChartPanel,
            Padding = new Padding(Px(20), Px(10), Px(16), Px(10))
        };
        heading.Paint += (_, e) => FrostyTheme.DrawVerticalGradient(e.Graphics, heading.ClientRectangle,
            FrostyTheme.ChartPanel, FrostyTheme.ChartBackdrop);
        var title = Caption();
        title.Text = Text;
        title.Font = font.DetailTitle;
        title.ForeColor = FrostyTheme.StoreWhite;
        title.BackColor = Color.Transparent;
        _status.Dock = DockStyle.Bottom;
        _status.Height = Px(26);
        _status.BackColor = Color.Transparent;
        _status.Font = font.Body;
        _status.ForeColor = FrostyTheme.Ice;
        _wallet.Dock = _sell.Dock = DockStyle.Fill;
        _wallet.Font = _sell.Font = font.Nav;
        var actions = new TableLayoutPanel { Dock = DockStyle.Right, Width = Px(362), ColumnCount = 2,
            Padding = new Padding(0, Px(9), 0, Px(9)), BackColor = Color.Transparent };
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
        actions.Controls.AddRange([_wallet, _sell]);
        heading.Controls.AddRange([title, _status, actions]);

        var tools = new TableLayoutPanel
        {
            Dock = DockStyle.Top, ColumnCount = 3, Height = Px(58), BackColor = FrostyTheme.Panel,
            Padding = new Padding(Px(10), Px(7), Px(10), Px(7))
        };
        tools.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
        tools.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
        tools.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Px(126)));
        FrostyTheme.ApplyTextBox(_search);
        _games.BackColor = _search.BackColor = FrostyTheme.StoreSearch;
        _games.ForeColor = _search.ForeColor = FrostyTheme.StoreWhite;
        _games.Font = _search.Font = font.Body;
        _games.FlatStyle = FlatStyle.Flat;
        _games.Anchor = _search.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        _games.Margin = _search.Margin = new Padding(Px(4), 0, Px(14), 0);
        _refresh.Dock = DockStyle.Fill;
        _refresh.Font = font.Nav;
        tools.Controls.AddRange([_search, _games, _refresh]);
        DarkScrollPanel.ApplyDarkScrollTheme(_games);
        var bottom = new BufferedPanel { Dock = DockStyle.Bottom, Height = Px(96), BackColor = FrostyTheme.SearchToolbar,
            Padding = new Padding(Px(16), Px(10), Px(16), Px(10)) };
        _action.Dock = DockStyle.Right;
        _action.Width = Px(215);
        _action.Font = font.Section;
        _selectedName.Dock = DockStyle.Top;
        _selectedName.Font = font.Section;
        _selectedName.ForeColor = FrostyTheme.StoreWhite;
        _selectedName.Height = Px(28);
        _detail.ForeColor = FrostyTheme.Text;
        _detail.Font = font.Body;
        _detail.Padding = new Padding(0, 0, Px(10), 0);
        bottom.Controls.AddRange([_detail, _selectedName, _action]);
        ConfigureGrid();
        Controls.AddRange([_grid, bottom, tools, _tabs, heading]);
    }

    private void Switch(string tab)
    {
        _tabs.SelectFilter(tab);
        _search.Clear();
        if (_games.Items.Count > 0) _games.SelectedIndex = 0;
        Bind();
    }

    private async Task ReloadAsync(Func<Task<Result>>? operation = null, string? success = null)
    {
        if (_busy || IsDisposed) return;
        _busy = true;
        _action.Enabled = _refresh.Enabled = _tabs.Enabled = _sell.Enabled = _wallet.Enabled = false;
        _status.Text = operation == null ? "Đang tải chợ…" : "Đang xử lý…";
        bool firstVisit = _data == null && operation == null;
        bool refreshed = false;
        string? message = null;
        try
        {
            await this.RunSafeAsync(async () =>
            {
                if (operation != null)
                {
                    var result = await operation();
                    if (IsDisposed) return;
                    message = result.IsSuccess ? success : result.ErrorMessage;
                }
                var snapshot = await _market.ReadAsync();
                if (IsDisposed) return;
                _data = snapshot;
                if (firstVisit && !snapshot.Listings.Any(l => !l.Mine && l.Tradable && l.ClosedAt == null)
                    && snapshot.Items.Any(i => !i.IsDeleted))
                    _tabs.SelectFilter(Store);
                _wallet.Text = $"Ví   {snapshot.Balance:N0} đ";
                var previous = (_games.SelectedItem as GameChoice)?.Id ?? 0;
                var choices = snapshot.Items.Select(i => new GameChoice(i.GameId, i.GameTitle))
                    .Concat(snapshot.Listings.Select(l => new GameChoice(l.GameId, l.Game)))
                    .DistinctBy(g => g.Id).OrderBy(g => g.Title).ToList();
                choices.Insert(0, new GameChoice(0, "Tất cả trò chơi"));
                _games.DataSource = choices;
                _games.SelectedItem = choices.FirstOrDefault(c => c.Id == previous) ?? choices[0];
                refreshed = true;
                if (TopLevelControl is MainForm main) await main.LoadWalletBalanceAsync();
            });
        }
        finally
        {
            _busy = false;
            if (!IsDisposed)
            {
                _refresh.Enabled = _tabs.Enabled = _sell.Enabled = _wallet.Enabled = true;
                if (refreshed)
                {
                    Bind();
                    if (message != null) _status.Text = message;
                }
                else
                {
                    _data = null;
                    _grid.DataSource = null;
                    _action.Enabled = false;
                    _wallet.Text = "Ví";
                    _selectedName.Text = message ?? "Dữ liệu chưa cập nhật";
                    _detail.Text = "Nhấn F5 để kiểm tra lại trước khi giao dịch.";
                    _status.Text = "Không tải được chợ. Hãy chọn Làm mới.";
                }
            }
        }
    }

    private async Task ActAsync()
    {
        if (_busy || !_action.Enabled) return;
        var row = Selected;
        if (row == null)
        {
            Switch(Tab == "" || Tab == Inventory ? Store : "");
            return;
        }
        if (!row.OwnGame)
        {
            (TopLevelControl as MainForm)?.OpenGameDetailPage(row.GameId);
            return;
        }
        string label = $"{row.Name}  ·  {row.Game}";
        if (Tab == Inventory)
        {
            using var amount = new NumericUpDown { Maximum = 1_000_000_000, Minimum = 1,
                Value = Math.Clamp(row.Price, 1, 1_000_000_000), ThousandsSeparator = true, AccessibleName = "Giá rao bán" };
            if (!DecisionDialog.Show(this, "Bán một vật phẩm", label,
                "Giá bán (đ) · Bạn nhận đủ số tiền khi có người mua.", amount, "Đăng bán")) return;
            var price = amount.Value;
            await ReloadAsync(() => _market.ListAsync(row.ItemId, price), $"Đã đăng bán {row.Name} với giá {price:N0} đ.");
            return;
        }
        if (Tab == Selling)
        {
            if (Confirm($"Hủy tin bán {label} với giá {row.Price:N0} đ?"))
                await ReloadAsync(() => _market.CancelAsync(row.Id), "Đã hủy tin. Vật phẩm có thể được đăng lại.");
            return;
        }
        if (Tab == History) return;
        if (row.Price > _data!.Balance)
        {
            (TopLevelControl as MainForm)?.OpenWalletPage();
            return;
        }
        var source = Tab == Store ? "nhà phát hành" : $"người chơi · tin #{row.Id}";
        if (!Confirm($"Mua 1 × {label} từ {source}?\n\nThanh toán {row.Price:N0} đ\nSố dư sau khi mua {_data.Balance - row.Price:N0} đ")) return;
        await ReloadAsync(Tab == Store ? () => _items.PurchaseAsync(row.ItemId, row.Price) :
            () => _market.BuyAsync(row.Id, row.Price), $"Đã mua {row.Name}. Xem trong Kho của tôi.");
    }

    private bool Confirm(string text) => MessageBox.Show(this, text, Text, MessageBoxButtons.YesNo,
        MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
}
