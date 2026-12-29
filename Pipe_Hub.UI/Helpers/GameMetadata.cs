using System.Text.Json;

namespace Pipe_Hub.UI.Helpers;

/// <summary>Danh sách ảnh và thẻ có thể bị thiếu hoặc lẫn phần tử không phải chuỗi.</summary>
internal static class GameMetadata
{
    internal static List<string> ReadStrings(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Array) return [];

            var values = new List<string>();
            foreach (var entry in document.RootElement.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.String) continue;
                var value = entry.GetString();
                if (!string.IsNullOrWhiteSpace(value)) values.Add(value);
            }
            return values;
        }
        catch (JsonException) { return []; }
    }
}
