using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.DAL.Data;
using Pipe_Hub.DAL.Entities;
using Pipe_Hub.DAL.Enums;

namespace Pipe_Hub.BLL.Services;

/// <summary>
/// Frosty AI Concierge dùng chung cho IAiService và IChatService (ChatForm cũ).
/// Ưu tiên Gemini qua typed HttpClient khi có khóa "Gemini:ApiKey"; mọi lỗi/thiếu khóa
/// đều rơi về Local Rule Engine. Không dùng ASP.NET, HttpContext hay Controller.
/// </summary>
public class FrostyAiService : IAiService, IChatService
{
    private const string PlaceholderKey = "YOUR_GEMINI_API_KEY_HERE";
    private const string DefaultEndpoint =
        "https://generativelanguage.googleapis.com/v1beta/models/gemini-2.0-flash:generateContent";
    private const int MaxReviews = 10;
    private const int MaxCatalogItems = 60;

    private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");

    private enum Intent
    {
        Greeting,
        PriceSale,
        Specs,
        Review,
        Support,
        GameSearch,
        Recommendation,
        General
    }

    private readonly IDbContextFactory<PipeHubDbContext> _contextFactory;
    private readonly IConfiguration _configuration;
    private readonly HttpClient _httpClient;

    public FrostyAiService(
        IDbContextFactory<PipeHubDbContext> contextFactory,
        IConfiguration configuration,
        HttpClient httpClient)
    {
        _contextFactory = contextFactory;
        _configuration = configuration;
        _httpClient = httpClient;
    }

    // ===== IAiService =====

    public async Task<string> ChatAsync(string message, string? pageContext = null)
    {
        var text = (message ?? string.Empty).Trim();
        if (text.Length == 0)
        {
            return "Bạn hãy nhập câu hỏi để mình hỗ trợ nhé!";
        }

        var catalog = await LoadCatalogAsync();
        var currentGame = ResolveGame(catalog, pageContext);
        var intent = DetectIntent(text, currentGame);
        var localAnswer = await BuildLocalAnswerAsync(intent, text, currentGame, catalog);

        if (GetApiKey() is null)
        {
            return localAnswer;
        }

        var prompt = BuildChatPrompt(text, intent, currentGame, catalog);
        var raw = await CallGeminiAsync(prompt);
        var aiText = ReadString(raw, "text");

        return LooksLikeVietnamese(aiText) ? Clip(aiText!, 900) : localAnswer;
    }

    public async Task<(string Status, string Analysis)> CheckSpecsAsync(
        string? cpu,
        string? gpu,
        int ramGb,
        string? gameTitle)
    {
        var game = await ResolveGameAsync(gameTitle);
        var (minimum, recommended) = ReadRequirements(game?.SystemRequirementsJson);
        var local = EvaluateSpecs(cpu, gpu, ramGb, game?.Title, minimum, recommended);

        if (game is not null && GetApiKey() is not null)
        {
            var prompt = BuildSpecsPrompt(game, minimum, recommended, cpu, gpu, ramGb);
            var raw = await CallGeminiAsync(prompt);
            var text = ReadString(raw, "text");

            if (LooksLikeVietnamese(text))
            {
                var status = NormalizeStatus(ReadString(raw, "specsStatus")) ?? local.Status;
                return (status, Clip(text!, 800));
            }
        }

        return local;
    }

    public async Task<string> SummarizeReviewsAsync(int gameId)
    {
        await using var context = await _contextFactory.CreateDbContextAsync();
        var game = await context.Games
            .AsNoTracking()
            .FirstOrDefaultAsync(g => g.Id == gameId);

        var reviews = await context.Reviews
            .AsNoTracking()
            .Where(r => r.GameId == gameId && !r.IsDeleted)
            .OrderByDescending(r => r.CreatedAt)
            .Take(MaxReviews)
            .ToListAsync();

        if (reviews.Count == 0)
        {
            return "Ưu điểm: Chưa có đánh giá nào cho tựa game này.\n"
                 + "Nhược điểm: Chưa đủ dữ liệu để nhận xét.\n"
                 + "Kết luận: Hãy là người đầu tiên chia sẻ cảm nhận của bạn!";
        }

        var local = BuildLocalSummary(reviews);

        if (game is not null && GetApiKey() is not null)
        {
            var prompt = BuildReviewPrompt(game, reviews);
            var raw = await CallGeminiAsync(prompt);
            var pros = ReadString(raw, "pros");
            var cons = ReadString(raw, "cons");
            var conclusion = ReadString(raw, "conclusion");

            if (LooksLikeVietnamese(pros) && LooksLikeVietnamese(cons) && LooksLikeVietnamese(conclusion))
            {
                return $"Ưu điểm: {Clip(pros!, 260)}\n"
                     + $"Nhược điểm: {Clip(cons!, 260)}\n"
                     + $"Kết luận: {Clip(conclusion!, 260)}";
            }
        }

        return $"Ưu điểm: {local.Pros}\nNhược điểm: {local.Cons}\nKết luận: {local.Conclusion}";
    }

