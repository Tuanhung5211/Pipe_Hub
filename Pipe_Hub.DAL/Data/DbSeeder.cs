using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Pipe_Hub.DAL.Entities;
using Pipe_Hub.DAL.Enums;

namespace Pipe_Hub.DAL.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(PipeHubDbContext context)
    {
        // Core seed chỉ chạy khi DB chưa có roles (transaction all-or-nothing).
        if (!await context.Roles.AnyAsync())
        {
            await SeedCoreAsync(context);
        }

        // Block Steam/Frosty độc lập — vẫn chạy khi roles đã tồn tại.
        await SeedSteamDataAsync(context);
    }

    private static async Task SeedCoreAsync(PipeHubDbContext context)
    {
        var now = DateTime.UtcNow;

        // BỌC TRANSACTION — nếu lỗi bất kỳ chỗ nào → rollback toàn bộ
        await using var transaction = await context.Database.BeginTransactionAsync();
        try
        {
            // ===== 1. ROLES =====
            var roleAdmin = new Role { Name = "Admin", Description = "Quản trị viên hệ thống" };
            var rolePublisher = new Role { Name = "Publisher", Description = "Nhà phát hành game" };
            var rolePlayer = new Role { Name = "Player", Description = "Người chơi" };
            context.Roles.AddRange(roleAdmin, rolePublisher, rolePlayer);
            await context.SaveChangesAsync();

            // ===== 2. USERS =====
            var adminPasswordHash = BCrypt.Net.BCrypt.HashPassword("123456"); // FINAL2: mật khẩu admin demo đổi thành 123456
            var userPasswordHash = BCrypt.Net.BCrypt.HashPassword("123456"); // FINAL2: mọi tài khoản demo dùng mật khẩu 123456

            var admin = new User { Username = "admin", Email = "admin@pipehub.local", PasswordHash = adminPasswordHash, FullName = "System Administrator", RoleId = roleAdmin.Id, IsActive = true, Country = "Vietnam" };
            var pub1 = new User { Username = "publisher1", Email = "pub1@pipehub.local", PasswordHash = userPasswordHash, FullName = "Nhà phát hành Alpha", RoleId = rolePublisher.Id, IsActive = true, Country = "Vietnam" };
            var pub2 = new User { Username = "publisher2", Email = "pub2@pipehub.local", PasswordHash = userPasswordHash, FullName = "Nhà phát hành Beta", RoleId = rolePublisher.Id, IsActive = true, Country = "Japan" };
            var player1 = new User { Username = "player1", Email = "player1@pipehub.local", PasswordHash = userPasswordHash, FullName = "Người chơi Một", RoleId = rolePlayer.Id, IsActive = true, Country = "Vietnam" };
            var player2 = new User { Username = "player2", Email = "player2@pipehub.local", PasswordHash = userPasswordHash, FullName = "Người chơi Hai", RoleId = rolePlayer.Id, IsActive = true, Country = "Vietnam" };
            var player3 = new User { Username = "player3", Email = "player3@pipehub.local", PasswordHash = userPasswordHash, FullName = "Người chơi Ba", RoleId = rolePlayer.Id, IsActive = true, Country = "United States" };

            context.Users.AddRange(admin, pub1, pub2, player1, player2, player3);
            await context.SaveChangesAsync();

            // ===== 3. WALLETS (Balance ban đầu = số tiền nạp đầu) =====
            var wallet1 = new Wallet { UserId = player1.Id, Balance = 500_000m };
            var wallet2 = new Wallet { UserId = player2.Id, Balance = 300_000m };
            var wallet3 = new Wallet { UserId = player3.Id, Balance = 1_000_000m };
            context.Wallets.AddRange(wallet1, wallet2, wallet3);
            await context.SaveChangesAsync();

            // ===== 4. GENRES / TAGS / LANGUAGES =====
            var genres = new[]
            {
                new Genre { Name = "Action", Description = "Hành động" },
                new Genre { Name = "RPG", Description = "Nhập vai" },
                new Genre { Name = "Strategy", Description = "Chiến thuật" },
                new Genre { Name = "Sports", Description = "Thể thao" }
            };
            var tags = new[]
            {
                new Tag { Name = "Singleplayer" },
                new Tag { Name = "Multiplayer" },
                new Tag { Name = "OpenWorld" },
                new Tag { Name = "Indie" }
            };
            var languages = new[]
            {
                new Language { Name = "English", Code = "en" },
                new Language { Name = "Vietnamese", Code = "vi" },
                new Language { Name = "Chinese", Code = "zh" },
                new Language { Name = "Japanese", Code = "ja" }
            };
            context.Genres.AddRange(genres);
            context.Tags.AddRange(tags);
            context.Languages.AddRange(languages);
            await context.SaveChangesAsync();

            // ===== 5. GAMES =====
            var games = new List<Game>
            {
                new Game { Title = "Sky Adventure", Description = "Game phiêu lưu trên không", Price = 199_000m, Status = GameStatus.Approved, PublisherId = pub1.Id, IsDeleted = false },
                new Game { Title = "Dungeon Master", Description = "RPG trong hầm ngục", Price = 299_000m, SalePrice = 199_000m, SaleStartAt = now.AddDays(-60), SaleEndAt = now.AddDays(5), Status = GameStatus.Approved, PublisherId = pub1.Id, IsDeleted = false },
                new Game { Title = "Cyber Racer", Description = "Đua xe tương lai", Price = 249_000m, Status = GameStatus.Approved, PublisherId = pub2.Id, IsDeleted = false },
                new Game { Title = "Kingdom Builder", Description = "Xây dựng vương quốc", Price = 349_000m, Status = GameStatus.Approved, PublisherId = pub2.Id, IsDeleted = false },
                new Game { Title = "Pixel Warrior", Description = "Game indie pixel", Price = 99_000m, Status = GameStatus.Approved, PublisherId = pub1.Id, IsDeleted = false },
                new Game { Title = "Space Explorer", Description = "Khám phá vũ trụ", Price = 399_000m, Status = GameStatus.Pending, PublisherId = pub2.Id, IsDeleted = false }
            };
            context.Games.AddRange(games);
            await context.SaveChangesAsync();

            // Gán N-N
            games[0].Genres.Add(genres[0]); games[0].Tags.Add(tags[2]); games[0].Languages.Add(languages[0]); games[0].Languages.Add(languages[1]);
            games[1].Genres.Add(genres[1]); games[1].Tags.Add(tags[0]); games[1].Languages.Add(languages[0]);
            games[2].Genres.Add(genres[0]); games[2].Tags.Add(tags[1]); games[2].Languages.Add(languages[0]);
            games[3].Genres.Add(genres[2]); games[3].Tags.Add(tags[0]); games[3].Languages.Add(languages[0]);
            games[4].Genres.Add(genres[0]); games[4].Tags.Add(tags[3]); games[4].Languages.Add(languages[1]);
            await context.SaveChangesAsync();

            // ===== 6. GAME BUILDS =====
            var builds = new List<GameBuild>
            {
                new GameBuild { GameId = games[0].Id, Version = "1.0.0", Channel = BuildChannel.Stable, PatchNotes = "Initial release", ReleasedAt = now.AddDays(-80) },
                new GameBuild { GameId = games[0].Id, Version = "1.1.0-beta", Channel = BuildChannel.Beta, PatchNotes = "Beta build", ReleasedAt = now.AddDays(-40) },
                new GameBuild { GameId = games[1].Id, Version = "1.0.0", Channel = BuildChannel.Stable, ReleasedAt = now.AddDays(-70) },
                new GameBuild { GameId = games[2].Id, Version = "1.0.0", Channel = BuildChannel.Stable, ReleasedAt = now.AddDays(-65) },
                new GameBuild { GameId = games[3].Id, Version = "1.0.0", Channel = BuildChannel.Stable, ReleasedAt = now.AddDays(-30) },
                new GameBuild { GameId = games[4].Id, Version = "1.0.0", Channel = BuildChannel.Stable, ReleasedAt = now.AddDays(-25) }
            };
            context.GameBuilds.AddRange(builds);
            await context.SaveChangesAsync();

            // ===== 7. GAME KEYS (25 key Available) =====
            var keys = new List<GameKey>();
            var rng = new Random(42);
            foreach (var game in games.Where(g => g.Status == GameStatus.Approved))
            {
                for (int i = 0; i < 5; i++)
                {
                    keys.Add(new GameKey
                    {
                        Key = $"{game.Title.Replace(" ", "").ToUpper()}-{rng.Next(100000, 999999)}",
                        Status = KeyStatus.Available,
                        GameId = game.Id
                    });
                }
            }
            context.GameKeys.AddRange(keys);
            await context.SaveChangesAsync();

            // ===== 8. TOPUP BAN ĐẦU (đồng bộ với Balance ban đầu, rải -180/-150/-120 ngày) =====
            var topUpDate1 = now.AddDays(-180);
            var topUpDate2 = now.AddDays(-150);
            var topUpDate3 = now.AddDays(-120);
            context.Transactions.Add(new Transaction
            {
                UserId = player1.Id, WalletId = wallet1.Id, Amount = 500_000m,
                Type = TransactionType.TopUp, Status = TransactionStatus.Success,
                Description = "Nạp ví lần đầu", CreatedAt = topUpDate1
            });
            context.Transactions.Add(new Transaction
            {
                UserId = player2.Id, WalletId = wallet2.Id, Amount = 300_000m,
                Type = TransactionType.TopUp, Status = TransactionStatus.Success,
                Description = "Nạp ví lần đầu", CreatedAt = topUpDate2
            });
            context.Transactions.Add(new Transaction
            {
                UserId = player3.Id, WalletId = wallet3.Id, Amount = 1_000_000m,
                Type = TransactionType.TopUp, Status = TransactionStatus.Success,
                Description = "Nạp ví lần đầu", CreatedAt = topUpDate3
            });
            await context.SaveChangesAsync();

            // ===== 9. ĐƠN ORD-2026-0001 (player1, Sky Adventure, -150 ngày) =====
            var order1Date = now.AddDays(-150);
            var order1 = new Order
            {
                OrderCode = "ORD-2026-0001", UserId = player1.Id, TotalAmount = 199_000m,
                Status = OrderStatus.Completed, Note = "Mua Sky Adventure", CreatedAt = order1Date
            };
            context.Orders.Add(order1);
            await context.SaveChangesAsync();

            context.OrderItems.Add(new OrderItem
            {
                OrderId = order1.Id, GameId = games[0].Id, Quantity = 1,
                UnitPrice = 199_000m, CreatedAt = order1Date
            });

            var keyForOrder1 = keys.First(k => k.GameId == games[0].Id);
            keyForOrder1.Status = KeyStatus.Activated;
            keyForOrder1.OrderId = order1.Id;
            keyForOrder1.ActivatedAt = order1Date.AddHours(1);

            wallet1.Balance = 301_000m; // 500k - 199k
            context.Transactions.Add(new Transaction
            {
                UserId = player1.Id, WalletId = wallet1.Id, Amount = -199_000m,
                Type = TransactionType.Purchase, Status = TransactionStatus.Success,
                Description = "Mua game Sky Adventure - đơn ORD-2026-0001", CreatedAt = order1Date
            });
            await context.SaveChangesAsync();

            // ===== 10. ĐƠN ORD-2026-0002 (player2, Dungeon Master sale, -45 ngày) =====
            var order2Date = now.AddDays(-45);
            var order2 = new Order
            {
                OrderCode = "ORD-2026-0002", UserId = player2.Id, TotalAmount = 199_000m,
                Status = OrderStatus.Completed, Note = "Mua Dungeon Master (sale)", CreatedAt = order2Date
            };
            context.Orders.Add(order2);
            await context.SaveChangesAsync();

            context.OrderItems.Add(new OrderItem
            {
                OrderId = order2.Id, GameId = games[1].Id, Quantity = 1,
                UnitPrice = 199_000m, CreatedAt = order2Date
            });

            var keyForOrder2 = keys.First(k => k.GameId == games[1].Id);
            keyForOrder2.Status = KeyStatus.Activated;
            keyForOrder2.OrderId = order2.Id;
            keyForOrder2.ActivatedAt = order2Date.AddHours(1);

            wallet2.Balance = 101_000m; // 300k - 199k
            context.Transactions.Add(new Transaction
            {
                UserId = player2.Id, WalletId = wallet2.Id, Amount = -199_000m,
                Type = TransactionType.Purchase, Status = TransactionStatus.Success,
                Description = "Mua game Dungeon Master - đơn ORD-2026-0002", CreatedAt = order2Date
            });
            await context.SaveChangesAsync();

            // ===== 11. 3 ĐƠN CỦA PLAYER3 =====
            var player3Orders = new[]
            {
                (Code: "ORD-2026-0003", Game: games[2], Price: 249_000m, DaysAgo: 90),
                (Code: "ORD-2026-0004", Game: games[3], Price: 349_000m, DaysAgo: 60),
                (Code: "ORD-2026-0005", Game: games[4], Price: 99_000m, DaysAgo: 15)
            };

            foreach (var (Code, Game, Price, DaysAgo) in player3Orders)
            {
                var orderDate = now.AddDays(-DaysAgo);
                var order = new Order
                {
                    OrderCode = Code, UserId = player3.Id, TotalAmount = Price,
                    Status = OrderStatus.Completed, Note = $"Mua {Game.Title}", CreatedAt = orderDate
                };
                context.Orders.Add(order);
                await context.SaveChangesAsync();

                context.OrderItems.Add(new OrderItem
                {
                    OrderId = order.Id, GameId = Game.Id, Quantity = 1,
                    UnitPrice = Price, CreatedAt = orderDate
                });

                var keyForOrder = keys.First(k => k.GameId == Game.Id && k.OrderId == null);
                keyForOrder.Status = KeyStatus.Activated;
                keyForOrder.OrderId = order.Id;
                keyForOrder.ActivatedAt = orderDate.AddHours(1);

                context.Transactions.Add(new Transaction
                {
                    UserId = player3.Id, WalletId = wallet3.Id, Amount = -Price,
                    Type = TransactionType.Purchase, Status = TransactionStatus.Success,
                    Description = $"Mua game {Game.Title} - đơn {Code}", CreatedAt = orderDate
                });
                await context.SaveChangesAsync();
            }

            // Balance cuối wallet3 = 1M + 500k(top-up duyệt) - 249k - 349k - 99k = 803k
            wallet3.Balance = 803_000m;

            // ===== 12. TOPUP REQUESTS (2 pending + 1 approved) =====
            var approvedTopUpDate = now.AddDays(-3);
            context.TopUpRequests.AddRange(
                new TopUpRequest { UserId = player1.Id, Amount = 100_000m, Status = TopUpStatus.Pending, PaymentMethod = "VNPay", PaymentReference = "VNP-2026-001" },
                new TopUpRequest { UserId = player2.Id, Amount = 200_000m, Status = TopUpStatus.Pending, PaymentMethod = "MoMo", PaymentReference = "MOMO-2026-001" },
                new TopUpRequest { UserId = player3.Id, Amount = 500_000m, Status = TopUpStatus.Approved, PaymentMethod = "VNPay", PaymentReference = "VNP-2026-000", ApprovedAt = approvedTopUpDate }
            );
            await context.SaveChangesAsync();

            // Transaction TopUp cho yêu cầu đã duyệt của player3
            context.Transactions.Add(new Transaction
            {
                UserId = player3.Id, WalletId = wallet3.Id, Amount = 500_000m,
                Type = TransactionType.TopUp, Status = TransactionStatus.Success,
                Description = "Nạp ví VNP-2026-000", CreatedAt = approvedTopUpDate
            });
            await context.SaveChangesAsync();

            // ===== 13. SYSTEM CONFIG =====
            context.SystemConfigs.AddRange(
                new SystemConfig { Key = "CommissionRate", Value = "0.3", Description = "Hoa hồng sàn (30%)" },
                new SystemConfig { Key = "MinTopUpAmount", Value = "10000", Description = "Số tiền nạp tối thiểu" },
                new SystemConfig { Key = "MaxTopUpAmount", Value = "50000000", Description = "Số tiền nạp tối đa" },
                new SystemConfig { Key = "SiteName", Value = "Pipe Hub", Description = "Tên hệ thống" }
            );
            await context.SaveChangesAsync();

            // ===== 14. PLAY SESSIONS (7 ngày cho Dashboard CCU) =====
            var sessions = new List<PlaySession>();
            for (int d = 0; d < 7; d++)
            {
                sessions.Add(new PlaySession { UserId = player1.Id, GameId = games[0].Id, StartedAt = now.AddDays(-d).AddHours(-2), EndedAt = now.AddDays(-d), DurationMinutes = 120 });
                if (d < 3)
                {
                    sessions.Add(new PlaySession { UserId = player2.Id, GameId = games[1].Id, StartedAt = now.AddDays(-d).AddHours(-3), EndedAt = now.AddDays(-d).AddHours(-1), DurationMinutes = 120 });
                }
            }
            context.PlaySessions.AddRange(sessions);
            await context.SaveChangesAsync();

            // ===== 15. WISHLISTS =====
            context.Wishlists.AddRange(
                new Wishlist { UserId = player1.Id, GameId = games[2].Id },
                new Wishlist { UserId = player1.Id, GameId = games[3].Id },
                new Wishlist { UserId = player2.Id, GameId = games[3].Id }
            );
            await context.SaveChangesAsync();

            // ===== 16. ACHIEVEMENTS + USER ACHIEVEMENTS =====
            var achievements = new[]
            {
                new Achievement { GameId = games[0].Id, Name = "First Flight", Description = "Hoàn thành màn đầu tiên" },
                new Achievement { GameId = games[0].Id, Name = "Sky Master", Description = "Hoàn thành toàn bộ game" },
                new Achievement { GameId = games[1].Id, Name = "Dungeon Slayer", Description = "Đánh bại trùm cuối" }
            };
            context.Achievements.AddRange(achievements);
            await context.SaveChangesAsync();

            context.UserAchievements.AddRange(
                new UserAchievement { UserId = player1.Id, AchievementId = achievements[0].Id },
                new UserAchievement { UserId = player1.Id, AchievementId = achievements[1].Id },
                new UserAchievement { UserId = player2.Id, AchievementId = achievements[2].Id }
            );
            await context.SaveChangesAsync();

            // ===== 17. REVIEWS (chỉ player đã mua mới review) =====
            context.Reviews.AddRange(
                new Review { UserId = player1.Id, GameId = games[0].Id, Rating = 5, Content = "Game rất hay!" },
                new Review { UserId = player2.Id, GameId = games[1].Id, Rating = 5, Content = "RPG đỉnh cao" },
                new Review { UserId = player3.Id, GameId = games[2].Id, Rating = 4, Content = "Đua rất đã tay" }
            );
            await context.SaveChangesAsync();

            // ===== COMMIT TRANSACTION =====
            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    /// <summary>DB cũ đã seed game trước khi có cột TrailerUrl: bổ sung trailer theo FrostyKey để hover xem được.</summary>
    private static async Task BackfillTrailerUrlsAsync(PipeHubDbContext context)
    {
        var samplesPath = FindSeedFile("steam-samples.json");
        if (samplesPath is null) return;

        try
        {
            // Giá Steam seed có game để dạng USD (VD HELLDIVERS 2 = 40) thay vì VND — chuẩn hoá về VND.
            var smallPriced = await context.Games
                .Where(g => g.FrostyKey != null && g.Price > 0 && g.Price < 1000)
                .ToListAsync();
            foreach (var priced in smallPriced)
            {
                priced.Price *= 25000m;
                if (priced.SalePrice.HasValue && priced.SalePrice.Value > 0 && priced.SalePrice.Value < 1000)
                    priced.SalePrice *= 25000m;
            }
            if (smallPriced.Count > 0) await context.SaveChangesAsync();

            using var doc = JsonDocument.Parse(File.ReadAllText(samplesPath));
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return;

            var trailerByKey = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                var key = GetStringProp(item, "key", "frostyKey", "appKey");
                var trailer = GetStringProp(item, "trailer", "trailerUrl");
                if (!string.IsNullOrWhiteSpace(key) && !string.IsNullOrWhiteSpace(trailer))
                    trailerByKey[key.Trim()] = trailer.Trim();
            }

            var missing = await context.Games
                .Where(g => g.FrostyKey != null && (g.TrailerUrl == null || g.TrailerUrl == ""))
                .ToListAsync();

            var changed = false;
            foreach (var game in missing)
            {
                if (game.FrostyKey is not null && trailerByKey.TryGetValue(game.FrostyKey, out var trailer))
                {
                    game.TrailerUrl = Truncate(trailer, 500);
                    changed = true;
                }
            }

            if (changed) await context.SaveChangesAsync();
        }
        catch
        {
            // Bổ sung trailer là dữ liệu phụ trợ — không được làm hỏng khởi động app.
        }
    }

    /// <summary>
    /// Bổ sung thông tin cho game seed mẫu (không có FrostyKey, không có nguồn dữ liệu Steam):
    /// - SystemRequirementsJson dùng lại hàm cấu hình demo có sẵn của DbSeeder;
    /// - CapsuleTagsJson lấy từ Tags/Genres đã gắn trong DB.
    /// Không bịa Ngày phát hành / Nền tảng / ảnh bìa / ảnh chụp / trailer — những ô này
    /// vẫn để trống cho tới khi có nguồn thật (UI tự ẩn dòng thiếu).
    /// Idempotent: chỉ điền ô đang trống.
    /// </summary>
    private static async Task BackfillCoreGameMetadataAsync(PipeHubDbContext context)
    {
        var games = await context.Games
            .AsSplitQuery()
            .Include(g => g.Tags)
            .Include(g => g.Genres)
            .Where(g => g.FrostyKey == null
                && (g.SystemRequirementsJson == null || g.SystemRequirementsJson == ""
                    || g.CapsuleTagsJson == null || g.CapsuleTagsJson == ""))
            .ToListAsync();

        var changed = false;
        foreach (var game in games)
        {
            if (string.IsNullOrWhiteSpace(game.SystemRequirementsJson))
            {
                game.SystemRequirementsJson = BuildSyntheticRequirementsJson(game);
                changed = true;
            }
            if (string.IsNullOrWhiteSpace(game.CapsuleTagsJson))
            {
                var tags = game.Tags.Select(t => t.Name)
                    .Concat(game.Genres.Select(gr => gr.Name))
                    .Where(n => !string.IsNullOrWhiteSpace(n))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                if (tags.Count > 0)
                {
                    game.CapsuleTagsJson = JsonSerializer.Serialize(tags);
                    changed = true;
                }
            }
        }
        if (changed) await context.SaveChangesAsync();
    }

    /// <summary>
    /// Đợt B: bổ sung Ngày phát hành + Nền tảng theo FrostyKey từ steam-samples.json cho DB đã seed
    /// trước khi có hai cột này. Idempotent — chỉ điền ô còn trống; game không có trong file mẫu giữ nguyên
    /// (UI ẩn dòng thông tin đó thay vì bịa dữ liệu).
    /// </summary>
    private static async Task BackfillReleasePlatformAsync(PipeHubDbContext context)
    {
        var samplesPath = FindSeedFile("steam-samples.json");
        if (samplesPath is null) return;

        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(samplesPath));
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return;

            var byKey = new Dictionary<string, (string? Release, string? Platform)>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                var key = GetStringProp(item, "key", "frostyKey", "appKey");
                if (string.IsNullOrWhiteSpace(key)) continue;
                byKey[key.Trim()] = (
                    Truncate(GetStringProp(item, "releaseDate"), 100),
                    Truncate(GetStringProp(item, "platform"), 100));
            }

            var missing = await context.Games
                .Where(g => g.FrostyKey != null && (g.ReleaseDate == null || g.ReleaseDate == "" || g.Platform == null || g.Platform == ""))
                .ToListAsync();

            var changed = false;
            foreach (var game in missing)
            {
                if (game.FrostyKey is null || !byKey.TryGetValue(game.FrostyKey, out var meta)) continue;
                if (string.IsNullOrWhiteSpace(game.ReleaseDate) && !string.IsNullOrWhiteSpace(meta.Release))
                {
                    game.ReleaseDate = meta.Release;
                    changed = true;
                }
                if (string.IsNullOrWhiteSpace(game.Platform) && !string.IsNullOrWhiteSpace(meta.Platform))
                {
                    game.Platform = meta.Platform;
                    changed = true;
                }
            }

            if (changed) await context.SaveChangesAsync();
        }
        catch
        {
            // Dữ liệu phụ trợ — không được làm hỏng khởi động app.
        }
    }

    /// <summary>
    /// T5b-1: bổ sung khoảng ngày hiệu lực cho game có giá sale (trước đây SaleStartAt/SaleEndAt
    /// luôn rỗng nên EffectivePrice của BLL coi như không giảm) và cấu hình tối thiểu/đề nghị
    /// còn thiếu. Chạy mỗi khởi động cho DB đã seed trước đó.
    /// </summary>
    private static async Task BackfillSalePeriodsAndRequirementsAsync(PipeHubDbContext context)
    {
        try
        {
            var now = DateTime.UtcNow;
            var changed = false;

            var saleGames = await context.Games
                .Where(g => g.FrostyKey != null && g.SalePrice.HasValue && g.SalePrice.Value > 0 && g.SalePrice.Value < g.Price)
                .ToListAsync();
            foreach (var game in saleGames)
            {
                if (game.SaleStartAt is null) game.SaleStartAt = now.AddDays(-30);
                if (game.SaleEndAt is null || game.SaleEndAt <= game.SaleStartAt)
                    game.SaleEndAt = now.AddDays(30);
                changed = true;
            }

            var allSteamGames = await context.Games.Where(g => g.FrostyKey != null).ToListAsync();
            foreach (var game in allSteamGames)
            {
                if (!HasCompleteRequirements(game.SystemRequirementsJson))
                {
                    game.SystemRequirementsJson = BuildSyntheticRequirementsJson(game);
                    changed = true;
                }
            }

            if (changed) await context.SaveChangesAsync();
        }
        catch
        {
            // Dữ liệu phụ trợ — không được làm hỏng khởi động app.
        }
    }

    private static bool HasCompleteRequirements(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return false;
        try
        {
            using var doc = JsonDocument.Parse(json);
            bool SectionOk(string pascal, string camel) =>
                (doc.RootElement.TryGetProperty(pascal, out var s1) && s1.ValueKind == JsonValueKind.Object && s1.EnumerateObject().Count() >= 3)
                || (doc.RootElement.TryGetProperty(camel, out var s2) && s2.ValueKind == JsonValueKind.Object && s2.EnumerateObject().Count() >= 3);
            return SectionOk("Minimum", "minimum") && SectionOk("Recommended", "recommended");
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Cấu hình mẫu theo hạng lượt đánh giá (dữ liệu demo khi bản ghi Steam thiếu requirements).</summary>
    private static string BuildSyntheticRequirementsJson(Game game)
    {
        var tier = game.SteamReviewCount >= 300_000 ? 2 : game.SteamReviewCount >= 50_000 ? 1 : 0;
        var (minCpu, minGpu, minRam, minStorage, recCpu, recGpu, recRam, recStorage) = tier switch
        {
            2 => ("Intel Core i5-12400F / AMD Ryzen 5 5600", "GeForce GTX 1660 SUPER 6 GB / Radeon RX 5600 XT 6 GB", "16 GB RAM", "120 GB",
                  "Intel Core i7-13700K / AMD Ryzen 7 7700X", "GeForce RTX 4070 12 GB / Radeon RX 7800 XT 16 GB", "32 GB RAM", "120 GB SSD"),
            1 => ("Intel Core i3-12100F / AMD Ryzen 3 3100", "GeForce GTX 1050 Ti 4 GB / Radeon RX 570 4 GB", "8 GB RAM", "50 GB",
                  "Intel Core i5-12400F / AMD Ryzen 5 5600", "GeForce RTX 4060 8 GB / Radeon RX 7600 8 GB", "16 GB RAM", "50 GB SSD"),
            _ => ("Intel Core i3-4130 / AMD FX-6300", "GeForce GTX 750 Ti 2 GB / Radeon RX 550 2 GB", "4 GB RAM", "10 GB",
                  "Intel Core i5-10400F / AMD Ryzen 5 3600", "GeForce GTX 1650 4 GB / Radeon RX 570 4 GB", "8 GB RAM", "10 GB SSD"),
        };
        return JsonSerializer.Serialize(new
        {
            Minimum = new Dictionary<string, string>
            {
                ["OS"] = "Windows 10 64-bit",
                ["CPU"] = minCpu,
                ["RAM"] = minRam,
                ["GPU"] = minGpu,
                ["Storage"] = minStorage,
                ["DirectX"] = "Version 12"
            },
            Recommended = new Dictionary<string, string>
            {
                ["OS"] = "Windows 11 64-bit",
                ["CPU"] = recCpu,
                ["RAM"] = recRam,
                ["GPU"] = recGpu,
                ["Storage"] = recStorage,
                ["DirectX"] = "Version 12"
            }
        });
    }

    /// <summary>
    /// T8-2: gán nhà phát hành thật cho các game Steam phổ biến theo bảng ánh xạ
    /// SeedData/steam-meta.json trường publisher (khóa theo FrostyKey; trường
    /// positiveRatio trong cùng file là tỉ lệ tích cực toàn thời gian phía UI dùng).
    /// Tạo tài khoản publisher
    /// tương ứng nếu chưa có và đổi PublisherId của game; không đụng game ngoài bảng.
    /// </summary>
    private static async Task BackfillRealPublishersAsync(PipeHubDbContext context)
    {
        try
        {
            var publishersPath = FindSeedFile("steam-meta.json");
            if (publishersPath is null) return;

            var raw = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(File.ReadAllText(publishersPath));
            if (raw is null || raw.Count == 0) return;
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (key, meta) in raw)
            {
                if (meta.ValueKind == JsonValueKind.Object
                    && meta.TryGetProperty("publisher", out var publisherProp)
                    && publisherProp.GetString() is { Length: > 0 } publisherName)
                {
                    map[key] = publisherName;
                }
            }
            if (map.Count == 0) return;

            var publisherRoleId = await context.Roles
                .Where(r => r.Name == "Publisher")
                .Select(r => (int?)r.Id)
                .FirstOrDefaultAsync();
            if (publisherRoleId is null) return;

            var hash = BCrypt.Net.BCrypt.HashPassword("User@123");
            var userByName = new Dictionary<string, User>(StringComparer.OrdinalIgnoreCase);
            var changed = false;

            foreach (var publisherName in map.Values.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var slug = Slugify(publisherName);
                var username = Truncate("pub_" + slug, 50);
                var user = await context.Users.FirstOrDefaultAsync(u => u.Username == username);
                if (user is null)
                {
                    user = new User
                    {
                        Username = username,
                        Email = $"{slug}@pipehub.local",
                        PasswordHash = hash,
                        FullName = publisherName,
                        RoleId = publisherRoleId.Value,
                        IsActive = true,
                        Country = "Steam"
                    };
                    context.Users.Add(user);
                    await context.SaveChangesAsync();
                }
                userByName[publisherName] = user;
            }

            foreach (var (key, publisherName) in map)
            {
                if (!userByName.TryGetValue(publisherName, out var publisher)) continue;
                var game = await context.Games.FirstOrDefaultAsync(g => g.FrostyKey == key);
                if (game is not null && game.PublisherId != publisher.Id)
                {
                    game.PublisherId = publisher.Id;
                    changed = true;
                }
            }

            if (changed) await context.SaveChangesAsync();
        }
        catch
        {
            // Dữ liệu phụ trợ — không được làm hỏng khởi động app.
        }
    }

    /// <summary>
    /// T9 Bước 1: sửa Description của game trong DB cũ bị lỗi mã hóa hai lần
    /// (dấu hiệu "â€"/"Ã") bằng cách thử lại encode cp1252 → decode UTF-8;
    /// chỉ cập nhật khi giải mã thành công và kết quả khác bản gốc.
    /// </summary>
    private static async Task BackfillMojibakeDescriptionsAsync(PipeHubDbContext context)
    {
        try
        {
            var games = await context.Games
                .Where(g => g.Description != null && (g.Description.Contains("â€") || g.Description.Contains("Ã")))
                .ToListAsync();
            var changed = false;
            foreach (var game in games)
            {
                var fixedText = TryFixMojibake(game.Description!);
                if (fixedText is not null && fixedText != game.Description)
                {
                    game.Description = fixedText;
                    changed = true;
                }
            }
            if (changed) await context.SaveChangesAsync();
        }
        catch
        {
            // Dữ liệu phụ trợ — không được làm hỏng khởi động app.
        }
    }

    private static string? TryFixMojibake(string text)
    {
        try
        {
            var bytes = System.Text.Encoding.GetEncoding("cp1252").GetBytes(text);
            var decoded = new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true)
                .GetString(bytes);
            return decoded;
        }
        catch
        {
            return null;
        }
    }

    private static string Slugify(string value)
    {
        var decomposed = value.Normalize(System.Text.NormalizationForm.FormD);
        var chars = new System.Text.StringBuilder();
        foreach (var ch in decomposed)
        {
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch) == System.Globalization.UnicodeCategory.NonSpacingMark)
                continue;
            var lower = char.ToLowerInvariant(ch);
            if (char.IsLetterOrDigit(lower)) chars.Append(lower);
            else if (chars.Length > 0 && chars[^1] != '_') chars.Append('_');
        }
        return chars.ToString().Trim('_');
    }

    /// <summary>
    /// Seed dữ liệu Steam/Frosty bổ sung. Block này độc lập với seed core ở trên:
    /// luôn được gọi, nhưng tự ngắt nếu đã có game FrostyKey.
    /// </summary>
    private static async Task SeedSteamDataAsync(PipeHubDbContext context)
    {
        // IDEMPOTENT CHECK riêng cho block Steam
        if (await context.Games.AnyAsync(g => g.FrostyKey != null))
        {
            await BackfillTrailerUrlsAsync(context);
            await BackfillSalePeriodsAndRequirementsAsync(context);
            await BackfillRealPublishersAsync(context);
            await BackfillMojibakeDescriptionsAsync(context);
            // FINAL mục B: backfill GameGenres chuẩn cho game Steam (idempotent).
            await BackfillSteamGenresAsync(context);
            // Đợt B: backfill Ngày phát hành + Nền tảng từ steam-samples.json (DB đã seed trước migration).
            await BackfillReleasePlatformAsync(context);
            // Bổ sung thông tin có nguồn từ DB cho game seed mẫu (không có FrostyKey).
            await BackfillCoreGameMetadataAsync(context);
            // T14 mục 2: bổ sung Thư viện demo cho player1 (chạy mỗi lần khởi động, idempotent).
            await SeedPlayer1DemoLibraryAsync(context);
            return;
        }

        var samplesPath = FindSeedFile("steam-samples.json");
        if (samplesPath is null)
        {
            return;
        }

        var now = DateTime.UtcNow;

        await using var transaction = await context.Database.BeginTransactionAsync();
        try
        {
            var playerRoleId = await context.Roles
                .Where(r => r.Name == "Player")
                .Select(r => (int?)r.Id)
                .FirstOrDefaultAsync();
            var publisher1 = await context.Users.FirstOrDefaultAsync(u => u.Username == "publisher1");
            if (playerRoleId is null || publisher1 is null)
            {
                return; // rollback via transaction dispose
            }

            // ===== 1. 20 reviewer accounts =====
            var reviewerHash = BCrypt.Net.BCrypt.HashPassword("User@123");
            var existingReviewerNames = new HashSet<string>(
                await context.Users
                    .Where(u => u.Username.StartsWith("steam_reviewer_"))
                    .Select(u => u.Username)
                    .ToListAsync(),
                StringComparer.OrdinalIgnoreCase);

            var newReviewers = new List<User>();
            for (var i = 1; i <= 20; i++)
            {
                var name = $"steam_reviewer_{i:00}";
                if (!existingReviewerNames.Add(name))
                {
                    continue;
                }

                newReviewers.Add(new User
                {
                    Username = name,
                    Email = $"{name}@pipehub.local",
                    PasswordHash = reviewerHash,
                    FullName = $"Steam Reviewer {i:00}",
                    RoleId = playerRoleId.Value,
                    IsActive = true,
                    Country = "Steam"
                });
            }

            if (newReviewers.Count > 0)
            {
                context.Users.AddRange(newReviewers);
                await context.SaveChangesAsync();
            }

            var reviewers = await context.Users
                .Where(u => u.Username.StartsWith("steam_reviewer_"))
                .OrderBy(u => u.Username)
                .ToListAsync();
            if (reviewers.Count == 0)
            {
                return;
            }

            // ===== 2. Games từ steam-samples.json =====
            using var samplesDoc = JsonDocument.Parse(File.ReadAllText(samplesPath));
            if (samplesDoc.RootElement.ValueKind != JsonValueKind.Array)
            {
                return;
            }

            var gameByKey = new Dictionary<string, Game>(StringComparer.OrdinalIgnoreCase);
            foreach (var existing in await context.Games.Where(g => g.FrostyKey != null).ToListAsync())
            {
                if (existing.FrostyKey is not null)
                {
                    gameByKey.TryAdd(existing.FrostyKey, existing);
                }
            }

            var gamesBatch = new List<Game>();
            foreach (var item in samplesDoc.RootElement.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                var key = GetStringProp(item, "key", "frostyKey", "appKey") ?? string.Empty;
                if (string.IsNullOrWhiteSpace(key) || gameByKey.ContainsKey(key))
                {
                    continue; // skip duplicate FrostyKey
                }

                var game = new Game
                {
                    Title = Truncate(GetNonEmptyStringProp(item, "title", "name") ?? key, 200),
                    Description = Truncate(GetNonEmptyStringProp(item, "shortDescription", "description", "about") ?? string.Empty, 4000),
                    Price = GetDecimalProp(item, "price") ?? 0m,
                    SalePrice = GetDecimalProp(item, "salePrice"),
                    SteamReviewCount = GetIntProp(item, "steamReviewCount", "reviewCount") ?? 0,
                    FrostyKey = Truncate(key, 200),
                    CoverImagePath = Truncate(GetStringProp(item, "cover", "coverImagePath", "headerImage"), 500),
                    ScreenshotsJson = SerializeProp(item, "screenshots"),
                    CapsuleTagsJson = SerializeProp(item, "tags", "capsuleTags"),
                    SystemRequirementsJson = SerializeProp(item, "requirements", "systemRequirements"),
                    TrailerUrl = Truncate(GetStringProp(item, "trailer", "trailerUrl"), 500),
                    IsFrosty = true,
                    IsSpotlight = GetBoolProp(item, "isSpotlight", "spotlight") ?? false,
                    IsSpecialOffer = GetBoolProp(item, "isSpecialOffer", "specialOffer") ?? false,
                    ListGroup = Truncate(GetStringProp(item, "group", "listGroup"), 100),
                    ReleaseDate = Truncate(GetStringProp(item, "releaseDate"), 100),
                    Platform = Truncate(GetStringProp(item, "platform"), 100),
                    Status = GameStatus.Approved,
                    PublisherId = publisher1.Id,
                    IsDeleted = false
                };

                // T5b-1: game mới seed cũng có khoảng ngày sale + cấu hình đầy đủ để EffectivePrice tính đúng.
                if (game.SalePrice.HasValue && game.SalePrice.Value > 0 && game.SalePrice.Value < game.Price)
                {
                    game.SaleStartAt = now.AddDays(-30);
                    game.SaleEndAt = now.AddDays(30);
                }
                if (!HasCompleteRequirements(game.SystemRequirementsJson))
                    game.SystemRequirementsJson = BuildSyntheticRequirementsJson(game);

                gameByKey[key] = game;
                gamesBatch.Add(game);
                if (gamesBatch.Count >= 50)
                {
                    context.Games.AddRange(gamesBatch);
                    await context.SaveChangesAsync();
                    gamesBatch.Clear();
                }
            }

            if (gamesBatch.Count > 0)
            {
                context.Games.AddRange(gamesBatch);
                await context.SaveChangesAsync();
            }

            // ===== 3. Reviews từ steam-reviews.json =====
            var reviewsPath = FindSeedFile("steam-reviews.json");
            if (reviewsPath is not null)
            {
                using var reviewsDoc = JsonDocument.Parse(File.ReadAllText(reviewsPath));
                if (reviewsDoc.RootElement.ValueKind == JsonValueKind.Array)
                {
                    var usedPairs = new HashSet<(int UserId, int GameId)>();
                    var reviewsBatch = new List<Review>();
                    var reviewerIndex = 0;
                    var dayOffset = 0;

                    foreach (var group in reviewsDoc.RootElement.EnumerateArray())
                    {
                        if (group.ValueKind != JsonValueKind.Object)
                        {
                            continue;
                        }

                        var key = GetStringProp(group, "key", "frostyKey", "gameKey");
                        if (string.IsNullOrWhiteSpace(key) || !gameByKey.TryGetValue(key, out var game))
                        {
                            continue;
                        }

                        var snippets = GetProp(group, "reviews", "snippets");
                        if (snippets is null || snippets.Value.ValueKind != JsonValueKind.Array)
                        {
                            continue;
                        }

                        var usedForGame = 0;
                        foreach (var snippet in snippets.Value.EnumerateArray())
                        {
                            if (usedForGame >= 20)
                            {
                                break;
                            }

                            if (snippet.ValueKind != JsonValueKind.Object)
                            {
                                continue;
                            }

                            var reviewer = reviewers[reviewerIndex % reviewers.Count];
                            reviewerIndex++;
                            if (!usedPairs.Add((reviewer.Id, game.Id)))
                            {
                                continue; // tránh trùng (UserId, GameId)
                            }

                            usedForGame++;
                            var recommended = GetBoolProp(snippet, "isRecommended", "recommended");

                            reviewsBatch.Add(new Review
                            {
                                UserId = reviewer.Id,
                                GameId = game.Id,
                                Rating = recommended == true ? 5 : 1,
                                IsRecommended = recommended,
                                Username = Truncate(GetStringProp(snippet, "username", "user", "author"), 200),
                                Avatar = Truncate(GetStringProp(snippet, "avatar", "avatarUrl"), 500),
                                HoursOnRecord = Truncate(GetStringProp(snippet, "hoursOnRecord", "hours"), 100),
                                HelpfulCount = GetIntProp(snippet, "helpfulCount", "helpful") ?? 0,
                                FunnyCount = GetIntProp(snippet, "funnyCount", "funny") ?? 0,
                                PostDate = Truncate(GetStringProp(snippet, "postDate", "date"), 100),
                                Content = Truncate(GetStringProp(snippet, "content", "review", "text") ?? string.Empty, 900),
                                CreatedAt = now.AddDays(-(dayOffset % 60)).AddHours(-(dayOffset % 24)),
                                IsDeleted = false
                            });
                            dayOffset++;

                            if (reviewsBatch.Count >= 100)
                            {
                                context.Reviews.AddRange(reviewsBatch);
                                await context.SaveChangesAsync();
                                reviewsBatch.Clear();
                            }
                        }
                    }

                    if (reviewsBatch.Count > 0)
                    {
                        context.Reviews.AddRange(reviewsBatch);
                        await context.SaveChangesAsync();
                    }
                }
            }

            // ===== 4. Support tickets mẫu (player1) =====
            var player1 = await context.Users.FirstOrDefaultAsync(u => u.Username == "player1");
            if (!await context.SupportTickets.AnyAsync() && player1 is not null)
            {
                var admin = await context.Users.FirstOrDefaultAsync(u => u.Username == "admin");
                var supportUserId = admin?.Id ?? player1.Id;

                var ticket1 = new SupportTicket
                {
                    Title = "Không thể kích hoạt game Sky Adventure",
                    Category = "Orders",
                    Description = "Đơn ORD-2026-0001 đã thanh toán nhưng key chưa kích hoạt được.",
                    OrderCode = "ORD-2026-0001",
                    Status = "Open",
                    Priority = "High",
                    UserId = player1.Id,
                    CreatedAt = now.AddDays(-2)
                };
                var ticket2 = new SupportTicket
                {
                    Title = "Hỏi về chính sách hoàn tiền",
                    Category = "Billing",
                    Description = "Tôi muốn biết thời gian xử lý hoàn tiền cho đơn đã hủy.",
                    Status = "Resolved",
                    Priority = "Medium",
                    UserId = player1.Id,
                    CreatedAt = now.AddDays(-7)
                };

                context.SupportTickets.AddRange(ticket1, ticket2);
                await context.SaveChangesAsync();

                context.SupportTicketMessages.AddRange(
                    new SupportTicketMessage
                    {
                        TicketId = ticket1.Id, SenderId = player1.Id, SenderRole = "Player",
                        Content = "Tôi đã mua game nhưng không kích hoạt được key, vui lòng hỗ trợ.",
                        CreatedAt = now.AddDays(-2)
                    },
                    new SupportTicketMessage
                    {
                        TicketId = ticket1.Id, SenderId = supportUserId, SenderRole = "Support",
                        Content = "Chúng tôi đã kiểm tra và kích hoạt lại key cho bạn.",
                        CreatedAt = now.AddDays(-2).AddHours(2)
                    },
                    new SupportTicketMessage
                    {
                        TicketId = ticket2.Id, SenderId = player1.Id, SenderRole = "Player",
                        Content = "Cho tôi hỏi quy trình hoàn tiền mất bao lâu ạ?",
                        CreatedAt = now.AddDays(-7)
                    },
                    new SupportTicketMessage
                    {
                        TicketId = ticket2.Id, SenderId = supportUserId, SenderRole = "Support",
                        Content = "Hoàn tiền được xử lý trong vòng 3-5 ngày làm việc.",
                        CreatedAt = now.AddDays(-7).AddHours(1)
                    }
                );
                await context.SaveChangesAsync();
            }

            // ===== 5. Cart item mẫu (player2) =====
            var player2 = await context.Users.FirstOrDefaultAsync(u => u.Username == "player2");
            if (!await context.CartItems.AnyAsync() && player2 is not null)
            {
                var cartGame = await context.Games.FirstOrDefaultAsync(g => g.FrostyKey != null)
                    ?? await context.Games.FirstOrDefaultAsync();
                if (cartGame is not null)
                {
                    context.CartItems.Add(new CartItem
                    {
                        UserId = player2.Id,
                        GameId = cartGame.Id,
                        Quantity = 1,
                        UnitPrice = cartGame.SalePrice ?? cartGame.Price,
                        CreatedAt = now
                    });
                    await context.SaveChangesAsync();
                }
            }

            await transaction.CommitAsync();

            // T8-2: gán nhà phát hành thật cho các game Steam phổ biến (sau khi seed xong).
            await BackfillRealPublishersAsync(context);
            // FINAL mục B: backfill GameGenres chuẩn cho game Steam (DB mới seed).
            await BackfillSteamGenresAsync(context);
            // Đợt B: Ngày phát hành + Nền tảng cho DB mới seed (đã gán lúc tạo game; backfill idempotent cho chắc).
            await BackfillReleasePlatformAsync(context);
            // Bổ sung thông tin có nguồn từ DB cho game seed mẫu (không có FrostyKey).
            await BackfillCoreGameMetadataAsync(context);
        }
        catch (Exception ex)
        {
            // Không làm hỏng seed core: log nhẹ và rollback toàn bộ block Steam.
            System.Diagnostics.Debug.WriteLine($"[DbSeeder] Steam seed skipped: {ex.Message}");
            try
            {
                await transaction.RollbackAsync();
            }
            catch
            {
                // ignored — transaction will also be rolled back on dispose
            }
        }

        // T14 mục 2: bổ sung Thư viện demo cho player1 sau khi seed Steam xong (DB mới).
        await SeedPlayer1DemoLibraryAsync(context);
    }

    // FINAL mục B (Phương án B đã duyệt): backfill quan hệ GameGenres cho game Steam theo
    // từ điển ánh xạ tag -> thể loại chuẩn (tối đa 2 thể loại/game, theo thứ tự tag).
    // Idempotent: chỉ thêm dòng GameGenres còn thiếu; tạo mới Genre chuẩn khi chưa có.
    // Sau backfill, bộ lọc/tìm kiếm/biểu đồ chỉ dùng GenreNames (quan hệ này).
    private static async Task BackfillSteamGenresAsync(PipeHubDbContext context)
    {
        var tagToGenre = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            // Action
            ["action"] = "Action", ["fps"] = "Action", ["shooter"] = "Action",
            ["third-person shooter"] = "Action", ["arena shooter"] = "Action", ["boomer shooter"] = "Action",
            ["looter shooter"] = "Action", ["hack and slash"] = "Action", ["souls-like"] = "Action",
            ["character action game"] = "Action", ["spectacle fighter"] = "Action", ["fighting"] = "Action",
            ["bullet hell"] = "Action", ["bullet heaven"] = "Action", ["beat 'em up"] = "Action",
            ["shoot 'em up"] = "Action", ["military"] = "Action", ["war"] = "Action", ["combat"] = "Action",
            ["martial arts"] = "Action", ["superhero"] = "Action", ["platformer"] = "Action",
            ["precision platformer"] = "Action", ["2d platformer"] = "Action", ["metroidvania"] = "Action",
            ["roguelike"] = "Action", ["roguelite"] = "Action", ["action roguelike"] = "Action",
            ["roguelike deckbuilder"] = "Action", ["parkour"] = "Action", ["sniper"] = "Action", ["stealth"] = "Action",
            // Adventure
            ["adventure"] = "Adventure", ["action-adventure"] = "Adventure", ["point & click"] = "Adventure",
            ["visual novel"] = "Adventure", ["interactive fiction"] = "Adventure", ["story rich"] = "Adventure",
            ["exploration"] = "Adventure", ["mystery"] = "Adventure", ["detective"] = "Adventure",
            ["survival"] = "Adventure", ["open world"] = "Adventure", ["thriller"] = "Adventure",
            ["crime"] = "Adventure", ["heist"] = "Adventure", ["romance"] = "Adventure",
            // RPG
            ["rpg"] = "RPG", ["action rpg"] = "RPG", ["jrpg"] = "RPG", ["strategy rpg"] = "RPG",
            ["dungeon crawler"] = "RPG", ["turn-based combat"] = "RPG", ["creature collector"] = "RPG", ["dark fantasy"] = "RPG",
            // Strategy
            ["strategy"] = "Strategy", ["turn-based strategy"] = "Strategy", ["tower defense"] = "Strategy",
            ["deckbuilding"] = "Strategy", ["card game"] = "Strategy", ["card battler"] = "Strategy",
            ["moba"] = "Strategy", ["turn-based tactics"] = "Strategy", ["tactical"] = "Strategy",
            ["turn-based"] = "Strategy", ["grand strategy"] = "Strategy", ["rts"] = "Strategy",
            ["real time strategy"] = "Strategy", ["4x"] = "Strategy", ["auto battler"] = "Strategy",
            // Simulation
            ["simulation"] = "Simulation", ["sandbox"] = "Simulation", ["management"] = "Simulation",
            ["building"] = "Simulation", ["base building"] = "Simulation", ["city builder"] = "Simulation",
            ["farming"] = "Simulation", ["farming sim"] = "Simulation", ["agriculture"] = "Simulation",
            ["life sim"] = "Simulation", ["dating sim"] = "Simulation", ["job simulator"] = "Simulation",
            ["colony sim"] = "Simulation", ["shop keeper"] = "Simulation", ["automation"] = "Simulation",
            ["economy"] = "Simulation", ["resource management"] = "Simulation", ["inventory management"] = "Simulation",
            ["trading"] = "Simulation", ["crafting"] = "Simulation", ["driving"] = "Simulation", ["physics"] = "Simulation",
            // Sports
            ["sports"] = "Sports", ["racing"] = "Sports",
            // Horror
            ["horror"] = "Horror", ["survival horror"] = "Horror", ["psychological horror"] = "Horror",
            ["lovecraftian"] = "Horror", ["zombies"] = "Horror", ["jump scare"] = "Horror", ["haunted"] = "Horror",
            // Puzzle
            ["puzzle"] = "Puzzle", ["logic"] = "Puzzle", ["hidden object"] = "Puzzle", ["word game"] = "Puzzle"
        };

        var wantedNames = tagToGenre.Values.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var byName = (await context.Genres.ToListAsync()).ToDictionary(g => g.Name, StringComparer.OrdinalIgnoreCase);
        var createdAny = false;
        foreach (var name in wantedNames.Where(n => !byName.ContainsKey(n)))
        {
            var created = new Genre { Name = name, Description = "Thể loại chuẩn (backfill FINAL)" };
            context.Genres.Add(created);
            byName[name] = created;
            createdAny = true;
        }
        if (createdAny) await context.SaveChangesAsync();

        var games = await context.Games
            .Include(g => g.Genres)
            .Where(g => g.FrostyKey != null)
            .ToListAsync();

        var changed = false;
        foreach (var game in games)
        {
            List<string> tags;
            try
            {
                tags = JsonSerializer.Deserialize<List<string>>(game.CapsuleTagsJson ?? "[]") ?? new List<string>();
            }
            catch
            {
                continue;
            }

            var mapped = new List<string>();
            foreach (var t in tags)
            {
                if (tagToGenre.TryGetValue(t.Trim(), out var canonical)
                    && !mapped.Contains(canonical, StringComparer.OrdinalIgnoreCase))
                {
                    mapped.Add(canonical);
                    if (mapped.Count == 2) break;
                }
            }

            foreach (var canonical in mapped)
            {
                if (!game.Genres.Any(g => string.Equals(g.Name, canonical, StringComparison.OrdinalIgnoreCase)))
                {
                    game.Genres.Add(byName[canonical]);
                    changed = true;
                }
            }
        }

        if (changed) await context.SaveChangesAsync();
    }

    // FINAL mục 2: bổ sung giao dịch ví cho các đơn ORD-DEMO-* của player1 để sổ khớp đơn —
    // một giao dịch nạp (tổng tiền demo, trước đơn sớm nhất) rồi từng giao dịch mua trừ dần,
    // số dư ví không đổi (nạp vào bao nhiêu mua ra bấy nhiêu). Idempotent theo mô tả đơn.
    private static async Task EnsureDemoWalletTransactionsAsync(PipeHubDbContext context)
    {
        var player1 = await context.Users.FirstOrDefaultAsync(u => u.Username == "player1");
        if (player1 is null) return;

        var demos = await context.Orders
            .Include(o => o.Items).ThenInclude(oi => oi.Game)
            .Where(o => o.UserId == player1.Id && o.Status == OrderStatus.Completed
                        && o.OrderCode != null && o.OrderCode.StartsWith("ORD-DEMO-"))
            .OrderBy(o => o.CreatedAt)
            .ToListAsync();
        if (demos.Count == 0) return;

        var exists = await context.Transactions.AnyAsync(t =>
            t.UserId == player1.Id && t.Description != null && t.Description.Contains("ORD-DEMO-"));
        if (exists) return;

        var wallet = await context.Wallets.FirstOrDefaultAsync(w => w.UserId == player1.Id);
        if (wallet is null) return;

        var total = demos.Sum(o => o.TotalAmount);
        context.Transactions.Add(new Transaction
        {
            UserId = player1.Id, WalletId = wallet.Id, Amount = total,
            Type = TransactionType.TopUp, Status = TransactionStatus.Success,
            Description = "Nạp ví demo FINAL (bù cho các đơn ORD-DEMO)", CreatedAt = demos.Min(o => o.CreatedAt).AddDays(-1)
        });
        foreach (var order in demos)
        {
            var title = order.Items.FirstOrDefault()?.Game?.Title ?? "game";
            context.Transactions.Add(new Transaction
            {
                UserId = player1.Id, WalletId = wallet.Id, Amount = -order.TotalAmount,
                Type = TransactionType.Purchase, Status = TransactionStatus.Success,
                Description = $"Mua game {title} - đơn {order.OrderCode}", CreatedAt = order.CreatedAt
            });
        }
        await context.SaveChangesAsync();
    }

    // T14 mục 2: thêm 5 game Steam có ảnh bìa vào Thư viện của tài khoản demo player1.
    // Idempotent theo từng game (đã sở hữu qua đơn Completed thì bỏ qua) — không xóa dữ liệu cũ,
    // không trừ ví (chỉ tạo Order/OrderItem + PlaySession mẫu như các đơn seed khác).
    private static async Task SeedPlayer1DemoLibraryAsync(PipeHubDbContext context)
    {
        var player1 = await context.Users.FirstOrDefaultAsync(u => u.Username == "player1");
        if (player1 is null) return;

        var now = DateTime.UtcNow;
        var wanted = new[]
        {
            (AppId: "1245620", DaysAgo: 60, PlayMinutes: 960, LastPlayedDaysAgo: 3),   // ELDEN RING
            (AppId: "1091500", DaysAgo: 45, PlayMinutes: 1500, LastPlayedDaysAgo: 1),  // Cyberpunk 2077
            (AppId: "553850", DaysAgo: 20, PlayMinutes: 420, LastPlayedDaysAgo: 2),    // HELLDIVERS 2
            (AppId: "105600", DaysAgo: 100, PlayMinutes: 2600, LastPlayedDaysAgo: 12), // Terraria
            (AppId: "620", DaysAgo: 120, PlayMinutes: 900, LastPlayedDaysAgo: 30)      // Portal 2
        };

        foreach (var w in wanted)
        {
            var game = await context.Games.FirstOrDefaultAsync(g =>
                g.CoverImagePath != null && g.CoverImagePath.Contains($"/{w.AppId}/"));
            if (game is null) continue;

            var owned = await context.OrderItems.AnyAsync(oi =>
                oi.GameId == game.Id && oi.Order.UserId == player1.Id && oi.Order.Status == OrderStatus.Completed);
            if (owned) continue;

            var price = game.SalePrice ?? game.Price;
            var date = now.AddDays(-w.DaysAgo);
            var order = new Order
            {
                OrderCode = $"ORD-DEMO-{w.AppId}", UserId = player1.Id, TotalAmount = price,
                Status = OrderStatus.Completed, Note = $"Mua {game.Title} (seed demo T14)", CreatedAt = date
            };
            context.Orders.Add(order);
            await context.SaveChangesAsync();

            context.OrderItems.Add(new OrderItem
            {
                OrderId = order.Id, GameId = game.Id, Quantity = 1, UnitPrice = price, CreatedAt = date
            });

            var firstMinutes = Math.Max(30, w.PlayMinutes - 120);
            var firstStart = date.AddDays(1);
            context.PlaySessions.Add(new PlaySession
            {
                UserId = player1.Id, GameId = game.Id,
                StartedAt = firstStart, EndedAt = firstStart.AddMinutes(firstMinutes), DurationMinutes = firstMinutes
            });
            var lastPlay = now.AddDays(-w.LastPlayedDaysAgo);
            context.PlaySessions.Add(new PlaySession
            {
                UserId = player1.Id, GameId = game.Id,
                StartedAt = lastPlay, EndedAt = lastPlay.AddMinutes(120), DurationMinutes = 120
            });
            await context.SaveChangesAsync();
        }

        // FINAL mục 2: đảm bảo các đơn ORD-DEMO có giao dịch ví tương ứng (không đổi số dư).
        await EnsureDemoWalletTransactionsAsync(context);
    }

    private static JsonElement? GetProp(JsonElement obj, params string[] names)
    {
        if (obj.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (var prop in obj.EnumerateObject())
        {
            foreach (var name in names)
            {
                if (string.Equals(prop.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    return prop.Value;
                }
            }
        }

        return null;
    }

    private static string? GetStringProp(JsonElement obj, params string[] names)
    {
        var value = GetProp(obj, names);
        if (value is null)
        {
            return null;
        }

        return value.Value.ValueKind switch
        {
            JsonValueKind.String => value.Value.GetString(),
            JsonValueKind.Number => value.Value.GetRawText(),
            _ => null
        };
    }

    private static string? GetNonEmptyStringProp(JsonElement obj, params string[] names)
    {
        foreach (var name in names)
        {
            var value = GetStringProp(obj, name);
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        return null;
    }

    private static int? GetIntProp(JsonElement obj, params string[] names)
    {
        var value = GetProp(obj, names);
        if (value is null)
        {
            return null;
        }

        if (value.Value.ValueKind == JsonValueKind.Number && value.Value.TryGetInt32(out var number))
        {
            return number;
        }

        if (value.Value.ValueKind == JsonValueKind.String &&
            int.TryParse(value.Value.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed))
        {
            return parsed;
        }

        return null;
    }

    private static decimal? GetDecimalProp(JsonElement obj, params string[] names)
    {
        var value = GetProp(obj, names);
        if (value is null)
        {
            return null;
        }

        if (value.Value.ValueKind == JsonValueKind.Number && value.Value.TryGetDecimal(out var number))
        {
            return number;
        }

        if (value.Value.ValueKind == JsonValueKind.String &&
            decimal.TryParse(value.Value.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed))
        {
            return parsed;
        }

        return null;
    }

    private static bool? GetBoolProp(JsonElement obj, params string[] names)
    {
        var value = GetProp(obj, names);
        if (value is null)
        {
            return null;
        }

        return value.Value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.String when bool.TryParse(value.Value.GetString(), out var parsed) => parsed,
            JsonValueKind.Number when value.Value.TryGetInt32(out var number) => number != 0,
            _ => null
        };
    }

    private static string? SerializeProp(JsonElement obj, params string[] names)
    {
        var value = GetProp(obj, names);
        if (value is null || value.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        return value.Value.GetRawText();
    }

    [return: NotNullIfNotNull(nameof(value))]
    private static string? Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        return value.Length <= maxLength ? value : value.Substring(0, maxLength);
    }

    private static string? FindSeedFile(string fileName)
    {
        var candidates = new List<string>
        {
            Path.Combine(AppContext.BaseDirectory, "SeedData", fileName),
            Path.Combine(Directory.GetCurrentDirectory(), "SeedData", fileName)
        };

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            candidates.Add(Path.Combine(dir.FullName, "Pipe_Hub.DAL", "SeedData", fileName));
            dir = dir.Parent;
        }

        return candidates.FirstOrDefault(File.Exists);
    }
}
