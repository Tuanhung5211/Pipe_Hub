using System;

namespace Pipe_Hub.DAL.Entities;

public class CartItem : BaseEntity
{
    public int UserId { get; set; }
    public int GameId { get; set; }
    public int Quantity { get; set; } = 1;
    public decimal UnitPrice { get; set; }

    public User User { get; set; } = null!;
    public Game Game { get; set; } = null!;
}
