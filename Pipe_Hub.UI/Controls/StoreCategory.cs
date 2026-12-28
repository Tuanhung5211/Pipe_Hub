using System.Text.Json;
using Pipe_Hub.BLL.DTOs;

namespace Pipe_Hub.UI.Controls;

internal sealed record StoreCategory(string Name, IReadOnlyList<GameDto> Games)
{
    // Các chủ đề như thế giới mở chỉ có trong nhãn Steam. Giữ cả thể loại do nhà phát hành nhập.
    private static readonly Dictionary<string, string> Labels = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Open World"] = "Thế giới mở", ["Sports"] = "Thể thao", ["Strategy"] = "Chiến thuật",
        ["Sci-fi"] = "Khoa học viễn tưởng & Cyberpunk", ["Cyberpunk"] = "Khoa học viễn tưởng & Cyberpunk",
        ["Action"] = "Hành động", ["Adventure"] = "Phiêu lưu", ["RPG"] = "Nhập vai",
        ["Simulation"] = "Mô phỏng", ["Horror"] = "Kinh dị", ["Puzzle"] = "Giải đố",
        ["Survival"] = "Sinh tồn", ["Racing"] = "Đua xe", ["Co-op"] = "Chơi phối hợp",
        ["Online Co-Op"] = "Chơi phối hợp", ["FPS"] = "Bắn súng góc nhìn thứ nhất",
        ["Indie"] = "Indie", ["Sandbox"] = "Sandbox", ["Story Rich"] = "Cốt truyện sâu sắc",
        ["Casual"] = "Giải trí nhẹ nhàng", ["Multiplayer"] = "Nhiều người chơi",
        ["Multi-player"] = "Nhiều người chơi", ["Singleplayer"] = "Chơi đơn", ["Single-player"] = "Chơi đơn"
    };

    internal static string DisplayName(string tag) => Labels.GetValueOrDefault(tag, tag);

    internal static List<StoreCategory> Build(IEnumerable<GameDto> games)
    {
        var groups = new Dictionary<string, List<GameDto>>(StringComparer.OrdinalIgnoreCase);
        foreach (var game in games.OrderByDescending(g => g.SteamReviewCount).DistinctBy(g => g.Id))
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var genre in game.GenreNames.Where(x => !string.IsNullOrWhiteSpace(x)))
                names.Add(DisplayName(genre.Trim()));

            string[]? tags = null;
            if (!string.IsNullOrWhiteSpace(game.CapsuleTagsJson))
            {
                try { tags = JsonSerializer.Deserialize<string[]>(game.CapsuleTagsJson); }
                catch (JsonException) { /* Vẫn dùng được thể loại và nhãn trong cơ sở dữ liệu. */ }
            }
            foreach (var tag in game.TagNames.Concat(tags ?? []))
                if (!string.IsNullOrWhiteSpace(tag) && Labels.TryGetValue(tag.Trim().TrimStart('#'), out var name))
                    names.Add(name);
            foreach (var name in names)
            {
                if (!groups.TryGetValue(name, out var list)) groups[name] = list = [];
                list.Add(game);
            }
        }

        return Labels.Values.Concat(groups.Keys.OrderBy(x => x)).Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(groups.ContainsKey).Select(name => new StoreCategory(name, groups[name])).ToList();
    }
}
