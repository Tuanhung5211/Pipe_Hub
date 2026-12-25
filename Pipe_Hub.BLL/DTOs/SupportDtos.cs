namespace Pipe_Hub.BLL.DTOs;

/// <summary>Một tin nhắn trong timeline của ticket hỗ trợ.</summary>
public record SupportMessageDto
{
    public int Id { get; init; }
    public string SenderName { get; init; } = string.Empty;
    public string SenderRole { get; init; } = string.Empty;
    public string Content { get; init; } = string.Empty;
    public string? AttachmentUrl { get; init; }
    public DateTime CreatedAt { get; init; }
}

/// <summary>Ticket hỗ trợ kèm toàn bộ lịch sử trao đổi.</summary>
public record SupportTicketDto
{
    public int Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string? OrderCode { get; init; }
    public string? AttachmentUrl { get; init; }
    public string Status { get; init; } = string.Empty;
    public string Priority { get; init; } = string.Empty;
    public DateTime CreatedAt { get; init; }
    public DateTime? UpdatedAt { get; init; }
    public string UserName { get; init; } = string.Empty;
    public IReadOnlyList<SupportMessageDto> Messages { get; init; } = new List<SupportMessageDto>();
}
