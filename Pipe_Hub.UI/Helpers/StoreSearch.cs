using System.Globalization;
using System.Text;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.UI.Controls;

namespace Pipe_Hub.UI.Helpers;

internal sealed record SearchView(string Keyword, string? Genre = null, string? Language = null,
    int Price = 0, bool SaleOnly = false, bool HideFree = false, int Sort = 0,
    int Page = 1, bool Table = false, int Scroll = 0, int SelectedId = 0)
{
    internal SellerFilters? Sellers { get; init; }
}

/// <summary>Lập chỉ mục một lần từ danh sách game mà tài khoản được phép xem.</summary>
internal sealed class StoreSearch
{
    private sealed record Entry(GameDto Game, string Title, string Compact, string Initials, string Text);
    private readonly List<Entry> _items;

    internal StoreSearch(IEnumerable<GameDto> games) => _items = games.Select(Index).ToList();

    internal static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var result = new StringBuilder();
        foreach (var c in value.ToLowerInvariant().Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsLetterOrDigit(c)) result.Append(c == 'đ' ? 'd' : c);
            else if (result.Length > 0 && result[^1] != ' ') result.Append(' ');
        }
        return result.ToString().TrimEnd();
    }

    private static Entry Index(GameDto game)
    {
        var details = SteamGameDetails.For(game);
        var tags = game.GenreNames.Concat(SteamGameDetails.TagsFor(game))
            .Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim().TrimStart('#'))
            .SelectMany(t => new[] { t, StoreCharts.DisplayTag(t) });
        string title = Normalize(game.Title);
        string initials = string.Concat(title.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(word => word.All(char.IsDigit) ? word : word[..1]));
        string text = Normalize($"{game.Title} {game.FrostyKey} {game.PublisherName} {details?.Publisher} {details?.Developer} {string.Join(' ', tags)}");
        return new Entry(game, title, title.Replace(" ", ""), initials, text);
    }

    internal static decimal Price(GameDto game, DateTime now) =>
        StorePromotion.IsSaleActive(game, now) ? game.SalePrice!.Value : game.Price;

    internal List<GameDto> Find(SearchView view)
    {
        string term = Normalize(view.Keyword);
        if (term.Length == 0 && !string.IsNullOrWhiteSpace(view.Keyword)) return [];
        string compact = term.Replace(" ", "");
        var tokens = term.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var now = DateTime.UtcNow;
        int Score(Entry item)
        {
            if (term.Length == 0) return 0;
            if (item.Title == term || item.Compact == compact) return 6;
            if (item.Title.StartsWith(term, StringComparison.Ordinal)) return 5;
            if (compact.Length >= 2 && item.Initials == compact) return 4;
            if (item.Compact.Contains(compact, StringComparison.Ordinal)) return 3;
            if (tokens.All(t => item.Title.Contains(t, StringComparison.Ordinal))) return 2;
            return tokens.All(t => item.Text.Contains(t, StringComparison.Ordinal)) ? 1 : -1;
        }

        var matches = _items.Where(item =>
        {
            var game = item.Game;
            if (view.Genre != null && !game.GenreNames.Contains(view.Genre, StringComparer.OrdinalIgnoreCase)) return false;
            if (view.Language != null && !game.LanguageNames.Contains(view.Language, StringComparer.OrdinalIgnoreCase)) return false;
            if (view.SaleOnly && !StorePromotion.IsSaleActive(game, now)) return false;
            decimal price = Price(game, now);
            if (view.HideFree && price == 0) return false;
            return view.Price switch
            {
                1 => price < 200_000m,
                2 => price is >= 200_000m and <= 500_000m,
                3 => price > 500_000m,
                4 => price == 0,
                5 => price < 100_000m,
                6 => price <= 500_000m,
                7 => price <= 1_000_000m,
                _ => true
            };
        }).Select(item => (item.Game, Score: Score(item))).Where(x => x.Score >= 0);
        var sorted = view.Sort switch
        {
            1 => matches.OrderBy(x => x.Game.Title, StringComparer.OrdinalIgnoreCase),
            2 => matches.OrderBy(x => Price(x.Game, now)),
            3 => matches.OrderByDescending(x => Price(x.Game, now)),
            4 => matches.OrderByDescending(x => x.Game.SteamReviewCount),
            5 => matches.OrderByDescending(x => StoreCharts.ReleaseDate(x.Game)),
            6 => matches.OrderByDescending(x => x.Game.Price > 0 ? 1 - Price(x.Game, now) / x.Game.Price : 0),
            _ => matches.OrderByDescending(x => x.Score).ThenByDescending(x => x.Game.SteamReviewCount)
        };
        return sorted.ThenBy(x => x.Game.Title, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Game.Id)
            .Select(x => x.Game).ToList();
    }
}
