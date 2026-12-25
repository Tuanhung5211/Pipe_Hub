using System.Text.Json;

namespace Pipe_Hub.UI.Helpers;

/// <summary>
/// Tỉ lệ đánh giá tích cực toàn thời gian trên Steam cho 30 game phổ biến nhất,
/// đọc từ Pipe_Hub.DAL/SeedData/steam-meta.json (khóa theo FrostyKey).
/// Mẫu review trong DB chỉ có tối đa 20/game nên tỉ lệ tính từ mẫu lệch xa
/// nhãn Steam thật (đa số mẫu 100% sẽ hiện "Cực kỳ tích cực", PUBG mẫu 30%);
/// có tỉ lệ này thì mức hiển thị khớp nhãn Steam. Không tìm thấy file
/// (bản publish thiếu SeedData) thì trả false và UI rơi về tỉ lệ mẫu như cũ.
/// </summary>
public static class SteamMeta
{
    private static readonly Lazy<IReadOnlyDictionary<string, double>> Ratios = new(Load);
    private static readonly Lazy<IReadOnlyDictionary<int, double>> RatiosByAppId = new(LoadByAppId);

    public static bool TryGetPositiveRatio(string? frostyKey, out double ratio)
    {
        ratio = 0;
        return !string.IsNullOrWhiteSpace(frostyKey)
            && Ratios.Value.TryGetValue(frostyKey.Trim(), out ratio);
    }

    /// <summary>
    /// Tra theo appId trích từ đường dẫn bìa ".../steam/{appId}/..." — dùng cho các DTO
    /// không có FrostyKey (GameSearchDto ở Tìm kiếm, WishlistItemDto).
    /// </summary>
    public static bool TryGetPositiveRatioForCoverPath(string? coverImagePath, out double ratio)
    {
        ratio = 0;
        if (string.IsNullOrWhiteSpace(coverImagePath)) return false;
        var parts = coverImagePath.Split(new[] { '/', '\\' }, StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < parts.Length - 1; i++)
        {
            if (parts[i].Equals("steam", StringComparison.OrdinalIgnoreCase)
                && int.TryParse(parts[i + 1], out var appId))
            {
                return RatiosByAppId.Value.TryGetValue(appId, out ratio);
            }
        }
        return false;
    }

    private static IReadOnlyDictionary<int, double> LoadByAppId()
    {
        var result = new Dictionary<int, double>();
        try
        {
            var path = FindMetaFile();
            if (path is null) return result;
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                if (prop.Value.ValueKind == JsonValueKind.Object
                    && prop.Value.TryGetProperty("appId", out var appIdProp)
                    && appIdProp.TryGetInt32(out var appId)
                    && prop.Value.TryGetProperty("positiveRatio", out var ratioProp)
                    && ratioProp.TryGetDouble(out var ratio)
                    && ratio is >= 0 and <= 1)
                {
                    result[appId] = ratio;
                }
            }
        }
        catch
        {
            // Dữ liệu phụ trợ hiển thị — không được làm hỏng khởi động UI.
        }
        return result;
    }

    private static IReadOnlyDictionary<string, double> Load()
    {
        var result = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var path = FindMetaFile();
            if (path is null) return result;
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                if (prop.Value.ValueKind == JsonValueKind.Object
                    && prop.Value.TryGetProperty("positiveRatio", out var ratioProp)
                    && ratioProp.TryGetDouble(out var ratio)
                    && ratio is >= 0 and <= 1)
                {
                    result[prop.Name] = ratio;
                }
            }
        }
        catch
        {
            // Dữ liệu phụ trợ hiển thị — không được làm hỏng khởi động UI.
        }
        return result;
    }

    private static string? FindMetaFile()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (var level = 0; level < 8 && dir is not null; level++)
        {
            var candidates = new[]
            {
                Path.Combine(dir.FullName, "Pipe_Hub.DAL", "SeedData", "steam-meta.json"),
                Path.Combine(dir.FullName, "SeedData", "steam-meta.json"),
                Path.Combine(dir.FullName, "steam-meta.json")
            };
            foreach (var candidate in candidates)
            {
                if (File.Exists(candidate)) return candidate;
            }
            dir = dir.Parent;
        }
        return null;
    }
}
