using Microsoft.Extensions.DependencyInjection;
using Pipe_Hub.UI.Forms.Player;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Main;

// Lịch sử chỉ lưu vị trí và bộ lọc. Mỗi lần mở trang đều nạp lại dữ liệu theo tài khoản hiện tại.
internal sealed record PageRequest(Type Page, int GameId = 0, SearchView? Search = null,
    CategoryView? Category = null, string? Keyword = null, string? Genre = null, string? Mode = null,
    int Scroll = 0, HomeView? Home = null, LibraryView? Library = null, ExploreView? Explore = null,
    bool AboutExpanded = false, int OrderId = 0, WishlistView? Wishlist = null);

internal sealed class PageHistory
{
    private const int MaxPages = 32;
    private readonly List<PageRequest> _entries = [];
    private int _index = -1;

    internal PageRequest? At(int offset) =>
        _index + offset >= 0 && _index + offset < _entries.Count ? _entries[_index + offset] : null;

    internal void Commit(PageRequest? leaving, PageRequest next, int step)
    {
        if (_index >= 0 && leaving != null) _entries[_index] = leaving;
        if (step != 0)
        {
            _index += step;
            return;
        }
        _entries.RemoveRange(_index + 1, _entries.Count - _index - 1);
        _entries.Add(next);
        if (_entries.Count > MaxPages) _entries.RemoveAt(0);
        _index = _entries.Count - 1;
    }
}

/// <summary>Vùng làm việc WinForms dùng chung thanh điều hướng, quản lý vòng đời nội dung và scope của từng trang.</summary>
internal sealed class DesktopWorkspace : UserControl
{
    private readonly IServiceProvider _services;
    private readonly PageHistory _history = new();
    internal LibrarySession Session { get; } = new();
    private readonly Panel _content = new() { Dock = DockStyle.Fill, BackColor = FrostyTheme.Panel };
    private readonly MainForm _owner;
    private Form? _active;
    private IServiceScope? _scope;
    private bool _changing;

    internal Type? ActivePage => _active?.GetType();
    internal bool CanBack => _history.At(-1) != null;
    internal bool CanForward => _history.At(1) != null;
    internal event Action? PageChanged;

    internal DesktopWorkspace(MainForm owner, IServiceProvider services, Panel navigation)
    {
        _owner = owner;
        _services = services;
        AutoScaleMode = AutoScaleMode.None;
        Dock = DockStyle.Fill;
        TabStop = false;
        BackColor = FrostyTheme.Panel;
        Controls.AddRange([_content, navigation]);
    }

    internal void Back() => NavigateHistory(-1);
    internal void Forward() => NavigateHistory(1);
    private void NavigateHistory(int step)
    {
        if (_history.At(step) is { } next) Open(next, step);
    }

    private PageRequest? CurrentRequest()
    {
        if (_history.At(0) is not { } page) return null;
        return _active switch
        {
            StorefrontForm home => page with { Home = home.CaptureView() },
            SearchForm search => page with { Search = search.CaptureView() },
            ExploreForm explore => page with { Explore = explore.CaptureView() },
            StoreCategoryForm category => page with { Category = category.CaptureView() },
            GameDetailForm detail => page with { Scroll = detail.ScrollOffset, AboutExpanded = detail.AboutExpanded },
            WishlistForm wishlist => page with { Wishlist = wishlist.CaptureView() },
            LibraryForm library => page with { Library = library.CaptureView() },
            _ => page
        };
    }

    internal void Open(PageRequest next, int step = 0)
    {
        if (_changing || IsDisposed || Disposing || Session.Saving) return;
        _changing = true;
        try
        {
            var leaving = CurrentRequest();
            var previous = step == 0 ? leaving : _history.At(step - 1);
            var scope = _services.CreateScope();
            Form? page = null;
            try
            {
                page = CreatePage(scope.ServiceProvider, next, previous);
                page.TopLevel = false;
                page.FormBorderStyle = FormBorderStyle.None;
                page.WindowState = FormWindowState.Normal;
                page.Dock = DockStyle.Fill;
                FrostyTheme.ApplyAll(page);
                _content.Controls.Add(page);
                page.BringToFront();
                page.Show();
            }
            catch
            {
                page?.Dispose();
                scope.Dispose();
                throw;
            }

            var old = _active;
            var oldScope = _scope;
            _active = page;
            _scope = scope;
            _history.Commit(leaving, next, step);
            Release(old, oldScope);
            PageChanged?.Invoke();
        }
        finally { _changing = false; }
    }

