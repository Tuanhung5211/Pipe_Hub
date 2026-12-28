namespace Pipe_Hub.BLL.DTOs;

public record InGameItemSaleDto
{
    public int Id { get; init; }
    public int InGameItemId { get; init; }
    public string ItemName { get; init; } = string.Empty;
    public int GameId { get; init; }
    public string GameTitle { get; init; } = string.Empty;
    public string BuyerUsername { get; init; } = string.Empty;
    public int Quantity { get; init; }
    public decimal UnitPrice { get; init; }
    public decimal Subtotal => Quantity * UnitPrice;
    public DateTime SoldAt { get; init; }
}
