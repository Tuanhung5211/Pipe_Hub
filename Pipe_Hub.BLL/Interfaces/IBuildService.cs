using Pipe_Hub.BLL.Common;
using Pipe_Hub.BLL.DTOs;

namespace Pipe_Hub.BLL.Interfaces;

/// <summary>
/// Service quản lý GameBuild (bản phát hành) của game.
/// Chỉ Publisher chủ sở hữu game (hoặc Admin) mới thao tác được.
/// </summary>
public interface IBuildService
{
    Task<Result> SubmitPackageAsync(int id, DateTime? revision);
    Task<IReadOnlyList<BuildDto>> PendingPackagesAsync();
    Task<Result> ReviewPackageAsync(int id, DateTime? revision, bool accept, string? reason = null);
    Task<Result> ScheduleAsync(int id, DateTime? revision, DateTime? utc);
    Task ReleaseDueAsync();

    /// <summary>Thông tin công khai, không bao gồm đường dẫn nội bộ của nhà phát hành.</summary>
    Task<IReadOnlyList<BuildDto>> GetPublicReleasesAsync(int gameId);

    /// <summary>
    /// Lấy danh sách build của 1 game. Ném AppException nếu không có quyền.
    /// </summary>
    Task<IReadOnlyList<BuildDto>> GetBuildsByGameAsync(int gameId);

    /// <summary>
    /// Công bố bản Stable đã lưu của game được duyệt.</summary>
    Task<Result> PublishAsync(int buildId, DateTime? expectedUpdatedAt);

    /// <summary>
    /// Tạo bản nháp mới cho game. Chỉ Publisher chủ sở hữu (hoặc Admin).
    /// </summary>
    Task<Result<BuildDto>> CreateBuildAsync(int gameId, string version, string channel, string? patchNotes, string? filePath,
        PackageUpload? upload = null);

    /// <summary>
    /// Cập nhật build. Chỉ Publisher chủ sở hữu (hoặc Admin).
    /// </summary>
    Task<Result> UpdateBuildAsync(int buildId, string version, string channel, string? patchNotes, string? filePath,
        PackageUpload? upload = null);

    /// <summary>
    /// Xóa build (hard delete). Chỉ Publisher chủ sở hữu (hoặc Admin).
    /// </summary>
    Task<Result> DeleteBuildAsync(int buildId);
}
