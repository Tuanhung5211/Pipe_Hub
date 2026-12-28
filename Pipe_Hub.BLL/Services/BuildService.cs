using Microsoft.EntityFrameworkCore;
using Pipe_Hub.BLL.Common;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.BLL.Security;
using Pipe_Hub.DAL.Data;
using Pipe_Hub.DAL.Entities;
using Pipe_Hub.DAL.Enums;

namespace Pipe_Hub.BLL.Services;

public partial class BuildService : IBuildService
{
    private readonly IDbContextFactory<PipeHubDbContext> _contextFactory;
    private readonly CurrentUserContext _currentUser;
    private readonly ILogService _logService;

    public BuildService(
        IDbContextFactory<PipeHubDbContext> contextFactory,
        CurrentUserContext currentUser,
        ILogService logService)
    {
        _contextFactory = contextFactory;
        _currentUser = currentUser;
        _logService = logService;
    }

    public async Task<IReadOnlyList<BuildDto>> GetPublicReleasesAsync(int gameId)
    {
        await using var context = await _contextFactory.CreateDbContextAsync();
        var now = DateTime.UtcNow;
        return await context.GameBuilds.AsNoTracking()
            .Where(b => b.GameId == gameId && b.Game.Status == GameStatus.Approved && !b.Game.IsDeleted
                && b.Channel == BuildChannel.Stable && b.ReleasedAt <= now)
            .OrderByDescending(b => b.ReleasedAt).ThenByDescending(b => b.Id)
            .Select(b => new BuildDto
            {
                Id = b.Id, GameId = gameId, GameTitle = b.Game.Title, Version = b.Version,
                PackageName = b.PackageName, PackageBytes = b.PackageBytes,
                Channel = nameof(BuildChannel.Stable), PatchNotes = b.PatchNotes, ReleasedAt = b.ReleasedAt,
                CreatedAt = b.CreatedAt
            }).ToListAsync();
    }

    public async Task<IReadOnlyList<BuildDto>> GetBuildsByGameAsync(int gameId)
    {
        await using var context = await _contextFactory.CreateDbContextAsync();

        var game = await context.Games.FirstOrDefaultAsync(g => g.Id == gameId);
        if (game is null)
        {
            throw new AppException($"Không tìm thấy game với Id = {gameId}.");
        }

        if (!_currentUser.IsAdmin) EnsureCanManage(game);
        else if (game.IsDeleted) throw new AppException("Game đã bị xóa.");

        var builds = await context.GameBuilds
            .Where(b => b.GameId == gameId)
            .OrderByDescending(b => b.CreatedAt)
            .ToListAsync();

        return builds.Select(b => ToDto(b, game.Title)).ToList();
    }

    public async Task<Result<BuildDto>> CreateBuildAsync(int gameId, string version, string channel, string? patchNotes, string? filePath,
        PackageUpload? upload = null)
    {
        var validation = Validate(version, channel, patchNotes, filePath);
        if (validation is not null)
        {
            return Result<BuildDto>.Failure(validation);
        }

        var parsedChannel = Enum.Parse<BuildChannel>(channel.Trim(), ignoreCase: true);

        await using var context = await _contextFactory.CreateDbContextAsync();

        await using var transaction = await context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var game = await context.Games.FirstOrDefaultAsync(g => g.Id == gameId)
            ?? throw new AppException("Không tìm thấy game.");
        EnsureCanManage(game);
        if (await DuplicateAsync(context, gameId, parsedChannel, version, 0))
            return Result<BuildDto>.Failure("Phiên bản đã tồn tại trên kênh này.");

        var build = new GameBuild
        {
            GameId = gameId,
            Version = version.Trim(),
            Channel = parsedChannel,
            PatchNotes = string.IsNullOrWhiteSpace(patchNotes) ? null : patchNotes.Trim(),
            FilePath = string.IsNullOrWhiteSpace(filePath) ? null : filePath.Trim(),
            ReleasedAt = null
        };

        context.GameBuilds.Add(build);
        await context.SaveChangesAsync();
        if (upload != null) await PackageStorage.UploadAsync(context, build, upload);

        await transaction.CommitAsync(upload?.Cancellation ?? default);
        await _logService.WriteAsync(
            action: "CreateBuild",
            details: $"Tạo build '{build.Version}' cho game '{game.Title}' (Id={gameId})",
            userId: _currentUser.UserId,
            entityName: nameof(GameBuild),
            entityId: build.Id);

        return Result<BuildDto>.Success(ToDto(build, game.Title));
    }

