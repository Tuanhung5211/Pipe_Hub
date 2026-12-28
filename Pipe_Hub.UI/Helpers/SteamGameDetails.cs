using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Pipe_Hub.BLL.DTOs;

namespace Pipe_Hub.UI.Helpers;

// Chỉ bổ sung nội dung cho game có khóa trùng trong bộ dữ liệu đi kèm ứng dụng.
// Giá, trạng thái hiển thị, quyền sở hữu và đánh giá luôn lấy từ dịch vụ.
internal sealed record SteamGameDetails(string Key, string? About, string? Developer, string? Publisher,
    string[]? Tags, string? ShortDescription, string? Platform, string? ReleaseDate)
{
    private static readonly Lazy<Dictionary<string, SteamGameDetails>> Catalog = new(Load);

    private static Dictionary<string, SteamGameDetails> Load()
    {
        var result = new Dictionary<string, SteamGameDetails>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var path = Path.Combine(Path.GetDirectoryName(typeof(SteamGameDetails).Assembly.Location)
                ?? AppContext.BaseDirectory, "SeedData", "steam-samples.json");
            if (!File.Exists(path)) return result;
            using var stream = File.OpenRead(path);
            var entries = JsonSerializer.Deserialize<List<SteamGameDetails>>(stream, JsonSerializerOptions.Web);
            foreach (var item in entries ?? [])
                if (!string.IsNullOrWhiteSpace(item?.Key)) result.TryAdd(item.Key, item);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            Serilog.Log.Warning(ex, "Không đọc được dữ liệu giới thiệu Steam");
        }
        return result;
    }

    internal static SteamGameDetails? For(GameDto game) =>
        game.FrostyKey is { Length: > 0 } key ? Catalog.Value.GetValueOrDefault(key) : null;

    internal static string Description(GameDto game)
    {
        var html = For(game)?.About;
        if (!string.IsNullOrWhiteSpace(html))
        {
            var text = Regex.Replace(html, @"<br\b[^>]*>|</(?:p|h[1-6]|li|div)>", "\n", RegexOptions.IgnoreCase);
            text = Regex.Replace(text, @"<li\b[^>]*>", "• ", RegexOptions.IgnoreCase);
            text = WebUtility.HtmlDecode(Regex.Replace(text, "<[^>]+>", "")).Replace("\r", "").Replace('\u00a0', ' ');
            text = Regex.Replace(text.Trim(), @"\n(?:[ \t]*\n)+", "\n\n");
            if (text.Length > 0) return text;
        }
        return game.Description ?? For(game)?.ShortDescription ?? "";
    }

    internal static string[] TagsFor(GameDto game)
    {
        string[]? capsule = null;
        if (!string.IsNullOrWhiteSpace(game.CapsuleTagsJson))
        {
            try { capsule = JsonSerializer.Deserialize<string[]>(game.CapsuleTagsJson); }
            catch (JsonException) { }
        }
        return (capsule ?? []).Concat(game.TagNames).Concat(For(game)?.Tags ?? [])
            .Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim().TrimStart('#'))
            .Where(t => t.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    internal static List<GameDto> Related(GameDto current, IEnumerable<GameDto> visible)
    {
        var comparer = StringComparer.OrdinalIgnoreCase;
        var tags = TagsFor(current).Take(12).ToHashSet(comparer);
        var genres = current.GenreNames.ToHashSet(comparer);
        return visible.Where(g => !g.IsDeleted && g.Id != current.Id &&
                (string.IsNullOrEmpty(current.FrostyKey) || !comparer.Equals(g.FrostyKey, current.FrostyKey)))
            .DistinctBy(g => g.Id)
            .Select(g => (Game: g, Score: TagsFor(g).Take(12).Count(tags.Contains) * 2 + g.GenreNames.Count(genres.Contains)))
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score).ThenByDescending(x => x.Game.SteamReviewCount)
            .ThenBy(x => x.Game.Id).Take(12).Select(x => x.Game).ToList();
    }
}
