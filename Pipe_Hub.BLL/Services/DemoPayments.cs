using Microsoft.Data.SqlClient;

namespace Pipe_Hub.BLL.Services;

/// <summary>Chỉ cho phép bản trình diễn dùng LocalDB riêng. Không bật trên CSDL thật hoặc từ xa.</summary>
public sealed class DemoPayments
{
    public const string Method = "vietqr-demo";
    private DemoPayments() { }

    public static DemoPayments ForLocalDatabase(string connectionString)
    {
        var db = new SqlConnectionStringBuilder(connectionString);
        if (!db.DataSource.Equals(@"(localdb)\MSSQLLocalDB", StringComparison.OrdinalIgnoreCase) ||
            !db.InitialCatalog.Equals("PipeHubDemoDb", StringComparison.OrdinalIgnoreCase) ||
            !db.IntegratedSecurity || db.AttachDBFilename.Length != 0)
            throw new InvalidOperationException("Chế độ giả lập chỉ được phép dùng PipeHubDemoDb trên LocalDB.");
        return new DemoPayments();
    }
}
