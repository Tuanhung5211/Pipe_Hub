using Pipe_Hub.UI.Forms.Player;
using Pipe_Hub.UI.Forms.Publisher;
using Pipe_Hub.UI.Forms.Shared;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Main;

public partial class MainForm
{
    internal void OpenLibraryPage(int gameId) => _workspace.Open(new PageRequest(typeof(LibraryForm), gameId));

    internal void OpenAchievementsPage() => OpenMdiChild<PlayerAchievementForm>();
    internal void OpenSpecsPage() => OpenMdiChild<AiSpecsForm>();
    internal void OpenOrderHistoryPage() => OpenMdiChild<OrderHistoryForm>();

    internal void OpenBuildPage(int gameId)
    {
        if (_currentUser.HasPublisherAccess) _workspace.Open(new PageRequest(typeof(BuildForm), GameId: gameId));
    }

    internal void OpenNotificationTarget(string? entity, int id)
    {
        if (entity == "Order" && _currentUser.HasPlayerAccess)
            _workspace.Open(new PageRequest(typeof(OrderHistoryForm), OrderId: id));
        else if (entity == "GameBuild" && _currentUser.HasPublisherAccess) OpenBuildPage(id);
        else if (entity == "Game" && _currentUser.HasPlayerAccess)
            OpenGameDetailPage(id);
        else if (entity == "Game" && _currentUser.HasPublisherAccess)
            _workspace.Open(new PageRequest(typeof(GameManagementForm), GameId: id));
    }

    internal void OpenRoleHome()
    {
        // Tài khoản nâng cấp vẫn mặc định về Cửa hàng như Player; Publisher thuần về Gian hàng quản lý.
        if (_currentUser.IsAdmin) OpenMdiChild<ReportForm>();
        else if (_currentUser.IsPlayer || _currentUser.CanPublish) OpenStorefrontPage();
        else if (_currentUser.HasPublisherAccess) OpenMdiChild<GameManagementForm>();
        else OpenStorefrontPage();
    }

    private void OpenMdiChild<TForm>() where TForm : Form
    {
        if (_workspace.ActivePage != typeof(TForm))
            _workspace.Open(new PageRequest(typeof(TForm)));
    }

    public void OpenGameDetailPage(int gameId) => _workspace.Open(new PageRequest(typeof(GameDetailForm), gameId));

    internal void OpenCategoryPage(CategoryView view) =>
        _workspace.Open(new PageRequest(typeof(StoreCategoryForm), Category: view));

    internal void OpenSuggestion(int gameId, SearchView search) =>
        _workspace.Open(new PageRequest(typeof(GameDetailForm), gameId, Search: search));

    public void OpenSearchPage(string keyword) => OpenSearchPage(new SearchView(keyword));

    internal void OpenSearchPage(SearchView view) =>
        _workspace.Open(new PageRequest(typeof(SearchForm), Search: view));

    /// <summary>Mở trang Ví dạng trang lớn — dùng từ khung Tổng ước tính khi thiếu số dư (T7 Bước 1).</summary>
    public void OpenWalletPage()
    {
        OpenMdiChild<WalletForm>();
    }

    /// <summary>Mở trang Giỏ hàng dạng trang lớn (không qua MenuStrip — dùng cho chụp ngầm).</summary>
    public void OpenCartPage()
    {
        OpenMdiChild<CartForm>();
    }

    /// <summary>Mở trang Hồ sơ dạng trang lớn (không qua MenuStrip — dùng cho chụp ngầm).</summary>
    public void OpenProfilePage()
    {
        OpenMdiChild<ProfileForm>();
    }

    /// <summary>Mở Trang chủ cửa hàng dạng trang lớn — dùng từ trạng thái trống của Wishlist/Giỏ hàng.</summary>
    public void OpenStorefrontPage()
    {
        OpenMdiChild<StorefrontForm>();
    }

    /// <summary>Mở trang Khám phá (bộ lọc + lưới thẻ) dạng trang lớn — từ ô tìm/thể loại/ưu đãi ở Trang chủ.</summary>
    public void OpenExplorePage(string? keyword, string? genre, string? mode)
    {
        if (mode is "bestselling" or "hot" or "paid-hot")
        {
            OpenSearchPage(new SearchView(keyword ?? "", genre, HideFree: mode == "paid-hot")
            {
                Sellers = new SellerFilters(mode != "bestselling")
            });
            return;
        }
        _workspace.Open(new PageRequest(typeof(ExploreForm), Keyword: keyword, Genre: genre, Mode: mode));
    }

    /// <summary>Mở trang Yêu thích dạng trang lớn — dùng từ nút Yêu thích (n) trên thanh phụ Trang chủ.</summary>
    public void OpenWishlistPage()
    {
        OpenMdiChild<WishlistForm>();
    }

    /// <summary>Mở trang Thông tin dạng trang lớn.</summary>
    public void OpenInfoPage() => OpenMdiChild<InfoForm>();

    /// <summary>Mở Trợ lý ảo (ChatForm) dạng trang lớn — dùng từ nút Pipe AI nổi (Đợt C).</summary>
    public void OpenChatPage()
    {
        OpenMdiChild<ChatForm>();
    }

    /// <summary>Mở Trung tâm Hỗ trợ dạng trang lớn — dùng từ form Thông tin.</summary>
    public void OpenSupportPage()
    {
        OpenMdiChild<SupportForm>();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (_currentUser.HasPlayerAccess && _workspace != null)
        {
            if (keyData == (Keys.Alt | Keys.Left)) { _workspace.Back(); return true; }
            if (keyData == (Keys.Alt | Keys.Right)) { _workspace.Forward(); return true; }
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
