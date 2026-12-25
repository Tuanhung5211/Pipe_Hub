using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.DAL.Entities;

namespace Pipe_Hub.BLL.Mappings;

public static class GameMapping
{
    public static GameDto ToDto(this Game game)
    {
        return new GameDto
        {
            Id = game.Id,
            Title = game.Title,
            Description = game.Description,
            CoverImagePath = game.CoverImagePath,
            Price = game.Price,
            SalePrice = game.SalePrice,
            SaleStartAt = game.SaleStartAt,
            SaleEndAt = game.SaleEndAt,
            Status = game.Status.ToString(),
            IsDeleted = game.IsDeleted,
            PublisherId = game.PublisherId,
            PublisherName = game.Publisher?.FullName ?? string.Empty,
            CreatedAt = game.CreatedAt,
            UpdatedAt = game.UpdatedAt,
            SteamReviewCount = game.SteamReviewCount,
            FrostyKey = game.FrostyKey,
            TrailerUrl = game.TrailerUrl,
            SystemRequirementsJson = game.SystemRequirementsJson,
            ScreenshotsJson = game.ScreenshotsJson,
            CapsuleTagsJson = game.CapsuleTagsJson,
            IsSpotlight = game.IsSpotlight,
            IsSpecialOffer = game.IsSpecialOffer,
            ListGroup = game.ListGroup,
            ReleaseDate = game.ReleaseDate,
            Platform = game.Platform,
            GenreNames = GetGenreNames(game),
            TagNames = game.Tags?.Select(t => t.Name).ToList() ?? new List<string>(),
            LanguageNames = game.Languages?.Select(l => l.Name).ToList() ?? new List<string>()
        };
    }

    /// <summary>FINAL mục B: GenreNames chỉ lấy từ quan hệ N-N Genres (đã backfill chuẩn) —
    /// không còn fallback sang thẻ CapsuleTagsJson.</summary>
    private static List<string> GetGenreNames(Game game) =>
        game.Genres?.Select(g => g.Name).Where(n => !string.IsNullOrWhiteSpace(n)).ToList()
        ?? new List<string>();
}
