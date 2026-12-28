using System.Globalization;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.UI.Controls;

namespace Pipe_Hub.UI.Helpers;

/// <summary>Cùng nguồn và thứ tự cho bảng ở trang chủ và danh sách mở rộng.</summary>
internal static class StoreCharts
{
    internal static readonly (string Key, string Label)[] Tabs =
    [
        ("new", "Mới ra mắt phổ biến"),
        ("hot", "Bán chạy nhất"),
        ("sale", "Đang giảm giá"),
        ("free", "Miễn phí & Đang nổi")
    ];

    internal static DateTime? ReleaseDate(GameDto game) =>
        DateTime.TryParseExact(game.ReleaseDate?.Trim(),
            ["d MMM, yyyy", "MMM d, yyyy", "yyyy-MM-dd", "d/M/yyyy"],
            CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var date) ? date : null;

    internal static bool IsFree(GameDto game, DateTime now) =>
        game.Price == 0 || (game.SalePrice == 0 && StorePromotion.IsSaleActive(game, now));

    // Nhãn bổ sung dành cho bảng, không tạo thêm danh mục trong cửa hàng.
    private static readonly Dictionary<string, string> TagLabels = new(StringComparer.OrdinalIgnoreCase)
    {
        ["FPS"] = "Bắn súng góc nhìn thứ nhất (FPS)", ["Shooter"] = "Bắn súng",
        ["Competitive"] = "Thi đấu", ["Free to Play"] = "Chơi miễn phí", ["Tactical"] = "Chiến thuật",
        ["Psychological Horror"] = "Kinh dị tâm lý", ["Survival Horror"] = "Kinh dị sinh tồn",
        ["Open World Survival Craft"] = "Sinh tồn và chế tạo thế giới mở", ["Crafting"] = "Chế tạo",
        ["Pixel Graphics"] = "Đồ họa pixel", ["Great Soundtrack"] = "Nhạc nền hay",
        ["First-Person"] = "Góc nhìn thứ nhất", ["Difficult"] = "Độ khó cao", ["Zombies"] = "Xác sống",
        ["Early Access"] = "Truy cập sớm", ["Moddable"] = "Hỗ trợ mod", ["Physics"] = "Vật lý",
        ["Building"] = "Xây dựng", ["Farming Sim"] = "Mô phỏng nông trại", ["Life Sim"] = "Mô phỏng cuộc sống",
        ["Relaxing"] = "Thư giãn", ["Realistic"] = "Chân thực", ["Replay Value"] = "Giá trị chơi lại",
        ["Sci-fi"] = "Khoa học viễn tưởng", ["Cyberpunk"] = "Cyberpunk"
    };

    internal static string DisplayTag(string tag) =>
        TagLabels.TryGetValue(tag, out var translated) ? translated : StoreCategory.DisplayName(tag);

    internal static IEnumerable<GameDto> SelectGames(IEnumerable<GameDto> games, string key, DateTime now)
    {
        // ListGroup do cửa hàng cung cấp. Số đánh giá chỉ dùng để sắp xếp trong nhóm.
        var group = games.Where(g => string.Equals(g.ListGroup, key, StringComparison.OrdinalIgnoreCase));
        return key switch
        {
            "hot" => group.OrderByDescending(g => g.SteamReviewCount).ThenBy(g => g.Id),
            "new" => group.OrderByDescending(ReleaseDate).ThenByDescending(g => g.SteamReviewCount).ThenBy(g => g.Id),
            "free" => games.Where(g => IsFree(g, now)).OrderByDescending(g => g.SteamReviewCount).ThenBy(g => g.Id),
            "sale" => games.Where(g => StorePromotion.IsSaleActive(g, now))
                .OrderBy(g => g.SalePrice / g.Price).ThenByDescending(g => g.SteamReviewCount).ThenBy(g => g.Id),
            _ => games
        };
    }
}
