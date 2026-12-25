using System;

namespace Pipe_Hub.DAL.Entities;

public class ReviewVote : BaseEntity
{
    public int ReviewId { get; set; }
    public int? UserId { get; set; }
    public string? GuestToken { get; set; }
    public string VoteType { get; set; } = string.Empty;

    public Review Review { get; set; } = null!;
}
