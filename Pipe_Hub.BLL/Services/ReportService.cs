using Microsoft.EntityFrameworkCore;
using Pipe_Hub.BLL.Common;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.BLL.Mappings;
using Pipe_Hub.BLL.Security;
using Pipe_Hub.DAL.Data;
using Pipe_Hub.DAL.Enums;

namespace Pipe_Hub.BLL.Services;

/// <summary>
/// Service tổng hợp dữ liệu cho Dashboard (Chương 6 — LiveCharts2).
/// Chỉ Admin hoặc Publisher được xem.
/// </summary>
public class ReportService : IReportService
{
    private readonly IDbContextFactory<PipeHubDbContext> _contextFactory;
    private readonly CurrentUserContext _currentUser;

    public ReportService(
        IDbContextFactory<PipeHubDbContext> contextFactory,
        CurrentUserContext currentUser)
    {
        _contextFactory = contextFactory;
        _currentUser = currentUser;
    }

    /// <summary>Chặn Player (và user chưa đăng nhập) xem Dashboard.</summary>
    private void EnsureCanViewDashboard()
    {
        if (!_currentUser.IsAuthenticated)
        {
            throw new AppException("Bạn chưa đăng nhập.");
        }

        if (!_currentUser.IsAdmin && !_currentUser.HasPublisherAccess)
        {
            throw new AppException("Chỉ Admin hoặc Publisher mới được xem Dashboard.");
        }
    }

