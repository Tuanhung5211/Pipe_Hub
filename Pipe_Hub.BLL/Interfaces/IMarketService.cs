using Pipe_Hub.BLL.Common;
using Pipe_Hub.BLL.DTOs;

namespace Pipe_Hub.BLL.Interfaces;

public interface IMarketService
{
    Task<MarketSnapshot> ReadAsync();
    Task<Result> ListAsync(int itemId, decimal price);
    Task<Result> CancelAsync(int listingId);
    Task<Result> BuyAsync(int listingId, decimal expectedPrice);
}
