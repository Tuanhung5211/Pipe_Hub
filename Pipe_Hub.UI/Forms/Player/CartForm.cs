using Microsoft.Extensions.DependencyInjection;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

/// <summary>
/// Giỏ hàng (T7 Bước 1, làm theo mô tả — chưa đối chiếu ảnh `ref/client/`):
/// cột nội dung theo ContentColumnWidth; trái là các hàng 72px (capsule 184x69, tên,
/// PriceBlock, liên kết Xóa ở phải, hover theo SearchRowBg); phải là khung
/// "Tổng ước tính" (nền BuyBox) gồm số game, tổng tiền, số dư ví, nút xanh
/// Thanh toán (không đủ số dư thì cảnh báo + nút Nạp ví thay thế) và nút phụ
/// Tiếp tục mua sắm. Thêm game chỉ từ cửa hàng. Giỏ trống hiện thông báo + nút Về cửa hàng.
/// </summary>
public class CartForm : Form
{
    private readonly ICartService _cartService;
    private readonly IWalletService _walletService;
    private readonly IServiceProvider _serviceProvider;
    private readonly ImageCache _cache = new(ImageCacheCapacity);
    private const int ImageCacheCapacity = 120;

    private Panel _colPanel = null!;
    private DarkScrollPanel _listScroller = null!;
    private Panel _emptyPanel = null!;
    private Label _lblCartCount = null!;
    private Label _lblCartTotal = null!;
    private Label _lblBalance = null!;
    private Label _lblWarn = null!;
    private FrostyButton _btnCheckout = null!;
    private FrostyButton _btnTopUp = null!;
    private FrostyButton _btnClear = null!;
    private FrostyButton _btnContinue = null!;
    private StatusStrip _statusStrip = null!;
    private ToolStripStatusLabel _lblCount = null!;

    private List<CartItemDto> _items = new();
    private decimal _balance;
    private bool _balanceLoaded;

    public CartForm(
        ICartService cartService,
        IGameService gameService,
        IWalletService walletService,
        IServiceProvider serviceProvider)
    {
        _cartService = cartService;
        _walletService = walletService;
        _serviceProvider = serviceProvider;
        InitializeComponents();
        Load += async (s, e) => await LoadAllAsync();
    }

    private void InitializeComponents()
    {
        Text = "Giỏ hàng";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(1100, 640);
        MinimumSize = new Size(880, 480);
        Font = FrostyTheme.UiFont;
        AutoScaleMode = AutoScaleMode.Dpi;

        _colPanel = new Panel { Location = new Point(0, 0), Size = new Size(1060, ClientSize.Height), BackColor = FrostyTheme.Page };
        _colPanel.Paint += (s, e) => FrostyTheme.DrawVerticalGradient(e.Graphics, _colPanel.ClientRectangle,
            FrostyTheme.Panel, FrostyTheme.Page);
        _colPanel.Resize += (_, _) => CenterColumn();

        var header = new Panel { Dock = DockStyle.Top, Height = 52, Padding = new Padding(16, 10, 16, 6), BackColor = Color.Transparent, Tag = "frosty-transparent" };
        var lblTitle = new Label
        {
            Dock = DockStyle.Left,
            Width = 420,
            Text = "Giỏ hàng của bạn",
            Font = FrostyTheme.PageTitleFont,
            ForeColor = Color.White,
            BackColor = Color.Transparent,
            Tag = "frosty-transparent",
            TextAlign = ContentAlignment.MiddleLeft
        };
        header.Controls.Add(lblTitle);

        var body = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Tag = "frosty-transparent" };
        body.Padding = new Padding(16, 4, 16, 12);

        _listScroller = new DarkScrollPanel { Dock = DockStyle.Fill, Padding = new Padding(0, 0, 6, 0) };
        _listScroller.Resize += (_, _) => UpdateRowWidths();

        _emptyPanel = BuildEmptyPanel();
        _emptyPanel.Visible = false;

        var summary = BuildSummaryPanel();

