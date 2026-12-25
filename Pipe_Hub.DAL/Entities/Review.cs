using System.Collections.Generic;

namespace Pipe_Hub.DAL.Entities;

public class Review : BaseEntity
{
    public int Rating { get; set; }
    public string? Content { get; set; }
    public bool IsDeleted { get; set; } = false;

    // Steam review metadata
    public bool? IsRecommended { get; set; }
    public string? Username { get; set; }
    public string? Avatar { get; set; }
    public string? HoursOnRecord { get; set; }
    public int HelpfulCount { get; set; } = 0;
    public int FunnyCount { get; set; } = 0;
    public string? PostDate { get; set; }

    public int UserId { get; set; }
    public User User { get; set; } = null!;

    public int GameId { get; set; }
    public Game Game { get; set; } = null!;

    public ICollection<Comment> Comments { get; set; } = new List<Comment>();
}
