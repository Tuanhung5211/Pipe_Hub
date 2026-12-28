using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Reports;

namespace Pipe_Hub.BLL.Interfaces;

/// <summary>
/// Xuất danh sách đơn hàng ra file báo cáo (Chương 8).
/// Mỗi định dạng (Excel, PDF) là một implementation riêng.
/// </summary>
public interface IReportBuilder
{
    /// <summary>Xuất <paramref name="data"/> ra file tại <paramref name="outputPath"/>; <paramref name="progress"/> nhận phần trăm 0..100 (T12).</summary>
    Task BuildAsync(IReadOnlyList<OrderDto> data, string outputPath, string title = "Báo cáo doanh thu", IProgress<int>? progress = null);
    Task BuildAsync(RevenueReport report, string outputPath, IProgress<int>? progress = null);
}
