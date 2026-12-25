using Microsoft.Extensions.DependencyInjection;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

/// <summary>
/// Wishlist của tôi (T4): danh sách hàng GameRowControl kiểu Steam — mỗi hàng có
/// nút Xóa khỏi wishlist và dòng ngày thêm; bấm hàng mở chi tiết. Trống thì hiện
/// hướng dẫn + nút về cửa hàng. Dữ liệu qua IWishlistService/ICartService như cũ.
/// </summary>
public class WishlistForm : Form
{
    private readonly IWishlistService _wishlistService;
    private readonly IGameService _gameService;
    private readonly IReviewService _reviewService;
    private readonly IServiceProvider _serviceProvider;
    private readonly ImageCache _cache = new(ImageCacheCapacity);
    private const int ImageCacheCapacity = 200;

    private Panel _colPanel = null!;
    private DarkScrollPanel _listScroller = null!;
    private Panel _emptyPanel = null!;
    private StatusStrip _statusStrip = null!;
    private ToolStripStatusLabel _lblCount = null!;

    private List<WishlistItemDto> _items = new();
    private int? _selectedGameId;

    public WishlistForm(
        IWishlistService wishlistService,
        IGameService gameService,
        IReviewService reviewService,
        IServiceProvider serviceProvider)
    {
        _wishlistService = wishlistService;
        _gameService = gameService;
        _reviewService = reviewService;
        _serviceProvider = serviceProvider;
        InitializeComponents();
        Load += async (s, e) => await LoadAsync();
    }

    private void InitializeComponents()
    {
        Text = "Wishlist của tôi";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(1280, 760);
        MinimumSize = new Size(900, 520);
        Font = FrostyTheme.UiFont;
        AutoScaleMode = AutoScaleMode.Dpi;

        _colPanel = new Panel { Location = new Point(0, 0), Size = new Size(1200, ClientSize.Height), BackColor = FrostyTheme.Page };
        _colPanel.Paint += (s, e) => FrostyTheme.DrawVerticalGradient(e.Graphics, _colPanel.ClientRectangle,
            FrostyTheme.Panel, FrostyTheme.Page);
        _colPanel.Resize += (_, _) => CenterColumn();

        var header = new Panel { Dock = DockStyle.Top, Height = 46, Padding = new Padding(12, 8, 12, 8), BackColor = Color.Transparent };
        var lblTitle = new Label
        {
            Text = "Wishlist của tôi",
            Dock = DockStyle.Left,
            Width = 260,
            Font = new Font("Segoe UI", 13F, FontStyle.Bold),
            ForeColor = FrostyTheme.Text,
            BackColor = Color.Transparent
        };
        var btnRefresh = new FrostyButton { Text = "Làm mới", Dock = DockStyle.Right, Width = 110, Height = 30 };
        btnRefresh.Click += async (s, e) => await LoadAsync();
        header.Controls.Add(lblTitle);
        header.Controls.Add(btnRefresh);

        var body = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
        _listScroller = new DarkScrollPanel { Dock = DockStyle.Fill, Padding = new Padding(12, 8, 12, 8) };
        _listScroller.Resize += (_, _) => UpdateRowWidths();
        body.Controls.Add(_listScroller);

        _emptyPanel = BuildEmptyPanel();
        _emptyPanel.Visible = false;
        body.Controls.Add(_emptyPanel);

        // T9 Bước 8: Dock.Left + chiều cao cố định để hàng nút đáy không bị cắt mép dưới.
        var bottom = new FrostyPanel { Dock = DockStyle.Bottom, Height = 46, Padding = new Padding(8, 6, 8, 6) };
        var btnDetail = new FrostyButton(primary: true) { Text = "Chi tiết / Mua", Dock = DockStyle.Left, Width = 150, Height = 30 };
        btnDetail.Click += (s, e) => OpenDetail();
        var btnCart = new FrostyButton { Text = "Thêm vào giỏ hàng", Dock = DockStyle.Left, Width = 170, Height = 30, Margin = new Padding(8, 0, 0, 0) };
        btnCart.Click += async (s, e) => await AddSelectedToCartAsync();
        var btnRemove = new FrostyButton { Text = "Xóa khỏi wishlist", Dock = DockStyle.Left, Width = 170, Height = 30, Margin = new Padding(8, 0, 0, 0) };
        btnRemove.Click += async (s, e) => await RemoveSelectedAsync();
        // Dock.Left xếp ngược thứ tự thêm: thêm từ phải sang trái.
        bottom.Controls.Add(btnRemove);
        bottom.Controls.Add(btnCart);
        bottom.Controls.Add(btnDetail);

        // T14 mục 1: chỉ giữ StatusStrip của MainForm.
        _statusStrip = new StatusStrip { Dock = DockStyle.Bottom, Visible = false };
        _lblCount = new ToolStripStatusLabel { Text = "0 game", Spring = true, TextAlign = ContentAlignment.MiddleLeft };
        _statusStrip.Items.Add(_lblCount);

        // T9b Bước 1: Fill (body) thêm sau cùng trong _colPanel để hàng nút đáy (bottom) không bị dồn xuống.
        _colPanel.Controls.Add(bottom);
        _colPanel.Controls.Add(body);
        _colPanel.Controls.Add(header);

        // T9b Bước 1: _colPanel (Dock=Fill) thêm sau cùng để hàng nút đáy không bị dồn xuống mép dưới.
        Controls.Add(_colPanel);
        Controls.Add(_statusStrip);
        _colPanel.BringToFront();
        CenterColumn();
        Resize += (_, _) => CenterColumn();

        FrostyTheme.ApplyAll(this);
        this.RegisterShortcut(Keys.F5, async () => await LoadAsync());
    }

