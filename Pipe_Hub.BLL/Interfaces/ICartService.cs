using Pipe_Hub.BLL.Common;
using Pipe_Hub.BLL.DTOs;

namespace Pipe_Hub.BLL.Interfaces;

/// <summary>Giỏ hàng dùng chung: thêm/xóa và thanh toán bằng ví hoặc VietQR.</summary>
public interface ICartService
{
    bool DemoPaymentsEnabled { get; }
    Task<Result> AddAsync(int gameId);
    Task<IReadOnlyList<CartItemDto>> GetAsync();
    Task<Result> RemoveAsync(int gameId);

    /// <summary>Ví, VietQR chờ đối soát hoặc VietQR giả lập trên CSDL demo tách riêng.</summary>
    Task<Result<CheckoutResultDto>> CheckoutAsync(string paymentMethod, bool useWallet,
        IReadOnlyList<CartItemDto>? expectedItems = null);
}
