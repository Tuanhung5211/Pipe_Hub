using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.BLL.Security;
using Pipe_Hub.DAL.Data;
using Pipe_Hub.DAL.Entities;
using Pipe_Hub.DAL.Enums;

namespace Pipe_Hub.BLL.Services;

/// <summary>
/// Tìm kiếm game kiểu Steam: chuẩn hóa bỏ dấu tiếng Việt, lọc giá/danh mục,
/// sắp xếp theo độ phù hợp, giá, lượt đánh giá hoặc tên.
/// </summary>
public class SearchService : ISearchService
{
    private const int PopularTake = 12;

    private readonly IDbContextFactory<PipeHubDbContext> _contextFactory;
    private readonly CurrentUserContext _currentUser;

    public SearchService(IDbContextFactory<PipeHubDbContext> contextFactory, CurrentUserContext currentUser)
    {
        _contextFactory = contextFactory;
        _currentUser = currentUser;
    }

    public async Task<IReadOnlyList<GameSearchDto>> SearchAsync(
        string term,
        string? category = null,
        string? sort = null,
        decimal? minPrice = null,
        decimal? maxPrice = null)
    {
        await using var context = await _contextFactory.CreateDbContextAsync();
        var games = await LoadVisibleGames(context);

        var normalizedTerm = Normalize(term);
        var tokens = normalizedTerm
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var normalizedCategory = Normalize(category);
        var matches = games
            .Where(g => tokens.Length == 0 || tokens.All(token => SearchText(g).Contains(token, StringComparison.Ordinal)))
            // FINAL mục B: bộ lọc thể loại chỉ khớp trên GenreNames (quan hệ N-N đã chuẩn hóa).
            .Where(g => normalizedCategory.Length == 0
                        || g.Genres.Any(genre => Normalize(genre.Name).Contains(normalizedCategory, StringComparison.Ordinal)))
            .Where(g => !minPrice.HasValue || EffectivePrice(g) >= minPrice.Value)
            .Where(g => !maxPrice.HasValue || EffectivePrice(g) <= maxPrice.Value)
            .ToList();

        var sortKey = Normalize(sort).Replace(' ', '_');
        IEnumerable<Game> sorted = sortKey switch
        {
            "price_asc" or "gia_tang" or "gia" or "price_low" => matches
                .OrderBy(EffectivePrice).ThenBy(g => g.Title),
            "price_desc" or "gia_giam" or "price_high" => matches
                .OrderByDescending(EffectivePrice).ThenBy(g => g.Title),
            "reviews" or "review" or "danh_gia" or "luot_danh_gia" or "popular" => matches
                .OrderByDescending(g => g.SteamReviewCount).ThenBy(g => g.Title),
            "title" or "ten" or "a_z" or "name" => matches
                .OrderBy(g => g.Title, StringComparer.OrdinalIgnoreCase),
            "discount" or "giam_gia" or "sale" => matches
                .OrderByDescending(g => g.Price - EffectivePrice(g)).ThenBy(g => g.Title),
            _ => matches
                .OrderByDescending(g => RelevanceScore(g, normalizedTerm))
                .ThenByDescending(g => g.SteamReviewCount)
                .ThenBy(g => EffectivePrice(g))
                .ThenBy(g => g.Title)
        };

        return sorted.Select(ToDto).ToList();
    }

    public async Task<IReadOnlyList<GameSearchDto>> SuggestAsync(string term, int take = 8)
    {
        if (take <= 0)
        {
            return Array.Empty<GameSearchDto>();
        }

        var normalized = Normalize(term);
        await using var context = await _contextFactory.CreateDbContextAsync();
        var games = await LoadVisibleGames(context);

        if (normalized.Length == 0)
        {
            return games
                .OrderByDescending(g => g.SteamReviewCount)
                .ThenBy(g => g.Title)
                .Take(Math.Min(take, 20))
                .Select(ToDto)
                .ToList();
        }

        return games
            .Select(g => new { Game = g, Title = Normalize(g.Title) })
            .Select(x => new
            {
                x.Game,
                Score = x.Title.StartsWith(normalized, StringComparison.Ordinal) ? 3
                    : x.Title.Contains(normalized, StringComparison.Ordinal) ? 2
                    : SearchText(x.Game).Contains(normalized, StringComparison.Ordinal) ? 1
                    : 0
            })
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .ThenByDescending(x => x.Game.SteamReviewCount)
            .ThenBy(x => x.Game.Title)
            .Take(Math.Min(take, 20))
            .Select(x => ToDto(x.Game))
            .ToList();
    }