        // Docking: Fill (body) thêm sau cùng; trong body, Fill (_listScroller) thêm sau Right (summary).
        body.Controls.Add(_listScroller);
        body.Controls.Add(_emptyPanel);
        body.Controls.Add(summary);
        _emptyPanel.BringToFront();

        // T14 mục 1: chỉ giữ StatusStrip của MainForm — ẩn strip riêng (cũng là hai mảng lệch màu ở góc dưới giỏ).
        _statusStrip = new StatusStrip { Dock = DockStyle.Bottom, Visible = false };
        _lblCount = new ToolStripStatusLabel { Text = "0 game trong giỏ", Spring = true, TextAlign = ContentAlignment.MiddleLeft };
        _statusStrip.Items.Add(_lblCount);

        _colPanel.Controls.Add(body);
        _colPanel.Controls.Add(header);

        Controls.Add(_colPanel);
        Controls.Add(_statusStrip);
        _colPanel.BringToFront();

        // T13 mục 5: gradient nền trang trải hết bề ngang (hai bên cột 1200px không còn mảng đen).
        Paint += (s, e) => FrostyTheme.PaintPageGradient(this, e);
        CenterColumn();
        Resize += (_, _) => CenterColumn();

        FrostyTheme.ApplyAll(this);
    }

    private Panel BuildSummaryPanel()
    {
        var panel = new Panel
        {
            Dock = DockStyle.Right,
            Width = 300,
            BackColor = FrostyTheme.PanelSoft,
            Padding = new Padding(14)
        };

        var lblHead = new Label
        {
            Dock = DockStyle.Top,
            Height = 28,
            Text = "Tổng ước tính",
            Font = FrostyTheme.HeaderFont,
            ForeColor = FrostyTheme.BuyBoxText,
            BackColor = FrostyTheme.PanelSoft,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = new Padding(0, 0, 0, 8)
        };

        _lblCartCount = new Label
        {
            Dock = DockStyle.Top,
            Height = 22,
            Text = "Số game: 0",
            ForeColor = FrostyTheme.Text,
            BackColor = FrostyTheme.PanelSoft,
            TextAlign = ContentAlignment.MiddleLeft
        };

        _lblCartTotal = new Label
        {
            Dock = DockStyle.Top,
            Height = 30,
            Text = "Tổng cộng: 0đ",
            Font = FrostyTheme.SectionTitleFont,
            ForeColor = FrostyTheme.Lime,
            BackColor = FrostyTheme.PanelSoft,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = new Padding(0, 2, 0, 8)
        };

        _lblBalance = new Label
        {
            Dock = DockStyle.Top,
            Height = 22,
            Text = "Số dư ví: …",
            ForeColor = FrostyTheme.TextMuted,
            BackColor = FrostyTheme.PanelSoft,
            TextAlign = ContentAlignment.MiddleLeft
        };

        _lblWarn = new Label
        {
            Dock = DockStyle.Top,
            // T13 chụp kiểm chứng: 36px cắt dòng hai của cảnh báo số dư — nâng lên 46px.
            Height = 46,
            Text = string.Empty,
            ForeColor = FrostyTheme.ReviewNegative,
            BackColor = FrostyTheme.PanelSoft,
            AutoEllipsis = false,
            Margin = new Padding(0, 4, 0, 8),
            Visible = false
        };

        _btnCheckout = new FrostyButton(primary: true, buy: true)
        {
            Text = "Thanh toán",
            Dock = DockStyle.Top,
            Height = 40,
            Margin = new Padding(0, 6, 0, 8)
        };
        _btnCheckout.Click += async (s, e) => await OpenCheckoutAsync();

        _btnTopUp = new FrostyButton(primary: true, buy: true)
        {
            Text = "Nạp ví",
            Dock = DockStyle.Top,
            Height = 40,
            Margin = new Padding(0, 6, 0, 8),
            Visible = false
        };
        _btnTopUp.Click += (s, e) => OpenWalletPage();

        _btnContinue = new FrostyButton
        {
            Text = "Tiếp tục mua sắm",
            Dock = DockStyle.Top,
            Height = 34,
            // T14 mục 5: giãn các nút bên phải cách nhau đều 8px.
            Margin = new Padding(0, 0, 0, 8)
        };
        _btnContinue.Click += (s, e) => TryOpenStorefront();

        _btnClear = new FrostyButton
        {
            Text = "Xóa hết",
            Dock = DockStyle.Top,
            Height = 34,
            Margin = new Padding(0, 0, 0, 0)
        };
        _btnClear.Click += async (s, e) => await ClearCartAsync();

        // Dock.Top xếp ngược thứ tự thêm: thêm từ dưới lên trên.
        panel.Controls.Add(_btnClear);
        panel.Controls.Add(_btnContinue);
        panel.Controls.Add(_btnTopUp);
        panel.Controls.Add(_btnCheckout);
        panel.Controls.Add(_lblWarn);
        panel.Controls.Add(_lblBalance);
        panel.Controls.Add(_lblCartTotal);
        panel.Controls.Add(_lblCartCount);
        panel.Controls.Add(lblHead);
        return panel;
    }

    private void CenterColumn()
    {
        if (_colPanel is null) return;
        var w = FrostyTheme.ContentColumnWidth(Math.Max(280, ClientSize.Width));
        _colPanel.Width = w;
        _colPanel.Left = Math.Max(0, (ClientSize.Width - w) / 2);
        _colPanel.Height = ClientRectangle.Height;
    }

    private async Task LoadAllAsync()
    {
        await this.RunSafeAsync(async () =>
        {
            await ReloadCartAsync();
            var wallet = await _walletService.GetMyWalletAsync();
            _balance = wallet.Balance;
            _balanceLoaded = true;
            UpdateSummary();
        });
    }

    private async Task ReloadCartAsync()
    {
        _items = (await _cartService.GetAsync()).ToList();
        RebuildRows();
        UpdateSummary();
    }

    /// <summary>Thêm game vào giỏ (lưu bền). Trả false nếu bị từ chối (đã mua/đã có trong giỏ...).</summary>
    public async Task<bool> AddGameAsync(GameDto game)
    {
        var result = await _cartService.AddAsync(game.Id);
        if (!result.IsSuccess)
        {
            MessageBox.Show(result.ErrorMessage ?? "Không thêm được game vào giỏ.",
                "Giỏ hàng", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        await ReloadCartAsync();
        return true;
    }

    private async Task RemoveByIdAsync(int gameId)
    {
        await this.RunSafeAsync(async () =>
        {
            var result = await _cartService.RemoveAsync(gameId);
            if (!result.IsSuccess)
            {
                MessageBox.Show(result.ErrorMessage ?? "Không xóa được game khỏi giỏ.",
                    "Giỏ hàng", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            await ReloadCartAsync();
        });
    }

    private async Task ClearCartAsync()
    {
        if (_items.Count == 0) return;
        await this.RunSafeAsync(async () =>
        {
            foreach (var item in _items.ToList())
            {
                var result = await _cartService.RemoveAsync(item.GameId);
                if (!result.IsSuccess)
                {
                    MessageBox.Show(result.ErrorMessage ?? "Không xóa được game khỏi giỏ.",
                        "Giỏ hàng", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    break;
                }
            }
            await ReloadCartAsync();
        });
    }

    private void RebuildRows()
    {
        var oldRows = _listScroller.Content.Controls.OfType<CartRowControl>().ToList();
        foreach (var row in oldRows)
        {
            _listScroller.Content.Controls.Remove(row);
            row.Dispose();
        }

        var rowWidth = Math.Max(320, _listScroller.ClientSize.Width - 24);
        foreach (var item in _items)
        {
            // T11 Bước 1: hàng tự vẽ (CartRowControl) — tên lấy toàn bộ phần còn lại theo bề rộng đo của giá + Xóa.
            var row = new CartRowControl
            {
                Location = new Point(12, _listScroller.Content.Controls.Count * (FrostyTheme.SearchRowHeight + 8)),
                Width = rowWidth
            };
            row.Bind(item.GameId, item.Title, item.UnitPrice, item.CoverImagePath, _cache);
            row.DeleteClicked += async id => await RemoveByIdAsync(id);
            _listScroller.Content.Controls.Add(row);
        }

        _listScroller.Visible = _items.Count > 0;
        _emptyPanel.Visible = _items.Count == 0;
        _lblCount.Text = $"{_items.Count} game trong giỏ";
    }

    private void UpdateRowWidths()
    {
        if (_listScroller is null) return;
        var w = Math.Max(320, _listScroller.ClientSize.Width - 24);
        foreach (var row in _listScroller.Content.Controls.OfType<CartRowControl>())
            row.Width = w;
    }

    private void UpdateSummary()
    {
        var total = _items.Sum(i => i.UnitPrice);
        _lblCartCount.Text = $"Số game: {_items.Count}";
        _lblCartTotal.Text = $"Tổng cộng: {FrostyTheme.FormatPrice(total)}";
        _lblBalance.Text = _balanceLoaded ? $"Số dư ví: {FrostyTheme.FormatPrice(_balance)}" : "Số dư ví: …";

        var insufficient = _balanceLoaded && total > 0 && total > _balance;
        _lblWarn.Text = insufficient ? "Số dư ví không đủ. Hãy nạp ví để thanh toán." : string.Empty;
        _lblWarn.Visible = insufficient;
        _btnTopUp.Visible = insufficient;
        _btnCheckout.Visible = !insufficient;
        _btnClear.Visible = _items.Count > 0;
        _btnCheckout.Enabled = _items.Count > 0;
    }

    private void OpenDetailById(int gameId)
    {
        for (Control? c = this; c is not null; c = c.Parent)
        {
            if (c is Pipe_Hub.UI.Forms.Main.MainForm main)
            {
                main.OpenGameDetailPage(gameId);
                return;
            }
        }
    }

    private void OpenWalletPage()
    {
        for (Control? c = this; c is not null; c = c.Parent)
        {
            if (c is Pipe_Hub.UI.Forms.Main.MainForm main)
            {
                main.OpenWalletPage();
                return;
            }
        }
        Close();
    }

    private Panel BuildEmptyPanel()
    {
        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            // T13 mục 4: nền vùng trống dùng Panel liền với vùng danh sách — không mảng Page đen lệch.
            BackColor = FrostyTheme.Panel,
            Tag = "frosty-transparent"
        };
        var flow = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            BackColor = Color.Transparent
        };
        var lbl = new Label
        {
            Text = "Giỏ hàng của bạn đang trống.\nHãy khám phá cửa hàng và thêm game yêu thích.",
            AutoSize = true,
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = FrostyTheme.TextMuted,
            Margin = new Padding(0, 0, 0, 12)
        };
        var btnStore = new FrostyButton(primary: true) { Text = "Về cửa hàng", Size = new Size(160, 34) };
        btnStore.Click += (s, e) => TryOpenStorefront();
        flow.Controls.Add(lbl);
        flow.Controls.Add(btnStore);
        panel.Controls.Add(flow);
        panel.Resize += (_, _) =>
        {
            flow.Location = new Point(
                Math.Max(0, (panel.ClientSize.Width - flow.Width) / 2),
                Math.Max(0, (panel.ClientSize.Height - flow.Height) / 2));
        };
        return panel;
    }

    private void TryOpenStorefront()
    {
        for (Control? c = this; c is not null; c = c.Parent)
        {
            if (c is Pipe_Hub.UI.Forms.Main.MainForm main)
            {
                main.OpenStorefrontPage();
                return;
            }
        }
        Close();
    }

    private async Task OpenCheckoutAsync()
    {
        await this.RunSafeAsync(async () =>
        {
            _items = (await _cartService.GetAsync()).ToList();
            RebuildRows();
            UpdateSummary();

            if (_items.Count == 0)
            {
                MessageBox.Show("Giỏ hàng đang trống.", "Giỏ hàng", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var checkout = ActivatorUtilities.CreateInstance<CheckoutForm>(
                _serviceProvider, _items.ToList());
            if (checkout.ShowDialog(this) == DialogResult.OK)
            {
                await ReloadCartAsync();
                await LoadAllAsync();
            }
        });
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _cache?.Dispose();
        base.Dispose(disposing);
    }
}
