using Microsoft.EntityFrameworkCore;
using Pipe_Hub.BLL.Common;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.BLL.Mappings;
using Pipe_Hub.BLL.Security;
using Pipe_Hub.DAL.Data;
using Pipe_Hub.DAL.Entities;
using Pipe_Hub.DAL.Enums;

namespace Pipe_Hub.BLL.Services;

public class GameService : IGameService
{
    private static readonly HashSet<string> AllowedImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".bmp", ".gif"
    };

    private readonly IDbContextFactory<PipeHubDbContext> _contextFactory;
    private readonly CurrentUserContext _currentUser;
    private readonly ILogService _logService;

    public GameService(
        IDbContextFactory<PipeHubDbContext> contextFactory,
        CurrentUserContext currentUser,
        ILogService logService)
    {
        _contextFactory = contextFactory;
        _currentUser = currentUser;
        _logService = logService;
    }

    public async Task<IReadOnlyList<GameDto>> GetAllVisibleAsync()
    {
        await using var context = await _contextFactory.CreateDbContextAsync();

        var query = context.Games
            .AsNoTracking()
            .Include(g => g.Publisher)
            .Include(g => g.Genres)
            .Include(g => g.Tags)
            .Include(g => g.Languages)
            .Where(g => !g.IsDeleted);

        // Admin thấy hết
        if (_currentUser.IsAdmin)
        {
            // Không lọc
        }
        // Publisher chỉ thấy game của mình + game Approved của người khác
        else if (_currentUser.HasPublisherAccess && !_currentUser.CanPublish && _currentUser.UserId.HasValue)
        {
            var myId = _currentUser.UserId.Value;
            query = query.Where(g => g.PublisherId == myId || g.Status == GameStatus.Approved);
        }
        // Player/Anonymous chỉ thấy game Approved (mặc định từ chối)
        else
        {
            query = query.Where(g => g.Status == GameStatus.Approved);
        }

        var games = await query.OrderByDescending(g => g.CreatedAt).ToListAsync();
        return games.Select(g => g.ToDto()).ToList();
    }

    public async Task<GameDto> GetByIdAsync(int id)
    {
        await using var context = await _contextFactory.CreateDbContextAsync();

        var query = context.Games
            .AsNoTracking()
            .Include(g => g.Publisher)
            .Include(g => g.Genres)
            .Include(g => g.Tags)
            .Include(g => g.Languages)
            .Where(g => g.Id == id && !g.IsDeleted);

        // Admin thấy hết
        if (_currentUser.IsAdmin)
        {
            // Không lọc
        }
        // Publisher thấy game của mình + game Approved của người khác
        else if (_currentUser.HasPublisherAccess && !_currentUser.CanPublish && _currentUser.UserId.HasValue)
        {
            var myId = _currentUser.UserId.Value;
            query = query.Where(g => g.PublisherId == myId || g.Status == GameStatus.Approved);
        }
        // Player/Anonymous chỉ xem được game đã duyệt (mặc định từ chối)
        else
        {
            query = query.Where(g => g.Status == GameStatus.Approved);
        }

        var game = await query.FirstOrDefaultAsync();

        if (game is null)
        {
            throw new AppException($"Không tìm thấy game với Id = {id}.");
        }

        var available = await context.GameKeys.CountAsync(k =>
            k.GameId == id && k.Status == KeyStatus.Available && k.OrderId == null);
        var pending = _currentUser.HasPlayerAccess && await context.OrderItems.AnyAsync(i =>
            i.GameId == id && i.Order.UserId == _currentUser.UserId && i.Order.Status == OrderStatus.Pending);
        return game.ToDto() with { AvailableKeys = available, HasPendingOrder = pending };
    }

    public async Task<IReadOnlyList<GameDto>> GetByPublisherAsync(int publisherId)
    {
        if (_currentUser.HasPublisherAccess && _currentUser.UserId != publisherId)
        {
            throw new AppException("Bạn không có quyền xem game của nhà phát hành khác.");
        }

        await using var context = await _contextFactory.CreateDbContextAsync();

        var query = context.Games
            .AsNoTracking()
            .Include(g => g.Publisher)
            .Include(g => g.Genres)
            .Include(g => g.Tags)
            .Include(g => g.Languages)
            .Where(g => g.PublisherId == publisherId && !g.IsDeleted);

        if (!_currentUser.HasPublisherAccess && !_currentUser.IsAdmin)
        {
            var visible = await query.Where(g => g.Status == GameStatus.Approved)
                .OrderByDescending(g => g.CreatedAt).ToListAsync();
            return visible.Select(g => g.ToDto()).ToList();
        }

        return await ManagementRowsAsync(context, query, publisherId);
    }

    public async Task<IReadOnlyList<GameDto>> GetManagedGamesAsync()
    {
        if (!_currentUser.IsAdmin) throw new AppException("Chỉ Admin được quản lý toàn bộ game.");
        await using var context = await _contextFactory.CreateDbContextAsync();
        var query = context.Games.AsNoTracking().Include(g => g.Publisher).Include(g => g.Genres)
            .Where(g => !g.IsDeleted);
        return await ManagementRowsAsync(context, query, null);
    }

    public async Task<IReadOnlyList<GameDto>> GetPendingAsync()
    {
        if (!_currentUser.IsAdmin) throw new AppException("Chỉ quản trị viên được xem danh sách chờ duyệt.");
        await using var context = await _contextFactory.CreateDbContextAsync();
        var query = context.Games.AsNoTracking().Include(g => g.Publisher).Include(g => g.Genres)
            .Where(g => !g.IsDeleted && g.Status == GameStatus.Pending);
        return await ManagementRowsAsync(context, query, null);
    }

    private static async Task<IReadOnlyList<GameDto>> ManagementRowsAsync(
        PipeHubDbContext context, IQueryable<Game> query, int? publisherId)
    {
        var games = await query.AsSplitQuery().OrderByDescending(g => g.UpdatedAt ?? g.CreatedAt).ToListAsync();
        if (games.Count == 0) return Array.Empty<GameDto>();
        var ids = games.Select(g => g.Id).ToArray();
        var stock = await context.GameKeys
            .Where(k => ids.Contains(k.GameId) && k.Status == KeyStatus.Available && k.OrderId == null)
            .GroupBy(k => k.GameId).Select(g => new { Id = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Id, x => x.Count);
        var feedback = new Dictionary<int, string?>();
        if (publisherId.HasValue)
        {
            var rejected = games.Where(g => g.Status == GameStatus.Rejected).Select(g => g.Id).ToArray();
            if (rejected.Length > 0)
                feedback = await context.LogEntries
                    .Where(l => l.UserId == publisherId && l.Action == "Notification:GameRejected"
                        && l.EntityId.HasValue && rejected.Contains(l.EntityId.Value))
                    .GroupBy(l => l.EntityId!.Value)
                    .Select(g => new { Id = g.Key, Text = g.OrderByDescending(l => l.Id).First().Details })
                    .ToDictionaryAsync(x => x.Id, x => x.Text);
        }
        return games.Select(g => g.ToDto() with
        {
            AvailableKeys = stock.GetValueOrDefault(g.Id),
            ReviewFeedback = feedback.GetValueOrDefault(g.Id)
        }).ToList();
    }

    public async Task<Result<GameDto>> CreateAsync(string title, decimal price, string? description)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return Result<GameDto>.Failure("Tên game không được để trống.");
        }

        if (title.Length > 200)
        {
            return Result<GameDto>.Failure("Tên game tối đa 200 ký tự.");
        }

        if (price < 0)
        {
            return Result<GameDto>.Failure("Giá không được âm.");
        }

        if (!_currentUser.UserId.HasValue)
        {
            throw new AppException("Bạn chưa đăng nhập.");
        }

        if (!_currentUser.HasPublisherAccess)
        {
            throw new AppException("Chỉ Publisher mới được tạo game.");
        }

        await using var context = await _contextFactory.CreateDbContextAsync();

        var game = new Game
        {
            Title = title.Trim(),
            Description = description?.Trim(),
            Price = price,
            Status = GameStatus.Draft,
            PublisherId = _currentUser.UserId.Value,
            IsDeleted = false
        };

        context.Games.Add(game);
        await context.SaveChangesAsync();

        _ = _logService.WriteAsync(
            action: "CreateGame",
            details: $"Tạo game '{game.Title}' (Id={game.Id})",
            userId: _currentUser.UserId,
            entityName: nameof(Game),
            entityId: game.Id);

        return Result<GameDto>.Success(game.ToDto());
    }

    public async Task<Result<GameDto>> UpdateAsync(int gameId, string title, decimal price, string? description)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return Result<GameDto>.Failure("Tên game không được để trống.");
        }

        if (price < 0)
        {
            return Result<GameDto>.Failure("Giá không được âm.");
        }

        await using var context = await _contextFactory.CreateDbContextAsync();

        var game = await context.Games
            .Include(g => g.Publisher)
            .FirstOrDefaultAsync(g => g.Id == gameId);

        if (game is null)
        {
            throw new AppException($"Không tìm thấy game với Id = {gameId}.");
        }

        if (game.IsDeleted)
        {
            return Result<GameDto>.Failure("Game đã bị xóa.");
        }

        // Chặn Player
        if (!_currentUser.IsAdmin && !_currentUser.HasPublisherAccess)
        {
            throw new AppException("Chỉ Admin hoặc Publisher mới có quyền thao tác.");
        }
        // Chặn Publisher sửa game người khác
        if (_currentUser.HasPublisherAccess && game.PublisherId != _currentUser.UserId)
        {
            throw new AppException("Bạn không có quyền thao tác trên game này.");
        }

        if (game.Status == GameStatus.Pending) return Result<GameDto>.Failure("Game đang chờ duyệt, chưa thể sửa.");
        if (title.Trim().Length > 200) return Result<GameDto>.Failure("Tên game tối đa 200 ký tự.");

        // Giá gốc mới phải lớn hơn giá sale đang áp dụng
        if (game.SalePrice.HasValue && price <= game.SalePrice.Value)
        {
            return Result<GameDto>.Failure("Giá gốc mới phải lớn hơn giá sale đang áp dụng.");
        }

        game.Title = title.Trim();
        game.Description = description?.Trim();
        game.Price = price;
        game.UpdatedAt = DateTime.UtcNow;

        // Game đã duyệt mà bị sửa → quay về Pending để Admin duyệt lại
        if (game.Status == GameStatus.Approved) game.Status = GameStatus.Pending;

        await context.SaveChangesAsync();

        _ = _logService.WriteAsync(
            action: "UpdateGame",
            details: $"Cập nhật game '{game.Title}' (Id={game.Id})",
            userId: _currentUser.UserId,
            entityName: nameof(Game),
            entityId: game.Id);

        return Result<GameDto>.Success(game.ToDto());
    }

    public async Task<Result> UpdatePricingAsync(int gameId, decimal price, decimal? salePrice, DateTime? saleStart, DateTime? saleEnd)
    {
        if (!_currentUser.UserId.HasValue)
        {
            throw new AppException("Bạn chưa đăng nhập.");
        }

        // Chặn Player
        if (!_currentUser.IsAdmin && !_currentUser.HasPublisherAccess)
        {
            throw new AppException("Chỉ Admin hoặc Publisher mới có quyền thao tác.");
        }

        if (price < 0)
        {
            return Result.Failure("Giá không được âm.");
        }

        if (salePrice.HasValue && (salePrice.Value <= 0 || salePrice.Value >= price))
        {
            return Result.Failure("Giá sale phải lớn hơn 0 và nhỏ hơn giá gốc.");
        }

        // Sale phải có đủ cả thời gian bắt đầu và kết thúc
        if (saleStart.HasValue != saleEnd.HasValue)
        {
            return Result.Failure("Vui lòng nhập đầy đủ thời gian bắt đầu và kết thúc sale.");
        }

        if (saleStart.HasValue && saleEnd.HasValue && saleStart.Value >= saleEnd.Value)
        {
            return Result.Failure("Thời gian bắt đầu sale phải trước thời gian kết thúc.");
        }

        // Không có giá sale thì thời gian sale cũng phải trống
        if (!salePrice.HasValue)
        {
            saleStart = null;
            saleEnd = null;
        }

        await using var context = await _contextFactory.CreateDbContextAsync();

        var game = await context.Games.FirstOrDefaultAsync(g => g.Id == gameId);
        if (game is null)
        {
            throw new AppException($"Không tìm thấy game với Id = {gameId}.");
        }

        if (game.IsDeleted)
        {
            return Result.Failure("Game đã bị xóa.");
        }

        // Chặn Publisher sửa game người khác
        if (_currentUser.HasPublisherAccess && game.PublisherId != _currentUser.UserId)
        {
            throw new AppException("Bạn không có quyền thao tác trên game này.");
        }

        if (game.Status == GameStatus.Pending) return Result.Failure("Game đang chờ duyệt, chưa thể sửa.");

        game.Price = price;
        game.SalePrice = salePrice;
        game.SaleStartAt = saleStart;
        game.SaleEndAt = saleEnd;
        game.UpdatedAt = DateTime.UtcNow;

        // Game đã duyệt mà bị sửa → quay về Pending để Admin duyệt lại
        if (game.Status == GameStatus.Approved) game.Status = GameStatus.Pending;

        await context.SaveChangesAsync();

        _ = _logService.WriteAsync(
            action: "UpdatePricing",
            details: $"Cập nhật giá game '{game.Title}' (Id={game.Id}): giá {price:N0}, sale {salePrice?.ToString("N0") ?? "không"}",
            userId: _currentUser.UserId,
            entityName: nameof(Game),
            entityId: game.Id);

        return Result.Success();
    }

    public async Task<Result> UpdateStorePageAsync(int gameId, string? description, string? coverImagePath)
    {
        if (!_currentUser.UserId.HasValue)
        {
            throw new AppException("Bạn chưa đăng nhập.");
        }

        // Chặn Player
        if (!_currentUser.IsAdmin && !_currentUser.HasPublisherAccess)
        {
            throw new AppException("Chỉ Admin hoặc Publisher mới có quyền thao tác.");
        }

        // Chuỗi rỗng coi như xóa ảnh bìa
        var normalizedCover = string.IsNullOrWhiteSpace(coverImagePath)
            ? null
            : coverImagePath.Trim();

        if (normalizedCover is not null)
        {
            if (!File.Exists(normalizedCover))
            {
                return Result.Failure("File ảnh không tồn tại.");
            }

            if (!AllowedImageExtensions.Contains(Path.GetExtension(normalizedCover)))
            {
                return Result.Failure("Chỉ hỗ trợ ảnh JPG/PNG/BMP/GIF.");
            }
        }

        await using var context = await _contextFactory.CreateDbContextAsync();

        var game = await context.Games.FirstOrDefaultAsync(g => g.Id == gameId);
        if (game is null)
        {
            throw new AppException($"Không tìm thấy game với Id = {gameId}.");
        }

        if (game.IsDeleted)
        {
            return Result.Failure("Game đã bị xóa.");
        }

        // Chặn Publisher sửa game người khác
        if (_currentUser.HasPublisherAccess && game.PublisherId != _currentUser.UserId)
        {
            throw new AppException("Bạn không có quyền thao tác trên game này.");
        }

        if (game.Status == GameStatus.Pending) return Result.Failure("Game đang chờ duyệt, chưa thể sửa.");

        game.Description = description?.Trim();
        game.CoverImagePath = normalizedCover;
        game.UpdatedAt = DateTime.UtcNow;

        // Game đã duyệt mà bị sửa → quay về Pending để Admin duyệt lại
        if (game.Status == GameStatus.Approved) game.Status = GameStatus.Pending;

        await context.SaveChangesAsync();

        _ = _logService.WriteAsync(
            action: "UpdateStorePage",
            details: $"Cập nhật trang game '{game.Title}' (Id={game.Id})",
            userId: _currentUser.UserId,
            entityName: nameof(Game),
            entityId: game.Id);

        return Result.Success();
    }

    public async Task<Result> SubmitForApprovalAsync(int gameId)
    {
        await using var context = await _contextFactory.CreateDbContextAsync();

        var game = await context.Games.FirstOrDefaultAsync(g => g.Id == gameId && !g.IsDeleted);
        if (game is null)
        {
            throw new AppException($"Không tìm thấy game với Id = {gameId}.");
        }

        // Chặn Player
        if (!_currentUser.HasPublisherAccess)
        {
            throw new AppException("Chỉ Publisher mới được gửi game để duyệt.");
        }
        // Chặn Publisher sửa game người khác
        if (_currentUser.HasPublisherAccess && game.PublisherId != _currentUser.UserId)
        {
            throw new AppException("Bạn không có quyền thao tác trên game này.");
        }

        if (game.Status != GameStatus.Draft && game.Status != GameStatus.Rejected)
        {
            return Result.Failure($"Không thể gửi duyệt khi game đang ở trạng thái {game.Status}.");
        }

        game.Status = GameStatus.Pending;
        game.UpdatedAt = DateTime.UtcNow;
        await context.SaveChangesAsync();

        _ = _logService.WriteAsync(
            action: "SubmitGameForApproval",
            details: $"Gửi duyệt game '{game.Title}' (Id={game.Id})",
            userId: _currentUser.UserId,
            entityName: nameof(Game),
            entityId: game.Id);

        return Result.Success();
    }

    public Task<Result> ApproveAsync(int gameId) => ReviewAsync(gameId, true, null);

    public Task<Result> RejectAsync(int gameId, string reason) => ReviewAsync(gameId, false, reason);

    private async Task<Result> ReviewAsync(int gameId, bool approve, string? reason)
    {
        if (!_currentUser.IsAdmin) throw new AppException("Chỉ quản trị viên mới được duyệt game.");
        if (!approve && (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 300))
            return Result.Failure("Nhập lý do từ chối từ 1 đến 300 ký tự.");

        await using var context = await _contextFactory.CreateDbContextAsync();
        await using var transaction = await context.Database.BeginTransactionAsync();
        var status = approve ? GameStatus.Approved : GameStatus.Rejected;
        var now = DateTime.UtcNow;
        var changed = await context.Games
            .Where(g => g.Id == gameId && !g.IsDeleted && g.Status == GameStatus.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(g => g.Status, status).SetProperty(g => g.UpdatedAt, now));
        if (changed != 1) return Result.Failure("Game đã được xử lý hoặc không còn trong danh sách chờ duyệt.");

        var game = await context.Games.Where(g => g.Id == gameId).Select(g => new { g.Title, g.PublisherId }).SingleAsync();
        var message = approve ? $"Đã duyệt “{game.Title}”. Game đã có trên cửa hàng."
            : $"Từ chối “{game.Title}” — {reason!.Trim()}";
        context.LogEntries.Add(new LogEntry
        {
            UserId = game.PublisherId, EntityName = nameof(Game), EntityId = gameId,
            Action = $"Notification:Game{status}", Details = message, CreatedAt = now
        });
        await context.SaveChangesAsync();
        await transaction.CommitAsync();
        _ = _logService.WriteAsync(approve ? "ApproveGame" : "RejectGame", message, _currentUser.UserId, nameof(Game), gameId);
        return Result.Success();
    }

    public async Task<Result> SoftDeleteAsync(int gameId)
    {
        await using var context = await _contextFactory.CreateDbContextAsync();

        var game = await context.Games.FirstOrDefaultAsync(g => g.Id == gameId);
        if (game is null)
        {
            throw new AppException($"Không tìm thấy game với Id = {gameId}.");
        }

        // Chặn Player
        if (!_currentUser.IsAdmin && !_currentUser.HasPublisherAccess)
        {
            throw new AppException("Chỉ Admin hoặc Publisher mới có quyền thao tác.");
        }
        // Chặn Publisher sửa game người khác
        if (_currentUser.HasPublisherAccess && game.PublisherId != _currentUser.UserId)
        {
            throw new AppException("Bạn không có quyền thao tác trên game này.");
        }

        if (game.IsDeleted)
        {
            return Result.Failure("Game đã bị xóa từ trước.");
        }

        game.IsDeleted = true;
        game.UpdatedAt = DateTime.UtcNow;
        await context.SaveChangesAsync();

        _ = _logService.WriteAsync(
            action: "SoftDeleteGame",
            details: $"Xóa mềm game '{game.Title}' (Id={game.Id})",
            userId: _currentUser.UserId,
            entityName: nameof(Game),
            entityId: game.Id);

        return Result.Success();
    }
}
