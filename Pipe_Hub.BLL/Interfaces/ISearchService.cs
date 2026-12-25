using Pipe_Hub.BLL.DTOs;

namespace Pipe_Hub.BLL.Interfaces;

/// <summary>Tìm kiếm/tựa game kiểu Steam: bỏ dấu tiếng Việt, lọc và sắp xếp.</summary>
public interface ISearchService
{
    Task<IReadOnlyList<GameSearchDto>> SearchAsync(
        string term,
        string? category = null,
        string? sort = null,
        decimal? minPrice = null,
        decimal? maxPrice = null);

    Task<IReadOnlyList<GameSearchDto>> SuggestAsync(string term, int take = 8);

    /// <summary>Top game có nhiều đánh giá Steam nhất.</summary>
    Task<IReadOnlyList<GameSearchDto>> PopularAsync();
}
