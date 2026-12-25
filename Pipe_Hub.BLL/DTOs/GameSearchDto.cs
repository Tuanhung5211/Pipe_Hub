namespace Pipe_Hub.BLL.DTOs;

/// <summary>Item kết quả tìm kiếm/tựa game nổi bật (dùng cho SearchForm, gợi ý AI).</summary>
public record GameSearchDto
{
    public int Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string? CoverImagePath { get; init; }
    /// <summary>Giá gốc.</summary>
    public decimal Price { get; init; }
    /// <summary>Giá đang áp dụng (đã tính sale). Bằng Price nếu không có sale hiệu lực.</summary>
    public decimal SalePrice { get; init; }
    public int SteamReviewCount { get; init; }
    public string GenresText { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
}