    // ===== IChatService (tương thích ChatForm cũ) =====

    public Task<string> GetResponseAsync(string userMessage) => ChatAsync(userMessage);

    // ===== Local Rule Engine =====

    private static Intent DetectIntent(string text, Game? currentGame)
    {
        var lower = text.ToLowerInvariant();

        if (Regex.IsMatch(lower, @"^\s*(chào|chao|hello|hi|hey|xin chào)\b"))
        {
            return Intent.Greeting;
        }

        if (Regex.IsMatch(lower,
                @"hỗ trợ|ho tro|liên hệ|lien he|ticket|khiếu nại|khieu nai|hoàn tiền|hoan tien|refund|nạp tiền|nap tien|đổi mật khẩu|doi mat khau|không nhận key|khong nhan key|mất key|mat key|support|ví|vi "))
        {
            return Intent.Support;
        }

        if (Regex.IsMatch(lower,
                @"cấu hình|configuration|cau hinh|chạy nổi|chay noi|chơi nổi|choi noi|đủ chạy|du chay|mượt|muot|fps|cpu|gpu|vga|ram|card đồ họa|máy mình|may minh|máy tôi|may toi|check cấu hình"))
        {
            return Intent.Specs;
        }

        if (Regex.IsMatch(lower,
                @"review|đánh giá|danh gia|tóm tắt|tom tat|ưu điểm|uu diem|nhược điểm|nhuoc diem|cảm nhận|cam nhan|nhận xét|nhan xet|đáng mua|dang mua|đáng chơi|dang choi|có hay|co hay|hay không|hay ko"))
        {
            return Intent.Review;
        }

        if (Regex.IsMatch(lower,
                @"giá|gia|bao nhiêu|bao nhieu|sale|giảm giá|giam gia|khuyến mãi|khuyen mai|rẻ|re |miễn phí|mien phi|free|price"))
        {
            return Intent.PriceSale;
        }

        if (Regex.IsMatch(lower,
                @"tìm|tim|search|tra cứu|tra cuu|có game|co game|game nào|game nao|tên game|ten game|có bán|co ban"))
        {
            return Intent.GameSearch;
        }

        if (Regex.IsMatch(lower,
                @"gợi ý|goi y|tư vấn|tu van|đề xuất|de xuat|nên mua|nen mua|nên chơi|nen choi|game hay|thể loại|the loai|indie|nhập vai|nhap vai|hành động|hanh dong|kinh dị|kinh di|soulslike|co-op"))
        {
            return Intent.Recommendation;
        }

        // Câu hỏi thường về tựa game đang mở mà không rơi vào intent trên.
        return currentGame is not null && Regex.IsMatch(lower, @"game này|tựa này|tua nay|thông tin|mo ta|mô tả")
            ? Intent.PriceSale
            : Intent.General;
    }