    private Panel BuildEmptyPanel()
    {
        var panel = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
        var flow = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            BackColor = Color.Transparent
        };
        var lbl = new Label
        {
            Text = "Wishlist của bạn đang trống.\nHãy khám phá cửa hàng và lưu lại những game yêu thích.",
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

    private bool TryOpenStorefront()
    {
        for (Control? c = this; c is not null; c = c.Parent)
        {
            if (c is Pipe_Hub.UI.Forms.Main.MainForm main)
            {
                main.OpenStorefrontPage();
                return true;
            }
        }
        using var storefront = ActivatorUtilities.CreateInstance<StorefrontForm>(_serviceProvider);
        storefront.ShowDialog(this);
        return true;
    }

    private void CenterColumn()
    {
        if (_colPanel is null) return;
        var w = FrostyTheme.ContentColumnWidth(Math.Max(280, ClientSize.Width));
        _colPanel.Width = w;
        _colPanel.Left = Math.Max(0, (ClientSize.Width - w) / 2);
        _colPanel.Height = ClientRectangle.Height;
    }

    private async Task LoadAsync()
    {
        await this.RunSafeAsync(async () =>
        {
            _items = (await _wishlistService.GetMyWishlistAsync()).ToList();
            if (IsDisposed) return;
            RenderRows();
            _lblCount.Text = $"{_items.Count} game trong wishlist";
        });
    }

    private void RenderRows()
    {
        var oldRows = _listScroller.Content.Controls.OfType<GameRowControl>().ToList();
        foreach (var row in oldRows)
        {
            _listScroller.Content.Controls.Remove(row);
            row.Dispose();
        }

        var showEmpty = _items.Count == 0;
        _emptyPanel.Visible = showEmpty;
        _listScroller.Visible = !showEmpty;
        if (showEmpty) return;

        var rowWidth = Math.Max(320, _listScroller.ClientSize.Width - 24);
        var created = new List<GameRowControl>();

        for (var i = 0; i < _items.Count; i++)
        {
            var item = _items[i];
            var row = new GameRowControl
            {
                Location = new Point(12, i * (FrostyTheme.SearchRowHeight + 8)),
                Width = rowWidth,
                ShowDeleteButton = true
            };
            row.Bind(new GameRowData
            {
                Id = item.GameId,
                Title = item.GameTitle,
                GenresText = FrostyTheme.DisplayPublisher(item.PublisherName, null),
                DateText = $"Thêm: {item.AddedAt:dd/MM/yyyy}",
                CoverImagePath = item.CoverImagePath,
                Price = item.Price,
                SalePrice = item.SalePrice.HasValue && item.SalePrice.Value < item.Price ? item.SalePrice : null,
                SteamReviewCount = 0,
            }, _cache);
            row.GameClicked += id =>
            {
                _selectedGameId = id;
                OpenDetailById(id);
            };
            row.DeleteClicked += async id => await RemoveByIdAsync(id);
            _listScroller.Content.Controls.Add(row);
            created.Add(row);
        }

        _ = LoadReviewCountsAsync(created);
    }

    private async Task LoadReviewCountsAsync(List<GameRowControl> rows)
    {
        foreach (var row in rows)
        {
            if (IsDisposed || row.IsDisposed || row.Data is null) continue;
            try
            {
                var reviews = await _reviewService.GetByGameAsync(row.Data.Id);
                if (IsDisposed || row.IsDisposed) continue;
                row.SetReviewCounts(reviews.Count(r => r.IsRecommended == true), reviews.Count);
            }
            catch
            {
                // Badge giữ nguyên "Chưa đủ đánh giá" khi không tải được số review.
            }
        }
    }

    private void UpdateRowWidths()
    {
        var w = Math.Max(320, _listScroller.ClientSize.Width - 24);
        foreach (var row in _listScroller.Content.Controls.OfType<GameRowControl>())
            row.Width = w;
    }

    private WishlistItemDto? GetSelectedItem() =>
        _selectedGameId.HasValue ? _items.FirstOrDefault(i => i.GameId == _selectedGameId.Value) : null;

    private bool TryOpenDetailPage(int gameId)
    {
        for (Control? c = this; c is not null; c = c.Parent)
        {
            if (c is Pipe_Hub.UI.Forms.Main.MainForm main)
            {
                main.OpenGameDetailPage(gameId);
                return true;
            }
        }
        return false;
    }

    private void OpenDetailById(int gameId)
    {
        if (!TryOpenDetailPage(gameId))
        {
            using var detail = ActivatorUtilities.CreateInstance<GameDetailForm>(_serviceProvider, gameId);
            detail.ShowDialog(this);
        }
    }

    private void OpenDetail()
    {
        var selected = GetSelectedItem();
        if (selected is null)
        {
            MessageBox.Show("Vui lòng chọn 1 game.", "Wishlist", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        OpenDetailById(selected.GameId);
        _ = LoadAsync();
    }

    private async Task AddSelectedToCartAsync()
    {
        var selected = GetSelectedItem();
        if (selected is null)
        {
            MessageBox.Show("Vui lòng chọn 1 game.", "Wishlist", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        await this.RunSafeAsync(async () =>
        {
            var game = await _gameService.GetByIdAsync(selected.GameId);
            var cart = ActivatorUtilities.CreateInstance<CartForm>(_serviceProvider);
            await cart.AddGameAsync(game);
            cart.ShowDialog(this);
            cart.Dispose();
        });
    }

    private async Task RemoveByIdAsync(int gameId)
    {
        await this.RunSafeAsync(async () =>
        {
            var result = await _wishlistService.RemoveAsync(gameId);
            if (!result.IsSuccess)
            {
                MessageBox.Show(result.ErrorMessage ?? "Không xóa được game khỏi wishlist.",
                    "Wishlist", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (_selectedGameId == gameId) _selectedGameId = null;
            await LoadAsync();
        });
    }

    private async Task RemoveSelectedAsync()
    {
        var selected = GetSelectedItem();
        if (selected is null) return;
        await RemoveByIdAsync(selected.GameId);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _cache?.Dispose();
        base.Dispose(disposing);
    }
}