    public async Task<IReadOnlyList<GameSearchDto>> PopularAsync()
    {
        await using var context = await _contextFactory.CreateDbContextAsync();
        var games = await LoadVisibleGames(context);

        return games
            .OrderByDescending(g => g.SteamReviewCount)
            .ThenBy(g => g.Title)
            .Take(PopularTake)
            .Select(ToDto)
            .ToList();
    }

    private async Task<List<Game>> LoadVisibleGames(PipeHubDbContext context)
    {
        var query = context.Games
            .AsNoTracking()
            .Include(g => g.Genres)
            .Where(g => !g.IsDeleted);

        if (!_currentUser.IsAdmin)
        {
            if (_currentUser.HasPublisherAccess && !_currentUser.CanPublish && _currentUser.UserId.HasValue)
            {
                var myId = _currentUser.UserId.Value;
                query = query.Where(g => g.PublisherId == myId || g.Status == GameStatus.Approved);
            }
            else
            {
                query = query.Where(g => g.Status == GameStatus.Approved);
            }
        }

        return await query.ToListAsync();
    }

    private static decimal EffectivePrice(Game game)
    {
        var now = DateTime.UtcNow;
        return game.SalePrice.HasValue
               && game.SaleStartAt.HasValue
               && game.SaleEndAt.HasValue
               && game.SaleStartAt.Value <= now
               && game.SaleEndAt.Value >= now
            ? game.SalePrice.Value
            : game.Price;
    }

    private static int RelevanceScore(Game game, string normalizedTerm)
    {
        if (normalizedTerm.Length == 0)
        {
            return 0;
        }

        var title = Normalize(game.Title);
        if (title == normalizedTerm) return 1000;
        if (title.StartsWith(normalizedTerm, StringComparison.Ordinal)) return 700;
        if (title.Contains(normalizedTerm, StringComparison.Ordinal)) return 400;
        return SearchText(game).Contains(normalizedTerm, StringComparison.Ordinal) ? 100 : 0;
    }

    // FINAL mục B: văn bản tìm kiếm chỉ gồm tiêu đề + FrostyKey + GenreNames (không dùng thẻ capsule).
    private static string SearchText(Game game) => Normalize(string.Join(' ', new[]
    {
        game.Title,
        game.FrostyKey ?? string.Empty,
        string.Join(' ', game.Genres.Select(g => g.Name))
    }));

    private static GameSearchDto ToDto(Game game) => new()
    {
        Id = game.Id,
        Title = game.Title,
        CoverImagePath = string.IsNullOrWhiteSpace(game.CoverImagePath) ? null : game.CoverImagePath,
        Price = game.Price,
        SalePrice = EffectivePrice(game),
        SteamReviewCount = game.SteamReviewCount,
        GenresText = GetGenresText(game),
        Status = game.Status.ToString()
    };

    // FINAL mục B: chỉ hiển thị GenreNames (không fallback sang thẻ capsule).
    private static string GetGenresText(Game game)
    {
        var genres = game.Genres.Select(g => g.Name).Where(n => !string.IsNullOrWhiteSpace(n)).ToList();
        return string.Join(", ", genres.Take(8));
    }

    /// <summary>Bỏ dấu tiếng Việt, đưa chữ thường, gom khoảng trắng.</summary>
    internal static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var decomposed = value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            var lower = char.ToLowerInvariant(ch);
            builder.Append(char.IsLetterOrDigit(lower) ? lower : ' ');
        }

        return System.Text.RegularExpressions.Regex
            .Replace(builder.ToString().Replace('đ', 'd'), @"\s+", " ")
            .Trim();
    }
}