    private async Task<string> BuildLocalAnswerAsync(
        Intent intent,
        string text,
        Game? game,
        List<Game> catalog)
    {
        switch (intent)
        {
            case Intent.Greeting:
                return "Xin chào! Mình là Frosty AI Concierge của Pipe Hub. "
                     + "Mình có thể giúp bạn tìm game, xem giá/sale, tóm tắt đánh giá, "
                     + "kiểm tra cấu hình PC hoặc hỗ trợ đơn hàng. Bạn cần gì nhé?";

            case Intent.PriceSale:
                if (game is not null)
                {
                    var priceText = PriceText(game);
                    var saleNote = HasActiveSale(game)
                        ? $" (đang giảm từ {game.Price.ToString("N0", Vi)}đ)"
                        : string.Empty;
                    return $"{game.Title} hiện có giá {priceText}. {saleNote} "
                         + "Bạn mở trang chi tiết hoặc thêm vào giỏ hàng để xem thêm nhé!";
                }
                else
                {
                    var onSale = catalog.Where(HasActiveSale)
                        .OrderByDescending(g => g.Price - EffectivePrice(g))
                        .Take(3)
                        .ToList();
                    if (onSale.Count == 0)
                    {
                        return "Hiện cửa hàng chưa có game nào đang giảm giá. "
                             + "Bạn vào Cửa hàng game để xem bảng giá mới nhất nhé!";
                    }

                    return "Các tựa game đang có ưu đãi: "
                         + string.Join("; ", onSale.Select(g => $"{g.Title} ({PriceText(g)})"))
                         + ". Bạn mở trang chi tiết để xem điều kiện sale nhé!";
                }

            case Intent.Specs:
                if (game is null)
                {
                    return "Bạn mở trang chi tiết một tựa game rồi bấm \"Check cấu hình\" để mình đối chiếu CPU, card đồ họa và RAM nhé!";
                }

                var (minimum, recommended) = ReadRequirements(game.SystemRequirementsJson);
                return $"{game.Title} — cấu hình tối thiểu: {Safe(minimum.Processor)}, {Safe(minimum.Graphics)}, {Safe(minimum.Memory)}. "
                     + $"Khuyến nghị: {Safe(recommended.Processor)}, {Safe(recommended.Graphics)}, {Safe(recommended.Memory)}. "
                     + "Bạn nhập CPU/GPU/RAM vào ô Check cấu hình để mình nhận xét cụ thể nhé!";

            case Intent.Review:
                if (game is null)
                {
                    return "Bạn mở trang chi tiết game rồi bấm \"Tóm tắt đánh giá\" để mình tổng hợp các review trong cửa hàng nhé!";
                }

                return await SummarizeReviewsAsync(game.Id);

            case Intent.Support:
                return "Bạn có thể gửi yêu cầu tại Trung tâm Hỗ trợ trên thanh menu. "
                     + "Đội ngũ phản hồi trong vòng 24 giờ và bạn sẽ nhận thông báo khi có cập nhật. "
                     + "Với yêu cầu hoàn tiền, hãy nhập mã đơn để mình xử lý nhanh hơn nhé.";

            case Intent.GameSearch:
            {
                var query = ExtractSearchQuery(text);
                if (query.Length == 0)
                {
                    return "Bạn muốn tìm game tên gì? Hãy nhập tên game để mình tra trong cửa hàng nhé.";
                }

                var normalized = SearchService.Normalize(query);
                var matches = catalog
                    .Where(g => SearchService.Normalize(g.Title).Contains(normalized, StringComparison.Ordinal)
                                || normalized.Contains(SearchService.Normalize(g.Title), StringComparison.Ordinal))
                    .OrderByDescending(g => g.SteamReviewCount)
                    .Take(4)
                    .ToList();

                return matches.Count == 0
                    ? $"Mình chưa tìm thấy game nào khớp với \"{query}\" trong cửa hàng. Bạn kiểm tra lại chính tả hoặc thử từ khóa khác nhé."
                    : $"Mình tìm thấy {matches.Count} game phù hợp với \"{query}\": "
                      + string.Join("; ", matches.Select(g => $"{g.Title} ({PriceText(g)})"))
                      + ". Bạn mở trang chi tiết để xem cấu hình và đánh giá nhé!";
            }

            case Intent.Recommendation:
            {
                var lower = text.ToLowerInvariant();
                var filtered = catalog
                    .Where(g => GenreKeywords.Any(pair => lower.Contains(pair.Key, StringComparison.Ordinal)
                                                         && SearchableTags(g).Any(tag =>
                                                             pair.Value.Any(v => Normalize(tag).Contains(v, StringComparison.Ordinal)))))
                    .OrderByDescending(g => g.SteamReviewCount)
                    .Take(3)
                    .ToList();

                if (filtered.Count == 0)
                {
                    filtered = catalog.OrderByDescending(g => g.SteamReviewCount).Take(3).ToList();
                }

                return filtered.Count == 0
                    ? "Cửa hàng hiện chưa có game nào để mình gợi ý. Bạn quay lại sau nhé!"
                    : "Mình gợi ý cho bạn: "
                      + string.Join("; ", filtered.Select(g => $"{g.Title} ({PriceText(g)}, {g.SteamReviewCount:N0} lượt đánh giá)"))
                      + ". Bạn muốn mình tóm tắt review hay kiểm tra cấu hình với tựa nào?";
            }

            default:
                return "Mình là Frosty AI Concierge. Mình có thể tìm game theo tên, gợi ý theo thể loại, "
                     + "báo giá/sale, tóm tắt đánh giá cộng đồng hoặc kiểm tra cấu hình PC. Bạn muốn thử mục nào trước?";
        }
    }

    // ===== Gemini =====