    public async Task<Result> UpdateBuildAsync(int buildId, string version, string channel, string? patchNotes, string? filePath,
        PackageUpload? upload = null)
    {
        var validation = Validate(version, channel, patchNotes, filePath);
        if (validation is not null)
        {
            return Result.Failure(validation);
        }

        var parsedChannel = Enum.Parse<BuildChannel>(channel.Trim(), ignoreCase: true);

        await using var context = await _contextFactory.CreateDbContextAsync();

        await using var transaction = await context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var build = await context.GameBuilds
            .Include(b => b.Game)
            .FirstOrDefaultAsync(b => b.Id == buildId);

        if (build is null)
        {
            throw new AppException($"Không tìm thấy build với Id = {buildId}.");
        }

        EnsureCanManage(build.Game);
        if (Locked(build)) return Result.Failure("Bản đang chờ duyệt hoặc đã hẹn giờ.");
        if (Published(build)) return Result.Failure("Bản đã phát hành không thể chỉnh sửa. Hãy tạo bản mới.");
        if (await DuplicateAsync(context, build.GameId, parsedChannel, version, build.Id))
            return Result.Failure("Phiên bản đã tồn tại trên kênh này.");

        build.SubmittedAt = build.ApprovedAt = null;
        build.Rejection = null;
        build.ReleasedAt = null;
        build.Version = version.Trim();
        build.Channel = parsedChannel;
        build.PatchNotes = string.IsNullOrWhiteSpace(patchNotes) ? null : patchNotes.Trim();
        build.FilePath = string.IsNullOrWhiteSpace(filePath) ? null : filePath.Trim();
        build.UpdatedAt = DateTime.UtcNow;

        await context.SaveChangesAsync();
        if (upload != null) await PackageStorage.UploadAsync(context, build, upload);

        await transaction.CommitAsync(upload?.Cancellation ?? default);
        await _logService.WriteAsync(
            action: "UpdateBuild",
            details: $"Cập nhật build '{build.Version}' (Id={build.Id})",
            userId: _currentUser.UserId,
            entityName: nameof(GameBuild),
            entityId: build.Id);

        return Result.Success();
    }

    public async Task<Result> DeleteBuildAsync(int buildId)
    {
        await using var context = await _contextFactory.CreateDbContextAsync();

        await using var transaction = await context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var build = await context.GameBuilds
            .Include(b => b.Game)
            .FirstOrDefaultAsync(b => b.Id == buildId);

        if (build is null)
        {
            throw new AppException($"Không tìm thấy build với Id = {buildId}.");
        }

        EnsureCanManage(build.Game);

        if (Locked(build)) return Result.Failure("Bản đang chờ duyệt hoặc đã hẹn giờ.");
        if (Published(build)) return Result.Failure("Không thể xóa bản đã phát hành.");
        context.GameBuilds.Remove(build);

        try
        {
            await context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return Result.Failure("Không thể xóa build này vì đang có dữ liệu ràng buộc.");
        }

        await transaction.CommitAsync();
        await _logService.WriteAsync(
            action: "DeleteBuild",
            details: $"Xóa build '{build.Version}' (Id={build.Id})",
            userId: _currentUser.UserId,
            entityName: nameof(GameBuild),
            entityId: build.Id);

        return Result.Success();
    }

    private static bool Published(GameBuild build) =>
        build.Channel == BuildChannel.Stable && build.ReleasedAt.HasValue;

    private static Task<bool> DuplicateAsync(PipeHubDbContext db, int gameId, BuildChannel channel,
        string version, int exceptId)
    {
        string key = version.Trim().ToUpperInvariant();
        return db.GameBuilds.AnyAsync(b => b.GameId == gameId && b.Id != exceptId &&
            b.Channel == channel && b.Version.ToUpper() == key);
    }

    public Task<Result> PublishAsync(int buildId, DateTime? expectedUpdatedAt) =>
        PublishCoreAsync(buildId, expectedUpdatedAt, false);

