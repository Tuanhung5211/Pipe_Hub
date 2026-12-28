namespace Pipe_Hub.DAL.Entities;

/// <summary>Giao dịch bán vật phẩm trong game (nguồn doanh thu thứ hai ngoài bán game).</summary>
public class InGameItemSale : BaseEntity
{
    public int InGameItemId { get; set; }
    public InGameItem Item { get; set; } = null!;
    public int BuyerUserId { get; set; }
    public User Buyer { get; set; } = null!;
    public int Quantity { get; set; } = 1;
    public decimal UnitPrice { get; set; }
    public DateTime SoldAt { get; set; }
}