    private string? GetApiKey()
    {
        var key = _configuration["Gemini:ApiKey"];
        if (string.IsNullOrWhiteSpace(key))
        {
            // Tương thích cấu hình cũ từ Pipe_Web.
            key = _configuration["GeminiApi:ApiKey"];
        }

        if (string.IsNullOrWhiteSpace(key)
            || key.Trim().Length < 10
            || key.StartsWith("YOUR_", StringComparison.OrdinalIgnoreCase)
            || key.Contains(PlaceholderKey, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return key.Trim();
    }

    private async Task<string?> CallGeminiAsync(string prompt)
    {
        var key = GetApiKey();
        if (key is null)
        {
            return null;
        }

        var endpoint = _configuration["Gemini:Endpoint"];
        if (string.IsNullOrWhiteSpace(endpoint))
        {
            endpoint = _configuration["GeminiApi:Endpoint"];
        }
        if (string.IsNullOrWhiteSpace(endpoint))
        {
            endpoint = DefaultEndpoint;
        }

        var url = endpoint + (endpoint.Contains('?') ? "&" : "?") + "key=" + Uri.EscapeDataString(key);
        var payload = new
        {
            contents = new[]
            {
                new { role = "user", parts = new[] { new { text = prompt } } }
            },
            generationConfig = new
            {
                temperature = 0.4,
                maxOutputTokens = 1200,
                responseMimeType = "application/json"
            }
        };

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
            };
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(12));
            using var response = await _httpClient.SendAsync(request, cts.Token);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var body = await response.Content.ReadAsStringAsync(cts.Token);
            using var document = JsonDocument.Parse(body);
            if (!document.RootElement.TryGetProperty("candidates", out var candidates)
                || candidates.ValueKind != JsonValueKind.Array
                || candidates.GetArrayLength() == 0)
            {
                return null;
            }

            var content = candidates[0];
            if (!content.TryGetProperty("content", out var message)
                || !message.TryGetProperty("parts", out var parts)
                || parts.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            var builder = new StringBuilder();
            foreach (var part in parts.EnumerateArray())
            {
                if (part.TryGetProperty("text", out var textElement))
                {
                    builder.Append(textElement.GetString());
                }
            }

            var raw = builder.ToString();
            return raw.Length == 0 ? null : StripCodeFence(raw);
        }
        catch
        {
            // Mất mạng/timeout/hết quota → fallback local, không làm UI crash.
            return null;
        }
    }

    private static string BuildChatPrompt(string text, Intent intent, Game? game, List<Game> catalog)
    {
        var catalogJson = JsonSerializer.Serialize(catalog.Take(MaxCatalogItems).Select(g => new
        {
            id = g.Id,
            title = g.Title,
            price = EffectivePrice(g),
            originalPrice = g.Price,
            reviewCount = g.SteamReviewCount,
            tags = SearchableTags(g).Take(8)
        }));

        var gameBlock = game is null
            ? "Người dùng chưa mở trang game cụ thể."
            : $"Game đang mở: {game.Title}; giá {PriceText(game)}; thể loại {string.Join(", ", SearchableTags(game).Take(8))}.";

        return $$"""
            Bạn là "Frosty AI Concierge", trợ lý bán game thân thiện của Pipe Hub.
            QUY TẮC BẮT BUỘC:
            1. Luôn trả lời 100% tiếng Việt tự nhiên, xưng "mình", gọi người dùng là "bạn".
            2. Không dùng markdown, không bịa thông tin ngoài dữ liệu được cung cấp.
            3. Dữ liệu review/ tiếng Anh phải được diễn đạt lại bằng tiếng Việt, không trích nguyên văn.
            4. Tối đa 4 câu, đúng ý định: {{intent}}.

            {{gameBlock}}

            DANH MỤC GAME (JSON): {{catalogJson}}

            CÂU HỎI: {{text}}

            Trả về DUY NHẤT một JSON hợp lệ: {"text":"câu trả lời tiếng Việt"}
            """;
    }

    private static string BuildSpecsPrompt(
        Game game,
        SpecRequirement minimum,
        SpecRequirement recommended,
        string? cpu,
        string? gpu,
        int ramGb)
    {
        return $$"""
            Bạn là "Frosty AI Concierge" của Pipe Hub, chuyên tư vấn cấu hình PC.
            So sánh cấu hình người dùng với yêu cầu của game "{{game.Title}}" bằng tiếng Việt, tối đa 4 câu, không markdown, không bịa.
            Quy ước: Green = đạt khuyến nghị; Yellow = đạt tối thiểu; Red = dưới tối thiểu.

            TỐI THIỂU: CPU={{Safe(minimum.Processor)}}; GPU={{Safe(minimum.Graphics)}}; RAM={{Safe(minimum.Memory)}}
            KHUYẾN NGHỊ: CPU={{Safe(recommended.Processor)}}; GPU={{Safe(recommended.Graphics)}}; RAM={{Safe(recommended.Memory)}}
            MÁY NGƯỜI DÙNG: CPU={{Safe(cpu)}}; GPU={{Safe(gpu)}}; RAM={{ramGb}} GB

            Trả về DUY NHẤT JSON: {"text":"phân tích bằng tiếng Việt","specsStatus":"Green|Yellow|Red"}
            """;
    }

    private static string BuildReviewPrompt(Game game, List<Review> reviews)
    {
        var reviewsJson = JsonSerializer.Serialize(reviews.Select(r => new
        {
            rating = r.Rating,
            recommended = r.IsRecommended ?? r.Rating >= 4,
            content = r.Content
        }));

        return $$"""
            Bạn là "Frosty AI Concierge" của Pipe Hub. Tóm tắt các đánh giá thật của "{{game.Title}}" bằng tiếng Việt, mỗi mục 1-2 câu, không markdown.
            Tuyệt đối không copy nguyên văn review tiếng Anh; hãy diễn đạt lại bằng tiếng Việt tự nhiên.

            DỮ LIỆU (JSON): {{reviewsJson}}

            Trả về DUY NHẤT JSON:
            {"pros":"ưu điểm nổi bật","cons":"nhược điểm đáng lưu ý","conclusion":"tỷ lệ tích cực và lời khuyên có nên mua"}
            """;
    }

