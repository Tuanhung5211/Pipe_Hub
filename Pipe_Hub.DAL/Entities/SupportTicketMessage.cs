using System;

namespace Pipe_Hub.DAL.Entities;

public class SupportTicketMessage : BaseEntity
{
    public int TicketId { get; set; }
    public int SenderId { get; set; }
    public string SenderRole { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string? AttachmentUrl { get; set; }

    public SupportTicket Ticket { get; set; } = null!;
}
