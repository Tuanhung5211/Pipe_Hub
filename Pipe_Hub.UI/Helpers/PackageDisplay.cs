using Pipe_Hub.BLL.DTOs;

namespace Pipe_Hub.UI.Helpers;

internal static class PackageDisplay
{
    internal static string Size(long bytes) => bytes switch
    {
        < 0 => "Chưa rõ",
        < 1024 => $"{bytes:N0} byte",
        < 1048576 => $"{bytes / 1024d:N1} KiB",
        _ => $"{bytes / 1048576d:N1} MiB"
    };

    internal static string Time(DateTime utc) =>
        $"{DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime():dd/MM/yyyy HH:mm}";

    internal static string FileSummary(BuildDto build)
    {
        if (build.PackageHash == null && build.PackageName == null && build.PackageBytes == null)
            return "Chỉ ghi chú · Giữ nguyên bộ cài hiện tại";
        var size = build.PackageBytes is long bytes ? Size(bytes) : "Chưa rõ dung lượng";
        return $"{build.PackageName ?? "Chưa có tên tệp"}   ·   {size}";
    }

    internal static string Details(BuildDto build, string? gameFeedback = null)
    {
        var lines = new List<string>();
        if (!string.IsNullOrWhiteSpace(gameFeedback)) lines.Add($"Phản hồi về game   ·   {gameFeedback}");
        if (!string.IsNullOrWhiteSpace(build.Rejection)) lines.Add($"Lý do từ chối bộ cài   ·   {build.Rejection}");
        lines.Add(FileSummary(build));
        var dates = new List<string>();
        if (build.SubmittedAt is DateTime sent) dates.Add($"Đã gửi {Time(sent)}");
        if (build.ApprovedAt is DateTime approved) dates.Add($"Đã duyệt {Time(approved)}");
        if (build.ScheduledAt is DateTime scheduled) dates.Add($"Hẹn giờ {Time(scheduled)}");
        if (build.ReleasedAt is DateTime released && build.Channel == "Stable") dates.Add($"Phát hành {Time(released)}");
        if (dates.Count > 0) lines.Add(string.Join("    ·    ", dates));
        if (!string.IsNullOrWhiteSpace(build.PackageHash)) lines.Add($"SHA-256    {build.PackageHash}");
        lines.Add(string.IsNullOrWhiteSpace(build.PatchNotes) ? "Chưa có ghi chú cập nhật." : build.PatchNotes);
        return string.Join(Environment.NewLine, lines);
    }
}