    // ===== Specs rule engine =====

    private static (string Status, string Analysis) EvaluateSpecs(
        string? cpu,
        string? gpu,
        int ramGb,
        string? gameTitle,
        SpecRequirement minimum,
        SpecRequirement recommended)
    {
        var title = string.IsNullOrWhiteSpace(gameTitle) ? "trò chơi này" : gameTitle!;
        var hasRecommended = !string.IsNullOrWhiteSpace(recommended.Processor)
                             || !string.IsNullOrWhiteSpace(recommended.Graphics)
                             || ExtractRamGb(recommended.Memory) > 0;
        var target = hasRecommended ? recommended : minimum;
        var hasData = !string.IsNullOrWhiteSpace(minimum.Processor)
                      || !string.IsNullOrWhiteSpace(minimum.Graphics)
                      || ExtractRamGb(minimum.Memory) > 0;

        // Mức tham khảo chung khi game chưa có dữ liệu cấu hình chi tiết.
        var minCpu = hasData ? CpuTier(minimum.Processor) : 3;
        var minGpu = hasData ? GpuTier(minimum.Graphics) : 4;
        var minRam = hasData ? ExtractRamGb(minimum.Memory) : 8;
        var targetCpu = hasData ? CpuTier(target.Processor) : 4;
        var targetGpu = hasData ? GpuTier(target.Graphics) : 5;
        var targetRam = hasData ? ExtractRamGb(target.Memory) : 16;

        var userCpu = CpuTier(cpu);
        var userGpu = GpuTier(gpu);
        var userRam = Math.Max(0, ramGb);

        var meetsRecommended = userCpu >= targetCpu && userGpu >= targetGpu && userRam >= targetRam;
        var meetsMinimum = userCpu >= minCpu && userGpu >= minGpu && userRam >= minRam;
        var status = meetsRecommended ? "Green" : meetsMinimum ? "Yellow" : "Red";

        var conclusion = status switch
        {
            "Green" => $"Kết luận: máy của bạn vượt mức khuyến nghị, chạy {title} mượt ở thiết lập cao.",
            "Yellow" => $"Kết luận: máy của bạn đạt mức tối thiểu, chơi được {title} ở thiết lập trung bình.",
            _ => $"Kết luận: máy của bạn thấp hơn mức tối thiểu của {title}, game có thể giật hoặc không chạy ổn định."
        };

        var analysis = string.Join('\n',
            conclusion,
            Compare("CPU", userCpu, targetCpu, minCpu, cpu),
            Compare("GPU", userGpu, targetGpu, minGpu, gpu),
            CompareRam(userRam, targetRam, minRam));

        return (status, analysis);
    }

    private static string Compare(string label, int userTier, int targetTier, int minTier, string? raw)
    {
        var prefix = $"{label}: máy bạn " + (string.IsNullOrWhiteSpace(raw) ? "chưa rõ" : raw.Trim()) + " — ";
        if (userTier >= targetTier) return prefix + "đạt mức khuyến nghị.";
        if (userTier >= minTier) return prefix + "đạt mức tối thiểu, nên giảm thiết lập đồ họa.";
        return prefix + "thấp hơn mức tối thiểu.";
    }

    private static string CompareRam(int userRam, int targetRam, int minRam)
    {
        var prefix = $"RAM: máy bạn {userRam} GB — ";
        if (userRam >= targetRam) return prefix + $"đạt mức khuyến nghị ({targetRam} GB).";
        if (userRam >= minRam) return prefix + $"đạt mức tối thiểu ({minRam} GB).";
        return prefix + $"thấp hơn mức tối thiểu ({minRam} GB).";
    }

    private static int ExtractRamGb(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return 0;
        var matches = Regex.Matches(value, @"(\d+)\s*GB", RegexOptions.IgnoreCase);
        var max = 0;
        foreach (Match match in matches)
        {
            if (int.TryParse(match.Groups[1].Value, out var amount))
            {
                max = Math.Max(max, amount);
            }
        }
        return max;
    }

    private static int CpuTier(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return 0;
        var v = value.ToLowerInvariant();

        var coreMatch = Regex.Match(v, @"(\d+)\s*(nhân|nhan|core)");
        if (coreMatch.Success && int.TryParse(coreMatch.Groups[1].Value, out var cores) && cores > 0)
        {
            return cores >= 16 ? 5 : cores >= 12 ? 4 : cores >= 8 ? 3 : cores >= 6 ? 2 : 1;
        }

        if (Regex.IsMatch(v, @"core\s*ultra\s*9|i9|ryzen\s*9|threadripper|apple\s*m4\s*(pro|max)")) return 5;
        if (Regex.IsMatch(v, @"core\s*ultra\s*7|i7|ryzen\s*7|apple\s*m[1-4]")) return 4;
        if (Regex.IsMatch(v, @"core\s*ultra\s*5|i5|ryzen\s*5")) return 3;
        if (Regex.IsMatch(v, @"i3|ryzen\s*3")) return 2;
        if (Regex.IsMatch(v, @"pentium|celeron|athlon|fx-")) return 1;
        if (Regex.IsMatch(v, @"dual\s*core|quad\s*core|core\s*2")) return 2;
        return 2;
    }