    public async Task<IReadOnlyList<RevenueByMonthDto>> GetRevenueByMonthAsync(int months = 12)
    {
        EnsureCanViewDashboard();

        await using var context = await _contextFactory.CreateDbContextAsync();

        if (months < 1) return [];
        var pubId = _currentUser.HasPublisherAccess ? _currentUser.UserId : null;

        // 1. Doanh thu bán game (Order Completed)
        var gameRows = pubId.HasValue
            ? await context.OrderItems.AsNoTracking()
                .Where(i => i.Game.PublisherId == pubId.Value && i.Order.Status == OrderStatus.Completed)
                .Select(i => new { i.Order.CreatedAt, Amount = i.UnitPrice * i.Quantity })
                .ToListAsync()
            : await context.Orders.AsNoTracking()
                .Where(o => o.Status == OrderStatus.Completed)
                .Select(o => new { o.CreatedAt, Amount = o.TotalAmount })
                .ToListAsync();

        // 2. Doanh thu bán vật phẩm trong game (InGameItemSale)
        var itemQuery = context.InGameItemSales.AsNoTracking().AsQueryable();
        if (pubId.HasValue) itemQuery = itemQuery.Where(s => s.Item.Game.PublisherId == pubId.Value);
        var itemRows = await itemQuery
            .Select(s => new { s.SoldAt, Amount = s.UnitPrice * s.Quantity })
            .ToListAsync();

        var gameByMonth = gameRows
            .GroupBy(x => { var d = x.CreatedAt.ToLocalTime(); return (d.Year, d.Month); })
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Amount));
        var itemByMonth = itemRows
            .GroupBy(x => { var d = x.SoldAt.ToLocalTime(); return (d.Year, d.Month); })
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Amount));

        return gameByMonth.Keys.Concat(itemByMonth.Keys).Distinct()
            .OrderByDescending(k => k.Year).ThenByDescending(k => k.Month)
            .Take(months)
            .OrderBy(k => k.Year).ThenBy(k => k.Month)
            .Select(k => new RevenueByMonthDto
            {
                Year = k.Year,
                Month = k.Month,
                GameRevenue = gameByMonth.GetValueOrDefault(k),
                ItemRevenue = itemByMonth.GetValueOrDefault(k)
            })
            .ToList();
    }

    public async Task<IReadOnlyList<CcuByDayDto>> GetCcuByDayAsync(int days = 7)
    {
        EnsureCanViewDashboard();

        if (days < 1) return [];
        await using var context = await _contextFactory.CreateDbContextAsync();
        var now = DateTime.UtcNow;
        var sessions = context.PlaySessions.AsNoTracking().Where(p => p.StartedAt < now);
        if (_currentUser.HasPublisherAccess)
            sessions = sessions.Where(p => p.Game.PublisherId == _currentUser.UserId);
        // Dùng ngày cuối có hoạt động để bao gồm cả dữ liệu mẫu cũ.
        var last = await sessions.MaxAsync(p => (DateTime?)(p.EndedAt ?? now));
        if (last == null) return [];
        var lastDay = (last.Value > now ? now : last.Value).ToLocalTime().Date;
        var firstDay = lastDay.AddDays(1 - days);
        var from = firstDay.ToUniversalTime();
        var rows = await sessions.Where(p => p.EndedAt == null || p.EndedAt > from)
            .Select(p => new { p.UserId, p.StartedAt, p.EndedAt }).ToListAsync();

        // Tách phiên qua nửa đêm. Khoảng [bắt đầu, kết thúc) không tính trùng hai phiên nối tiếp.
        var events = new List<(DateTime Time, int Delta, int User)>[days];
        for (int i = 0; i < days; i++) events[i] = [];
        foreach (var row in rows)
        {
            var start = row.StartedAt < from ? from : row.StartedAt;
            var end = row.EndedAt is { } stop && stop < now ? stop : now;
            for (int i = (start.ToLocalTime().Date - firstDay).Days; i < days && start < end; i++)
            {
                var midnight = firstDay.AddDays(i + 1).ToUniversalTime();
                events[i].Add((start, 1, row.UserId));
                events[i].Add((end < midnight ? end : midnight, -1, row.UserId));
                start = midnight;
            }
        }

        var result = new List<CcuByDayDto>(days);
        for (int i = 0; i < days; i++)
        {
            var active = new Dictionary<int, int>();
            var unique = new HashSet<int>();
            int peak = 0;
            events[i].Sort();
            foreach (var (_, delta, user) in events[i])
            {
                unique.Add(user);
                int count = active.GetValueOrDefault(user) + delta;
                if (count == 0) active.Remove(user);
                else active[user] = count;
                peak = Math.Max(peak, active.Count);
            }
            result.Add(new CcuByDayDto { Date = firstDay.AddDays(i), UniquePlayers = unique.Count, PeakConcurrentPlayers = peak });
        }
        return result;
    }

    public async Task<IReadOnlyList<GameCountByGenreDto>> GetGameCountByGenreAsync()
    {
        EnsureCanViewDashboard();

        await using var context = await _contextFactory.CreateDbContextAsync();

        var publisher = _currentUser.HasPublisherAccess ? _currentUser.UserId : null;
        return await context.Genres.AsNoTracking()
            .Select(g => new GameCountByGenreDto
            {
                GenreName = g.Name,
                GameCount = g.Games.Count(ga => !ga.IsDeleted && (publisher == null || ga.PublisherId == publisher))
            })
            .Where(d => d.GameCount > 0)
            .OrderByDescending(d => d.GameCount).ToListAsync();
    }

    public async Task<IReadOnlyList<OrderDto>> GetRevenueDetailsAsync(RevenueFilterDto filter)
    {
        // Chỉ Admin — dùng EnsureCanViewDashboard sẽ cho cả Publisher, cần check riêng
        if (!_currentUser.IsAdmin)
        {
            throw new AppException("Chỉ Admin mới được xem báo cáo doanh thu chi tiết.");
        }

        await using var context = await _contextFactory.CreateDbContextAsync();

        var query = context.Orders
            .AsNoTracking()
            .Include(o => o.User)
            .Include(o => o.Items).ThenInclude(i => i.Game)
            .Include(o => o.Keys)
            .Where(o => o.Status == OrderStatus.Completed);

        if (filter.FromDate.HasValue)
            query = query.Where(o => o.CreatedAt >= filter.FromDate.Value);

        if (filter.ToDate.HasValue)
            query = query.Where(o => o.CreatedAt <= filter.ToDate.Value);

        if (filter.MinAmount.HasValue)
            query = query.Where(o => o.TotalAmount >= filter.MinAmount.Value);

        if (filter.MaxAmount.HasValue)
            query = query.Where(o => o.TotalAmount <= filter.MaxAmount.Value);

        var orders = await query
            .OrderByDescending(o => o.CreatedAt)
            .ToListAsync();

        return orders.Select(o => o.ToDto()).ToList();
    }

    public async Task<IReadOnlyList<PublisherRevenueItemDto>> GetRevenueDetailsForPublisherAsync(RevenueFilterDto filter)
    {
        if (!_currentUser.HasPublisherAccess)
        {
            throw new AppException("Chỉ Publisher mới được xem báo cáo doanh thu của mình.");
        }

        var publisherId = _currentUser.UserId
            ?? throw new AppException("Không tìm thấy Publisher hiện tại.");

        await using var context = await _contextFactory.CreateDbContextAsync();

        var query = context.OrderItems
            .AsNoTracking()
            .Include(oi => oi.Order).ThenInclude(o => o.User)
            .Include(oi => oi.Game)
            .Where(oi => oi.Game.PublisherId == publisherId
                      && oi.Order.Status == OrderStatus.Completed);

        if (filter.FromDate.HasValue)
            query = query.Where(oi => oi.Order.CreatedAt >= filter.FromDate.Value);

        if (filter.ToDate.HasValue)
            query = query.Where(oi => oi.Order.CreatedAt <= filter.ToDate.Value);

        if (filter.MinAmount.HasValue)
            query = query.Where(oi => oi.UnitPrice * oi.Quantity >= filter.MinAmount.Value);

        if (filter.MaxAmount.HasValue)
            query = query.Where(oi => oi.UnitPrice * oi.Quantity <= filter.MaxAmount.Value);

        var items = await query
            .OrderByDescending(oi => oi.Order.CreatedAt)
            .ToListAsync();

        return items.Select(oi => new PublisherRevenueItemDto
        {
            OrderId = oi.OrderId,
            OrderCode = oi.Order.OrderCode,
            CreatedAt = oi.Order.CreatedAt,
            GameId = oi.GameId,
            GameTitle = oi.Game.Title,
            Quantity = oi.Quantity,
            UnitPrice = oi.UnitPrice,
            Subtotal = oi.UnitPrice * oi.Quantity,
            BuyerUsername = oi.Order.User?.Username ?? string.Empty,
            Status = oi.Order.Status.ToString()
        }).ToList();
    }
}
