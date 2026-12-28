using System.Collections.Generic;

namespace Pipe_Hub.DAL.Entities;

/// <summary>Vật phẩm bán trong game (skin, item, DLC nội dung…) do Publisher/Admin quản lý.</summary>
public class InGameItem : BaseEntity
{
    public int GameId { get; set; }
    public Game Game { get; set; } = null!;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public bool IsDeleted { get; set; }
    public ICollection<InGameItemSale> Sales { get; set; } = new List<InGameItemSale>();
}
