using Pipe_Hub.BLL.DTOs;

namespace Pipe_Hub.UI.Helpers;

internal sealed record SellerFilters(bool ChartOnly)
{
    internal bool HideOwned { get; init; }
    internal bool HideWishlist { get; init; }
    internal string[] Include { get; init; } = [];
    internal string[] Exclude { get; init; } = [];
    internal string TagQuery { get; init; } = "";
    internal string? Platform { get; init; }
    internal string? Players { get; init; }
}

internal sealed class SellerCatalog
{
    private readonly Dictionary<int, HashSet<string>> _tags = [];
    private readonly HashSet<int> _owned, _wishlist;
    internal IReadOnlyList<(string Tag, int Count)> Popular { get; }
    internal bool Owned(int id) => _owned.Contains(id);
    internal bool Wishlisted(int id) => _wishlist.Contains(id);

    internal SellerCatalog(IEnumerable<GameDto> games, IEnumerable<int> owned, IEnumerable<int> wishlist)
    {
        _owned = owned.ToHashSet();
        _wishlist = wishlist.ToHashSet();
        foreach (var game in games)
        {
            // Các bản dữ liệu Steam có cả "Multi-player" và "Multiplayer".
            _tags[game.Id] = SteamGameDetails.TagsFor(game).Concat(game.GenreNames)
                .Select(t => t.ToLowerInvariant() switch
                {
                    "single-player" => "Singleplayer", "multi-player" => "Multiplayer", _ => t
                }).ToHashSet(StringComparer.OrdinalIgnoreCase);
        }
        Popular = _tags.Values.SelectMany(t => t).GroupBy(t => t, StringComparer.OrdinalIgnoreCase)
            .Select(group => (Tag: group.Key, Count: group.Count()))
            .OrderByDescending(x => x.Count).ThenBy(x => x.Tag).ToArray();
    }

    internal List<GameDto> Filter(IEnumerable<GameDto> games, SellerFilters options)
    {
        return games.Where(game =>
        {
            if (options.ChartOnly && !string.Equals(game.ListGroup, "hot", StringComparison.OrdinalIgnoreCase)) return false;
            if (options.HideOwned && Owned(game.Id) || options.HideWishlist && Wishlisted(game.Id)) return false;
            if (options.Platform is { } os && !(game.Platform ?? "").Split('/', StringSplitOptions.TrimEntries)
                .Contains(os, StringComparer.OrdinalIgnoreCase)) return false;
            var tags = _tags[game.Id];
            return (options.Players == null || tags.Contains(options.Players))
                && tags.IsSupersetOf(options.Include) && !tags.Overlaps(options.Exclude);
        }).ToList();
    }
}