    private Form CreatePage(IServiceProvider services, PageRequest next, PageRequest? previous)
    {
        if (next.Page == typeof(DownloadsForm))
            return new DownloadsForm(Session.Downloads, _owner, services.GetRequiredService<Pipe_Hub.BLL.Interfaces.IGamePackageService>(),
                services.GetRequiredService<Pipe_Hub.BLL.Interfaces.ILibraryService>());
        if (next.Page == typeof(GameDetailForm))
        {
            var detail = ActivatorUtilities.CreateInstance<GameDetailForm>(services, next.GameId);
            detail.RestoreScroll(next.Scroll, next.AboutExpanded);
            if (previous?.Page == typeof(SearchForm))
                detail.SetSearchReturn(Back, previous.Search?.Sellers != null);
            else if (previous?.Category is { } category)
                detail.SetCategoryReturn(category.Name, Back);
            else if (next.Search is { } suggestion)
                detail.SetSearchReturn(() => _owner.OpenSearchPage(suggestion));
            else if (previous != null)
                detail.SetReturn(previous.Page == typeof(LibraryForm) ? "Thư viện" :
                    previous.Page == typeof(ExploreForm) ? "Khám phá" :
                    previous.Page == typeof(WishlistForm) ? "Yêu thích" :
                    previous.Page == typeof(CartForm) ? "Giỏ hàng" :
                    previous.Page == typeof(StorefrontForm) ? "Cửa hàng" : "trang trước", Back);
            return detail;
        }
        if (next.Search is { } view)
        {
            var search = view.Sellers == null ? services.GetRequiredService<SearchForm>()
                : ActivatorUtilities.CreateInstance<SearchForm>(services, true);
            search.Restore(view);
            return search;
        }
        if (next.Category != null)
            return new StoreCategoryForm(_owner, services.GetRequiredService<Pipe_Hub.BLL.Interfaces.IGameService>(), next.Category);
        if (next.Page == typeof(ExploreForm))
        {
            var create = ActivatorUtilities.CreateFactory(typeof(ExploreForm),
                [typeof(string), typeof(string), typeof(string)]);
            var explore = (ExploreForm)create(services, [next.Keyword, next.Genre, next.Mode]);
            if (next.Explore != null) explore.Restore(next.Explore);
            return explore;
        }
        if (next.Page == typeof(InfoForm)) return new InfoForm();
        var page = (Form)services.GetRequiredService(next.Page);
        if (page is Publisher.BuildForm builds) builds.InitialGameId = next.GameId;
        if (page is Publisher.GameManagementForm games) games.InitialGameId = next.GameId;
        if (page is OrderHistoryForm orders) orders.InitialOrderId = next.OrderId;
        if (page is WishlistForm wishlist && next.Wishlist != null) wishlist.Restore(next.Wishlist);
        if (page is StorefrontForm home && next.Home != null) home.Restore(next.Home);
        if (page is LibraryForm library)
            library.Restore(Session, next.Library ?? new LibraryView(SelectedId: next.GameId));
        return page;
    }

    private static void Release(Form? page, IServiceScope? scope)
    {
        try
        {
            if (page is { IsDisposed: false }) page.Close();
        }
        finally
        {
            if (page is { IsDisposed: false }) page.Dispose();
            scope?.Dispose();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Session.Downloads.Dispose();
            var page = _active;
            var scope = _scope;
            _active = null;
            _scope = null;
            Release(page, scope);
        }
        base.Dispose(disposing);
    }
}
