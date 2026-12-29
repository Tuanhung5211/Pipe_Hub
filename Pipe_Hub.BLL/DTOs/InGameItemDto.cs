namespace Pipe_Hub.BLL.DTOs;

public record InGameItemDto
{
    public int Id { get; init; }
    public int GameId { get; init; }
    public string GameTitle { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string? Description { get; init; }
    public decimal Price { get; init; }
    public int OwnedQuantity { get; init; }
    public bool RequiresGame { get; init; }
    public int ListedQuantity { get; init; }
    public bool IsDeleted { get; init; }
}
