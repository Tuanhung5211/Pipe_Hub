using Microsoft.EntityFrameworkCore;
using Pipe_Hub.BLL.Common;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.DAL.Entities;
using Pipe_Hub.DAL.Enums;

namespace Pipe_Hub.BLL.Services;

public partial class BuildService
{
    private static bool Pending(GameBuild b) => b.SubmittedAt != null && b.ApprovedAt == null && b.Rejection == null;
    private static bool Locked(GameBuild b) => Pending(b) || b.ScheduledAt != null;

    public async Task<IReadOnlyList<BuildDto>> PendingPackagesAsync()
    {
        if (!_currentUser.IsAdmin) throw new AppException("Chỉ Admin được xem hàng đợi duyệt.");
        await using var db = await _contextFactory.CreateDbContextAsync();
        var builds = await db.GameBuilds.AsNoTracking().Include(b => b.Game).ThenInclude(g => g.Publisher)
            .Where(b => b.SubmittedAt != null && b.ApprovedAt == null && b.Rejection == null &&
                b.ReleasedAt == null && !b.Game.IsDeleted && b.PackageHash != null)
            .OrderBy(b => b.SubmittedAt).ToListAsync();
        return builds.Select(b => ToDto(b, b.Game.Title) with { Publisher = b.Game.Publisher.Username, FilePath = null }).ToList();
    }

    public Task<Result> SubmitPackageAsync(int id, DateTime? revision) =>
        ChangeAsync(id, revision, "SubmitPackage", b =>
        {
            if (b.Game.Status != GameStatus.Approved || b.Channel != BuildChannel.Stable ||
                b.PackageHash == null || string.IsNullOrWhiteSpace(b.PatchNotes))
                return "Cần game đã duyệt, bộ cài Stable và ghi chú.";
            if (Locked(b) || b.ApprovedAt != null) return "Không thể gửi lại phiên bản này.";
            b.SubmittedAt = DateTime.UtcNow;
            b.Rejection = null;
            return null;
        });

    public Task<Result> ReviewPackageAsync(int id, DateTime? revision, bool accept, string? reason = null) =>
        ChangeAsync(id, revision, accept ? "ApprovePackage" : "RejectPackage", b =>
        {
            if (!Pending(b)) return "Bộ cài không còn trong hàng đợi.";
            if (!accept && (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 300)) return "Nhập lý do từ 1 đến 300 ký tự.";
            if (accept && b.Game.Status != GameStatus.Approved) return "Hãy duyệt trang game trước.";
            b.ApprovedAt = accept ? DateTime.UtcNow : null;
            b.Rejection = accept ? null : reason!.Trim();
            return null;
        }, review: true);

    public Task<Result> ScheduleAsync(int id, DateTime? revision, DateTime? utc) =>
        ChangeAsync(id, revision, utc == null ? "CancelSchedule" : "ScheduleBuild", b =>
        {
            if (utc == null && b.ScheduledAt == null) return "Bản này chưa có lịch.";
            if (utc.HasValue)
            {
                if (utc.Value.Kind != DateTimeKind.Utc || utc <= DateTime.UtcNow) return "Chọn thời điểm trong tương lai.";
                if (b.Game.Status != GameStatus.Approved || b.Channel != BuildChannel.Stable ||
                    string.IsNullOrWhiteSpace(b.PatchNotes) || (b.PackageHash != null && b.ApprovedAt == null))
                    return "Phiên bản chưa đủ điều kiện phát hành.";
            }
            b.ScheduledAt = utc;
            return null;
        });

    private async Task<Result> ChangeAsync(int id, DateTime? revision, string action, Func<GameBuild, string?> change, bool review = false)
    {
        if (review && !_currentUser.IsAdmin) throw new AppException("Chỉ Admin được duyệt bộ cài.");
        await using var db = await _contextFactory.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var b = await db.GameBuilds.Include(x => x.Game).SingleOrDefaultAsync(x => x.Id == id)
            ?? throw new AppException("Không tìm thấy phiên bản.");
        if (!review) EnsureCanManage(b.Game);
        else if (b.Game.IsDeleted) return Result.Failure("Game đã bị xóa.");
        if (Published(b) || b.UpdatedAt != revision) return Result.Failure("Dữ liệu đã thay đổi. Hãy làm mới danh sách.");
        if (change(b) is string error) return Result.Failure(error);
        if (review && b.ApprovedAt != null)
        {
            using var hash = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
            long length = 0;
            int index = 0;
            await foreach (var chunk in db.BuildChunks.AsNoTracking().Where(c => c.BuildId == id)
                .OrderBy(c => c.Sequence).AsAsyncEnumerable())
            {
                if (chunk.Sequence != index++) return Result.Failure("Thiếu dữ liệu bộ cài.");
                hash.AppendData(chunk.Data);
                length += chunk.Data.Length;
            }
            if (length != b.PackageBytes || Convert.ToHexString(hash.GetHashAndReset()) != b.PackageHash)
                return Result.Failure("Bộ cài không khớp SHA-256. Hãy yêu cầu nhà phát hành tải lại.");
        }
        b.UpdatedAt = DateTime.UtcNow;
        string title = $"{b.Game.Title} · {b.Version}";
        db.LogEntries.Add(new LogEntry { UserId = _currentUser.UserId, EntityName = nameof(GameBuild), EntityId = id,
            Action = action, Details = $"{title} · {b.PackageHash} {b.ScheduledAt:u} {b.Rejection}" });
        if (review)
            db.LogEntries.Add(new LogEntry { UserId = b.Game.PublisherId, EntityName = nameof(GameBuild), EntityId = b.GameId,
                Action = $"Notification:{action}", Details = b.Rejection == null ? $"Đã duyệt bộ cài {title}" : $"Từ chối bộ cài {title} — {b.Rejection}" });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return Result.Success();
    }

    public async Task ReleaseDueAsync()
    {
        await using var db = await _contextFactory.CreateDbContextAsync();
        var now = DateTime.UtcNow;
        var due = await db.GameBuilds.AsNoTracking()
            .Where(b => b.ScheduledAt <= now && b.ReleasedAt == null && !b.Game.IsDeleted &&
                b.Game.Status == GameStatus.Approved && b.Game.Publisher.IsActive && b.Game.Publisher.DeletedAt == null)
            .OrderBy(b => b.ScheduledAt).ThenBy(b => b.Id).Select(b => new { b.Id, b.UpdatedAt }).ToListAsync();
        foreach (var item in due)
            await PublishCoreAsync(item.Id, item.UpdatedAt, true);
    }
}
