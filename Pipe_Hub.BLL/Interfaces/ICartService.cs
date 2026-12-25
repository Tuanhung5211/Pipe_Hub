using Pipe_Hub.BLL.Common;
using Pipe_Hub.BLL.DTOs;

namespace Pipe_Hub.BLL.Interfaces;

/// <summary>Giỏ hàng dùng chung: thêm/xóa và thanh toán bằng ví hoặc VietQR.</summary>
public interface ICartService
{
    Task<Result> AddAsync(int gameId);
    Task<IReadOnlyList<CartItemDto>> GetAsync();
    Task<Result> RemoveAsync(int gameId);

    /// <summary>paymentMethod: "vietqr" hoặc "wallet".</summary>
    Task<Result<CheckoutResultDto>> CheckoutAsync(string paymentMethod, bool useWallet);
}
