namespace Pipe_Hub.BLL.DTOs;

public record BuildDto
{
    public int Id { get; init; }
    public int GameId { get; init; }
    public string GameTitle { get; init; } = string.Empty;
    public string Version { get; init; } = string.Empty;
    public string Channel { get; init; } = string.Empty;
    public string? PatchNotes { get; init; }
    public string? PackageName { get; init; }
    public long? PackageBytes { get; init; }
    public string? FilePath { get; init; }
    public DateTime? SubmittedAt { get; init; }
    public DateTime? ApprovedAt { get; init; }
    public DateTime? ScheduledAt { get; init; }
    public string? Rejection { get; init; }
    public string? PackageHash { get; init; }
    public string? Publisher { get; init; }
    public bool PendingReview => SubmittedAt.HasValue && ApprovedAt == null && Rejection == null;
    public DateTime? ReleasedAt { get; init; }
    public DateTime? UpdatedAt { get; init; }
    public DateTime CreatedAt { get; init; }
}
