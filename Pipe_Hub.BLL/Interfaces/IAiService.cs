namespace Pipe_Hub.BLL.Interfaces;

/// <summary>
/// Frosty AI Concierge: ưu tiên Gemini (typed HttpClient) khi có khóa cấu hình,
/// otherwise dùng Local Rule Engine. Mọi câu trả lời đều bằng tiếng Việt.
/// </summary>
public interface IAiService
{
    /// <summary>Trò chuyện theo ngữ cảnh trang hiện tại (tên/gợi ý game...).</summary>
    Task<string> ChatAsync(string message, string? pageContext = null);

    /// <summary>Đối chiếu cấu hình máy với yêu cầu game: Green / Yellow / Red + phân tích 3-4 dòng.</summary>
    Task<(string Status, string Analysis)> CheckSpecsAsync(string? cpu, string? gpu, int ramGb, string? gameTitle);

    /// <summary>Tóm tắt đánh giá trong CSDL thành 3 dòng tiếng Việt.</summary>
    Task<string> SummarizeReviewsAsync(int gameId);
}
