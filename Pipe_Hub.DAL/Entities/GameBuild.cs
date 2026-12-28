using System;
using Pipe_Hub.DAL.Enums;

namespace Pipe_Hub.DAL.Entities;

public class GameBuild : BaseEntity
{
    public string Version { get; set; } = string.Empty;
    public BuildChannel Channel { get; set; } = BuildChannel.Stable;
    public string? PatchNotes { get; set; }
    public string? FilePath { get; set; }
    public string? PackageName { get; set; }
    public long? PackageBytes { get; set; }
    public string? PackageHash { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public DateTime? ScheduledAt { get; set; }
    [System.ComponentModel.DataAnnotations.MaxLength(300)]
    public string? Rejection { get; set; }
    public DateTime? ReleasedAt { get; set; }

    public int GameId { get; set; }
    public Game Game { get; set; } = null!;
}