    private static int GpuTier(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return 0;
        var v = value.ToLowerInvariant();

        // RTX 50 / RX 9070 XT — thế hệ mới nhất.
        if (Regex.IsMatch(v, @"rtx\s*(5090|5080)|\brx\s*9070\s*xt|\brx\s*9090")) return 7;
        // Flagship thế hệ trước + RTX 5070 + RX 9000.
        if (Regex.IsMatch(v, @"rtx\s*(4090|4080|3090|3080|5070)|\brx\s*(7900\s*xtx|9070|9060\s*xt)")) return 6;
        // RTX 40/30, RX 9000/7000/6000, Arc A/B.
        if (Regex.IsMatch(v,
                @"rtx\s*(4070|4060|3070|3060|2080|2070|5060)|\brx\s*(7800\s*xt|7700\s*xt|7600|9060|6800|6700|5700)|arc\s*(a770|a750|b580|pro\s*b\d+)"))
        {
            return 5;
        }
        if (Regex.IsMatch(v, @"rtx\s*(3050|2060)|gtx\s*(1080|1070|1660)|\brx\s*(6600|5600)|\barc\s*a\d{3}")) return 4;
        if (Regex.IsMatch(v, @"gtx\s*(1060|1650|980)|\brx\s*(580|570|480)")) return 3;
        if (Regex.IsMatch(v, @"gtx\s*(1050|970|960)|\brx\s*560|mx\s*\d|iris\s*xe|\barc\s*graphics")) return 2;
        if (Regex.IsMatch(v, @"uhd\s*graphics|vega|radeon\s*graphics|integrated|directx|opengl|capable|compatible")) return 1;
        return 2;
    }

    // ===== Review summary rule engine =====

    private static (string Pros, string Cons, string Conclusion) BuildLocalSummary(List<Review> reviews)
    {
        var total = reviews.Count;
        var positive = reviews.Count(r => r.IsRecommended ?? r.Rating >= 4);
        var ratio = total == 0 ? 0 : positive * 100 / total;

        var best = reviews
            .Where(r => (r.IsRecommended ?? r.Rating >= 4) && !string.IsNullOrWhiteSpace(r.Content))
            .OrderByDescending(r => r.Rating)
            .ThenByDescending(r => r.HelpfulCount)
            .FirstOrDefault();
        var worst = reviews
            .Where(r => !(r.IsRecommended ?? r.Rating >= 4) && !string.IsNullOrWhiteSpace(r.Content))
            .OrderBy(r => r.Rating)
            .ThenByDescending(r => r.HelpfulCount)
            .FirstOrDefault();

        var pros = best is null
            ? "Cộng đồng đánh giá tích cực về trải nghiệm tổng thể."
            : TranslateReview(best.Content, positive: true);
        var cons = worst is null
            ? "Chưa có phản hồi tiêu cực đáng kể trong các đánh giá gần nhất."
            : TranslateReview(worst.Content, positive: false);

        var conclusion = ratio >= 80
            ? $"{positive}/{total} đánh giá gần nhất tích cực (khoảng {ratio}%) — rất đáng mua nếu bạn thích thể loại này."
            : ratio >= 60
                ? $"{positive}/{total} đánh giá gần nhất tích cực (khoảng {ratio}%) — đáng chơi, nhưng nên xem kỹ thể loại."
                : $"{positive}/{total} đánh giá gần nhất tích cực (khoảng {ratio}%) — nên cân nhắc và đọc thêm nhận xét chi tiết.";

        return (pros, cons, conclusion);
    }

    /// <summary>Review tiếng Anh được diễn đạt lại bằng tiếng Việt, không trích nguyên văn.</summary>
    private static string TranslateReview(string? text, bool positive)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        var cleaned = Regex.Replace(
            text.Replace("Product received for free", string.Empty, StringComparison.OrdinalIgnoreCase),
            @"https?://\S+|\s+",
            " ").Trim();
        if (cleaned.Length == 0) return string.Empty;
        if (LooksLikeVietnamese(cleaned)) return Clip(cleaned, 220);

