using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.BLL.Reports;
using Pipe_Hub.UI.Forms.Shared;

namespace Pipe_Hub.UI.Forms.Publisher;

public class PublisherReportForm(IReportService reportService, ExcelReportBuilder excelBuilder, PdfReportBuilder pdfBuilder)
    : RevenueReportForm("Báo cáo doanh thu của tôi", true, excelBuilder, pdfBuilder)
{
    // Mỗi dòng là một game của nhà phát hành hiện tại, kể cả khi nhiều game cùng mã đơn.
    protected override async Task<List<RevenueRow>> QueryAsync(RevenueFilterDto filter) =>
        (await reportService.GetRevenueDetailsForPublisherAsync(filter)).Select(RevenueRow.FromItem).ToList();
}
