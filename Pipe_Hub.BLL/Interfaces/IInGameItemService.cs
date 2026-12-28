using Pipe_Hub.BLL.Common;
using Pipe_Hub.BLL.DTOs;

namespace Pipe_Hub.BLL.Interfaces;

/// <summary>Quản lý vật phẩm trong game và ghi nhận giao dịch bán vật phẩm (Admin / Publisher sở hữu game).</summary>
public interface IInGameItemService
{
    Task<IReadOnlyList<InGameItemDto>> GetItemsAsync(int? gameId = null, bool includeDeleted = false);
    Task<Result<InGameItemDto>> CreateItemAsync(int gameId, string name, decimal price, string? description);
    Task<Result<InGameItemDto>> UpdateItemAsync(int itemId, string name, decimal price, string? description);
    Task<Result> DeleteItemAsync(int itemId);

    Task<IReadOnlyList<InGameItemSaleDto>> GetSalesAsync(DateTime? from = null, DateTime? to = null, int? gameId = null);
    Task<IReadOnlyList<InGameItemDto>> GetStoreItemsAsync(int gameId);
    Task<Result> PurchaseAsync(int itemId, decimal expectedPrice);
}