    private async Task<Result> PublishCoreAsync(int buildId, DateTime? expectedUpdatedAt, bool scheduled)
    {
        await using var db = await _contextFactory.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var build = await db.GameBuilds.Include(b => b.Game).SingleOrDefaultAsync(b => b.Id == buildId)
            ?? throw new AppException("Không tìm thấy phiên bản.");
        var game = build.Game;
        if (scheduled)
        {
            if (game.IsDeleted || build.ScheduledAt == null || build.ScheduledAt > DateTime.UtcNow)
                return Result.Failure("Chưa đến lịch phát hành.");
        }
        else
        {
            EnsureCanManage(game);
            if (build.ScheduledAt != null) return Result.Failure("Hãy hủy lịch trước khi phát hành ngay.");
        }
        if (!await db.Users.AnyAsync(u => u.Id == game.PublisherId && u.IsActive
            && u.DeletedAt == null && u.Role.Name == "Publisher"))
            return Result.Failure("Tài khoản không còn quyền phát hành.");
        if (build.PackageHash != null && build.ApprovedAt == null)
            return Result.Failure("Bộ cài phải được Admin duyệt trước khi phát hành.");
        if (game.Status != GameStatus.Approved) return Result.Failure("Game cần được Admin duyệt trước khi phát hành.");
        if (build.Channel != BuildChannel.Stable) return Result.Failure("Bản Beta chỉ dùng nội bộ. Hãy chuyển sang Stable.");
        if (Published(build)) return Result.Failure("Phiên bản này đã được phát hành.");
        if (build.UpdatedAt != expectedUpdatedAt) return Result.Failure("Bản nháp đã thay đổi. Hãy kiểm tra lại trước khi phát hành.");
        if (string.IsNullOrWhiteSpace(build.PatchNotes)) return Result.Failure("Hãy nhập ghi chú phát hành.");
        if (await DuplicateAsync(db, game.Id, build.Channel, build.Version, buildId))
            return Result.Failure("Phiên bản đã tồn tại trên kênh này.");

        var now = DateTime.UtcNow;
        build.ScheduledAt = null;
        build.ReleasedAt = build.UpdatedAt = now;
        if (string.IsNullOrWhiteSpace(game.ReleaseDate))
        {
            var first = await db.GameBuilds.Where(b => b.GameId == game.Id && b.Channel == BuildChannel.Stable)
                .MinAsync(b => b.ReleasedAt);
            game.ReleaseDate = (first ?? now).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        }

        // Một người vừa sở hữu vừa yêu thích game cũng chỉ nhận một thông báo.
        var recipients = await db.Users.Where(u => u.IsActive && u.DeletedAt == null && u.Role.Name == "Player" &&
            (db.Wishlists.Any(w => w.GameId == game.Id && w.UserId == u.Id) ||
             db.OrderItems.Any(i => i.GameId == game.Id && i.Order.UserId == u.Id && i.Order.Status == OrderStatus.Completed)))
            .Select(u => u.Id).ToListAsync();
        db.LogEntries.AddRange(recipients.Select(id => new LogEntry
        {
            UserId = id, Action = "Notification:GameRelease", EntityName = nameof(Game), EntityId = game.Id,
            Details = $"{game.Title} — Đã phát hành phiên bản {build.Version}. Xem ghi chú cập nhật trên trang trò chơi.",
            CreatedAt = now
        }));
        db.LogEntries.Add(new LogEntry
        {
            UserId = scheduled ? game.PublisherId : _currentUser.UserId, Action = "PublishBuild", EntityName = nameof(GameBuild), EntityId = build.Id,
            Details = $"Phát hành {game.Title} · {build.Version}", CreatedAt = now
        });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return Result.Success();
    }

    private static string? Validate(string version, string channel, string? notes, string? path)
    {
        if (notes?.Trim().Length > 4000) return "Ghi chú tối đa 4.000 ký tự.";
        if (path?.Trim().Length > 500) return "Đường dẫn tối đa 500 ký tự.";
        if (string.IsNullOrWhiteSpace(version))
        {
            return "Phiên bản không được để trống.";
        }

        if (version.Trim().Length > 50)
        {
            return "Phiên bản tối đa 50 ký tự.";
        }

        if (!Enum.GetNames<BuildChannel>().Contains(channel?.Trim(), StringComparer.OrdinalIgnoreCase))
        {
            return "Kênh phát hành không hợp lệ (chỉ nhận Stable hoặc Beta).";
        }

        return null;
    }

    /// <summary>
    /// Chặn Player và Publisher không phải chủ sở hữu game.
    /// </summary>
    private void EnsureCanManage(Game game)
    {
        if (game.IsDeleted) throw new AppException("Game đã bị xóa.");
        if (!_currentUser.UserId.HasValue)
        {
            throw new AppException("Bạn chưa đăng nhập.");
        }

        if (!_currentUser.HasPublisherAccess)
        {
            throw new AppException("Chỉ Publisher mới có quyền thao tác build.");
        }

        if (_currentUser.HasPublisherAccess && game.PublisherId != _currentUser.UserId)
        {
            throw new AppException("Bạn không có quyền thao tác trên build của game này.");
        }
    }

    private static BuildDto ToDto(GameBuild build, string gameTitle)
    {
        return new BuildDto
        {
            Id = build.Id,
            GameId = build.GameId,
            GameTitle = gameTitle,
            Version = build.Version,
            Channel = build.Channel.ToString(),
            PatchNotes = build.PatchNotes,
            PackageName = build.PackageName,
            PackageBytes = build.PackageBytes,
            SubmittedAt = build.SubmittedAt, ApprovedAt = build.ApprovedAt,
            Rejection = build.Rejection, ScheduledAt = build.ScheduledAt, PackageHash = build.PackageHash,
            FilePath = build.FilePath,
            ReleasedAt = build.ReleasedAt,
            UpdatedAt = build.UpdatedAt,
            CreatedAt = build.CreatedAt
        };
    }
}
