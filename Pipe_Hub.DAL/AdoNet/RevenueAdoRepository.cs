using Microsoft.Data.SqlClient;

namespace Pipe_Hub.DAL.AdoNet;

/// <summary>
/// Đối chiếu EF Core: tính doanh thu 12 tháng gần nhất bằng ADO.NET thuần.
/// </summary>
public class RevenueAdoRepository : IRevenueAdoRepository
{
    private readonly string _connectionString;

    public RevenueAdoRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<List<(int Year, int Month, decimal TotalRevenue)>> GetRevenueByMonthAsync(int months = 12)
    {
        var result = new List<(int Year, int Month, decimal TotalRevenue)>();

        // Bao gồm cả doanh thu bán game (Orders Completed) và bán vật phẩm trong game (InGameItemSales)
        // để đối chiếu khớp với EF Core ReportService.GetRevenueByMonthAsync.
        const string sql = @"
            SELECT TOP (@Months)
                YEAR(LocalTime) AS [Year],
                MONTH(LocalTime) AS [Month],
                SUM(Amount) AS [TotalRevenue]
            FROM (
                SELECT CreatedAt, TotalAmount AS Amount FROM Orders WHERE Status = 1 /* Completed */
                UNION ALL
                SELECT SoldAt, UnitPrice * Quantity AS Amount FROM InGameItemSales
            ) AS s
            CROSS APPLY (VALUES (s.CreatedAt AT TIME ZONE 'UTC' AT TIME ZONE @Zone)) AS localDate(LocalTime)
            GROUP BY YEAR(LocalTime), MONTH(LocalTime)
            ORDER BY [Year] DESC, [Month] DESC;";

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@Months", months);
        command.Parameters.AddWithValue("@Zone", TimeZoneInfo.Local.Id);

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var year = reader.GetInt32(0);
            var month = reader.GetInt32(1);
            var total = reader.GetDecimal(2);
            result.Add((year, month, total));
        }

        return result;
    }
}