        var lower = cleaned.ToLowerInvariant();
        if (!positive || Regex.IsMatch(lower,
                @"not recommend|don't recommend|bug|crash|boring|repetitive|bad|worst|disappoint|refund|lag|glitch"))
        {
            if (Regex.IsMatch(lower, @"bug|crash|glitch|lag|performance|optimiz")) return "Còn một số lỗi kỹ thuật và vấn đề tối ưu, đôi lúc ảnh hưởng trải nghiệm.";
            if (Regex.IsMatch(lower, @"boring|repetitive|grind|tedious")) return "Một số đoạn lặp lại, dễ gây nhàm chán về sau.";
            if (Regex.IsMatch(lower, @"difficult|hard|punish|frustrat|souls")) return "Độ khó khá cao, có thể gây ức chế với người mới.";
            if (Regex.IsMatch(lower, @"short|not enough content")) return "Thời lượng khá ngắn so với kỳ vọng.";
            if (Regex.IsMatch(lower, @"expensive|price|not worth")) return "Mức giá chưa thật sự hợp lý với một số người chơi.";
            return "Một số điểm chưa hoàn thiện, nên cân nhắc trước khi mua.";
        }

        if (Regex.IsMatch(lower, @"masterpiece|perfect|legendary|must play")) return "Được cộng đồng đánh giá rất cao, là tựa game rất đáng trải nghiệm.";
        if (Regex.IsMatch(lower, @"story|plot|narrative|character|emotional")) return "Cốt truyện cuốn hút, giàu cảm xúc và được cộng đồng khen ngợi.";
        if (Regex.IsMatch(lower, @"music|soundtrack|audio|voice")) return "Âm nhạc và âm thanh được đánh giá rất tốt, góp phần tạo không khí.";
        if (Regex.IsMatch(lower, @"art|visual|graphic|style|animation")) return "Phong cách đồ họa nổi bật, giàu cá tính và dễ nhận diện.";
        if (Regex.IsMatch(lower, @"gameplay|fun|addictive|combat|mechanic")) return "Lối chơi thú vị, dễ gây nghiện và có chiều sâu.";
        if (Regex.IsMatch(lower, @"atmosphere|horror|immersive|explore")) return "Không khí game ấn tượng, thế giới và bối cảnh rất đáng trải nghiệm.";
        return "Được cộng đồng đánh giá tích cực về trải nghiệm tổng thể.";
    }

    // ===== Dữ liệu & tiện ích =====

    private async Task<List<Game>> LoadCatalogAsync()
    {
        await using var context = await _contextFactory.CreateDbContextAsync();
        return await context.Games
            .AsNoTracking()
            .Include(g => g.Genres)
            .Where(g => !g.IsDeleted && g.Status == GameStatus.Approved)
            .OrderBy(g => g.Id)
            .ToListAsync();
    }

    private async Task<Game?> ResolveGameAsync(string? gameTitle)
    {
        if (string.IsNullOrWhiteSpace(gameTitle)) return null;
        var catalog = await LoadCatalogAsync();
        return ResolveGame(catalog, gameTitle);
    }

    private static Game? ResolveGame(List<Game> catalog, string? pageContext)
    {
        if (string.IsNullOrWhiteSpace(pageContext)) return null;

        var idMatch = Regex.Match(pageContext, @"(?:game\s*id|id)\s*[:=]\s*(\d+)", RegexOptions.IgnoreCase);
        if (idMatch.Success && int.TryParse(idMatch.Groups[1].Value, out var id))
        {
            var byId = catalog.FirstOrDefault(g => g.Id == id);
            if (byId is not null) return byId;
        }

        var context = SearchService.Normalize(pageContext);
        if (context.Length == 0) return null;

        return catalog.FirstOrDefault(g =>
                   string.Equals(SearchService.Normalize(g.Title), context, StringComparison.Ordinal))
               ?? catalog.FirstOrDefault(g =>
                   SearchService.Normalize(g.Title).Length > 2
                   && context.Contains(SearchService.Normalize(g.Title), StringComparison.Ordinal));
    }

    private static (SpecRequirement Minimum, SpecRequirement Recommended) ReadRequirements(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return (new SpecRequirement(), new SpecRequirement());
        }

        try
        {
            var dictionary = JsonSerializer.Deserialize<Dictionary<string, SpecRequirement>>(
                json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (dictionary is null || dictionary.Count == 0)
            {
                return (new SpecRequirement(), new SpecRequirement());
            }

            var min = dictionary.FirstOrDefault(kv => kv.Key.Equals("Minimum", StringComparison.OrdinalIgnoreCase)).Value
                      ?? new SpecRequirement();
            var rec = dictionary.FirstOrDefault(kv => kv.Key.Equals("Recommended", StringComparison.OrdinalIgnoreCase)).Value
                      ?? new SpecRequirement();
            return (min, rec);
        }
        catch
        {
            return (new SpecRequirement(), new SpecRequirement());
        }
    }

    private static List<string> SearchableTags(Game game)
    {
        var tags = new List<string>();
        try
        {
            var parsed = JsonSerializer.Deserialize<List<string>>(game.CapsuleTagsJson ?? "[]");
            if (parsed is not null)
            {
                tags.AddRange(parsed.Where(t => !string.IsNullOrWhiteSpace(t)));
            }
        }
        catch
        {
            // Bỏ qua JSON lỗi.
        }

        tags.AddRange(game.Genres.Select(g => g.Name));
        return tags.Select(t => t.Trim()).Where(t => t.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static string ExtractSearchQuery(string text)
    {
        var value = Regex.Replace(
            text,
            @"(?i)^\s*(?:tìm\s*kiếm|tìm|search|tra\s*cứu)\s*(?:game|trò\s*chơi)?\s*",
            string.Empty).Trim();
        return value.Trim(' ', '?', '.', '!', ',', '"');
    }

    private static bool HasActiveSale(Game game)
    {
        var now = DateTime.UtcNow;
        return game.SalePrice.HasValue
               && game.SaleStartAt.HasValue
               && game.SaleEndAt.HasValue
               && game.SaleStartAt.Value <= now
               && game.SaleEndAt.Value >= now;
    }

    private static decimal EffectivePrice(Game game) => HasActiveSale(game) ? game.SalePrice!.Value : game.Price;

    private static string PriceText(Game game) => EffectivePrice(game) <= 0
        ? "Miễn phí"
        : EffectivePrice(game).ToString("N0", Vi) + "đ";

    private static string Safe(string? value) => string.IsNullOrWhiteSpace(value) ? "chưa cập nhật" : value.Trim();

    private static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var decomposed = value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            var lower = char.ToLowerInvariant(ch);
            builder.Append(char.IsLetterOrDigit(lower) ? lower : ' ');
        }
        return Regex.Replace(builder.ToString().Replace('đ', 'd'), @"\s+", " ").Trim();
    }

    private static string? ReadString(string? raw, string propertyName)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var start = raw.IndexOf('{');
        var end = raw.LastIndexOf('}');
        if (start < 0 || end <= start) return null;

        try
        {
            using var document = JsonDocument.Parse(raw[start..(end + 1)]);
            return document.RootElement.TryGetProperty(propertyName, out var value)
                   && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;
        }
        catch
        {
            return null;
        }
    }

    private static string? NormalizeStatus(string? status)
    {
        if (string.IsNullOrWhiteSpace(status)) return null;
        return status.Trim().ToLowerInvariant() switch
        {
            "green" => "Green",
            "yellow" => "Yellow",
            "red" => "Red",
            _ => null
        };
    }

    private static bool LooksLikeVietnamese(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        if (Regex.IsMatch(text,
                @"[àáảãạăâđêôơưằắẳẵặầấẩẫậèéẻẽẹềếểễệìíỉĩịòóỏõọồốổỗộờớởỡợùúủũụừứửữựỳýỷỹỵ]",
                RegexOptions.IgnoreCase))
        {
            return true;
        }

        return Regex.IsMatch(text, @"\b(bạn|mình|game|cốt truyện|đồ họa|lối chơi|đánh giá|không|rất|nên|hay)\b",
                   RegexOptions.IgnoreCase)
               && !Regex.IsMatch(text, @"\b(the|and|this|that|with|from|your|you|have|will)\b", RegexOptions.IgnoreCase);
    }

    private static string StripCodeFence(string text)
    {
        var trimmed = text.Trim();
        if (!trimmed.StartsWith("```", StringComparison.Ordinal)) return trimmed;

        var firstNewLine = trimmed.IndexOf('\n');
        if (firstNewLine >= 0) trimmed = trimmed[(firstNewLine + 1)..];
        if (trimmed.EndsWith("```", StringComparison.Ordinal)) trimmed = trimmed[..^3];
        return trimmed.Trim();
    }

    private static string Clip(string text, int maxLength)
    {
        var clean = Regex.Replace(text, @"\s+", " ").Trim();
        return clean.Length <= maxLength ? clean : clean[..maxLength].TrimEnd() + "…";
    }

    private sealed class SpecRequirement
    {
        public string? Processor { get; set; }
        public string? Graphics { get; set; }
        public string? Memory { get; set; }
    }

    private static readonly Dictionary<string, string[]> GenreKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        ["indie"] = new[] { "indie", "độc lập" },
        ["nhập vai"] = new[] { "rpg", "nhap vai" },
        ["rpg"] = new[] { "rpg" },
        ["hành động"] = new[] { "action", "hanh dong" },
        ["action"] = new[] { "action" },
        ["kinh dị"] = new[] { "horror", "kinh di" },
        ["sinh tồn"] = new[] { "survival" },
        ["chiến thuật"] = new[] { "strategy", "chien thuat" },
        ["giải đố"] = new[] { "puzzle" },
        ["bắn súng"] = new[] { "fps", "shooter" },
        ["đua xe"] = new[] { "racing" },
        ["phiêu lưu"] = new[] { "adventure" },
        ["mô phỏng"] = new[] { "simulation" },
        ["co-op"] = new[] { "co-op", "coop" }
    };
}
