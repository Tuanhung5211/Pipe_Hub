namespace Pipe_Hub.DAL.Entities;

/// <summary>Mỗi tin giữ một đơn vị. Khi đóng, có người mua là đã bán, ngược lại là đã hủy.</summary>
public sealed class MarketListing : BaseEntity
{
    public int ItemId { get; set; }
    public InGameItem Item { get; set; } = null!;
    public int SellerId { get; set; }
    public User Seller { get; set; } = null!;
    public int? BuyerId { get; set; }
    public User? Buyer { get; set; }
    public decimal Price { get; set; }
    public DateTime? ClosedAt { get; set; }
}
