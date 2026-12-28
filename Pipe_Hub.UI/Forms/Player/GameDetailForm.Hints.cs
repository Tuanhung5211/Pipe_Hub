using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

public partial class GameDetailForm
{
    private readonly ProductHint _hint = new();
    private string _overallHint = "", _sampleHint = "";

    private void ConfigureHints()
    {
        Controls.Add(_hint);
        _hint.Bind(_reviewKey, () => _overallHint);
        _hint.Bind(_badgeSummary, () => _overallHint, _reviewKey);
        foreach (var label in new[] { _ratingSource, _badgeTotal, _ratingCount })
            _hint.Bind(label, () => _overallHint, _ratingSource);
        _hint.Bind(_previewInfo.WishButton, () => _previewInfo.WishButton.AccessibleName ?? "");
        _hint.Bind(_totalLabel, () => _overallHint);
        _hint.Bind(_sampleLabel, () => _sampleHint);
        _hint.Bind(_sampleKey, () => _sampleHint);
        _hint.Bind(_sampleValue, () => _sampleHint, _sampleKey);

        _hint.Bind(_lblDeveloper, () => $"Tìm trò chơi của nhà phát triển {_lblDeveloper.Text}");
        _hint.Bind(_lblPublisher, () => $"Tìm trò chơi do {_lblPublisher.Text} phát hành");
        _hint.Bind(_lblShortDesc, () => _lblShortDesc.AccessibleDescription ?? "");
        _hint.Bind(_lblBreadcrumb, () => _currentGame?.GenreNames.FirstOrDefault() is { } genre
            ? $"Duyệt trò chơi thuộc thể loại {StoreCategory.DisplayName(genre)}" : "Mở cửa hàng");
        _hint.Bind(_btnWishlist, () => _isWishlisted
            ? "Gỡ trò chơi khỏi danh sách yêu thích" : "Thêm trò chơi vào danh sách yêu thích để xem lại sau");
        _hint.Bind(_btnAiCheck, () => "So sánh cấu hình máy với yêu cầu của trò chơi");
        _hint.Bind(_btnTrailer, () => "Mở trailer trong cửa sổ riêng");
        _hint.Bind(_btnLibrary, () => "Xem thời gian chơi và thành tựu trong thư viện");
        _hint.Bind(_btnBuy, () => _currentGame is { } game && StoreCharts.IsFree(game, DateTime.UtcNow)
            ? "Nhận trò chơi miễn phí vào thư viện" : "Mua trực tiếp bằng số dư ví sau khi xác nhận");
        _hint.Bind(_btnAddCart, () => _inCart ? "Trò chơi đã có trong giỏ. Bấm để xem giỏ hàng."
            : "Thêm trò chơi vào giỏ để thanh toán sau");
        _hint.Bind(_wishlistLink, () => "Mở danh sách yêu thích");
        _hint.Bind(_cartLink, () => "Xem các trò chơi trong giỏ hàng");
        _hint.Bind(_btnPrevMedia, () => "Xem mục trước");
        _hint.Bind(_btnNextMedia, () => "Xem mục tiếp theo");
        _hint.Bind(_expandDescription, () => _expanded ? "Thu gọn phần giới thiệu" : "Đọc toàn bộ phần giới thiệu");

        _scroller.Scroll += (_, _) => _hint.Dismiss();
        _canvas.LocationChanged += (_, _) => _hint.Dismiss();
        SizeChanged += (_, _) => _hint.Dismiss();
        VisibleChanged += (_, _) => _hint.Dismiss();
    }

    private void SetRatingHints(int positive, int count, int? steamCount, double? steamRatio)
    {
        _sampleHint = count == 0 ? "Chưa có đánh giá trong Pipe Hub."
            : $"{positive:N0} trong {count:N0} đánh giá trên Pipe Hub là tích cực ({positive * 100 / count}%).";
        _overallHint = (steamCount, steamRatio) switch
        {
            (int n, double ratio) => $"{ratio * 100:0.#}% trong số {n:N0} đánh giá trên Steam là tích cực.",
            (int n, null) => $"Steam có {n:N0} đánh giá, chưa có tỷ lệ tích cực. {_sampleHint}",
            _ => _sampleHint
        };
        _badgeSummary.AccessibleDescription = _badgeTotal.AccessibleDescription = _overallHint;
        _sampleValue.AccessibleDescription = _sampleHint;
    }
}
