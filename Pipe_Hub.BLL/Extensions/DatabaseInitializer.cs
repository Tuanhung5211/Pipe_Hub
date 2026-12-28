using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pipe_Hub.DAL.Data;
using Pipe_Hub.BLL.Services;
using Pipe_Hub.DAL.Entities;
using Pipe_Hub.DAL.Enums;

namespace Pipe_Hub.BLL.Extensions;

public static class DatabaseInitializer
{
    public static void MigrateAndSeed(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var factory = scope.ServiceProvider
            .GetRequiredService<IDbContextFactory<PipeHubDbContext>>();
        using var db = factory.CreateDbContext();

        // Apply migration chưa apply (nếu đã apply → bỏ qua)
        db.Database.Migrate();

        // Seed data (idempotent — chạy lại không tạo trùng)
        DbSeeder.SeedAsync(db).GetAwaiter().GetResult();

        // Nhà phát hành gốc cũng có thể mua game. Giữ nguyên mọi ví đã có.
        var missing = db.Users.Where(u => u.Role.Name == "Publisher" && !u.CanPublish
            && u.DeletedAt == null && u.Wallet == null).Select(u => u.Id).ToList();
        foreach (int id in missing) db.Wallets.Add(new Wallet { UserId = id });

        // Chỉ thêm danh mục mẫu vào bản demo, không tạo giao dịch hoặc doanh thu mẫu.
        if (services.GetService<DemoPayments>() != null && !db.InGameItems.Any())
        {
            var ids = db.OrderItems.Where(i => i.Order.User.Username == "player1"
                && i.Order.Status == OrderStatus.Completed && i.Game.Status == GameStatus.Approved && !i.Game.IsDeleted)
                .Select(i => i.GameId).Distinct().ToList();
            foreach (var id in ids)
            {
                db.InGameItems.Add(new InGameItem { GameId = id, Name = "Khung ảnh Băng giá", Price = 12500, Description = "Khung trang trí nhân vật · Bản demo" });
                db.InGameItems.Add(new InGameItem { GameId = id, Name = "Huy hiệu Thám hiểm", Price = 20000, Description = "Vật phẩm sưu tầm · Bản demo" });
            }
        }
        db.SaveChanges();
    }
}
