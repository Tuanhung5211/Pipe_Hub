namespace Pipe_Hub.BLL.DTOs;

/// <summary>Dòng giỏ hàng hiển thị lên DataGridView.</summary>
public record CartItemDto
{
    public int GameId { get; init; }
    public string Title { get; init; } = string.Empty;
    public decimal UnitPrice { get; init; }
    public string? CoverImagePath { get; init; }
}

/// <summary>Kết quả thanh toán giỏ hàng (ví hoặc VietQR).</summary>
public record CheckoutResultDto
{
    public bool Success { get; init; }
    public string Message { get; init; } = string.Empty;
    public string OrderCode { get; init; } = string.Empty;
    public decimal Total { get; init; }
    /// <summary>Số tiền thanh toán bằng ví (với wallet = Total).</summary>
    public decimal WalletApplied { get; init; }
    /// <summary>Số tiền còn lại cần chuyển khoản (với wallet = 0).</summary>
    public decimal Remaining { get; init; }
    public string PaymentMethod { get; init; } = string.Empty;
    /// <summary>True nếu đơn hoàn tất ngay (wallet), false nếu chờ thanh toán (VietQR).</summary>
    public bool IsCompleted { get; init; }
}
