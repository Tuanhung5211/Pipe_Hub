using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using Pipe_Hub.BLL.Common;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.BLL.Mappings;
using Pipe_Hub.BLL.Security;
using Pipe_Hub.DAL.Data;
using Pipe_Hub.DAL.Entities;

namespace Pipe_Hub.BLL.Services;

/// <summary>
/// Service quản lý người dùng dành riêng cho Admin — CRUD User, đổi Role, khoá/mở khoá.
/// Tách biệt với IUserService (chỉ dùng cho chính user đang đăng nhập).
/// </summary>
public class UserManagementService : IUserManagementService
{
    private readonly IDbContextFactory<PipeHubDbContext> _contextFactory;
    private readonly CurrentUserContext _currentUser;
    private readonly ILogService _logService;

    public UserManagementService(
        IDbContextFactory<PipeHubDbContext> contextFactory,
        CurrentUserContext currentUser,
        ILogService logService)
    {
        _contextFactory = contextFactory;
        _currentUser = currentUser;
        _logService = logService;
    }

    /// <summary>Chặn mọi thao tác nếu người gọi không phải Admin.</summary>
    private void EnsureAdmin()
    {
        if (!_currentUser.IsAdmin)
        {
            throw new AppException("Chỉ Admin mới có quyền quản lý người dùng.");
        }
    }

    public async Task<IReadOnlyList<UserDto>> GetAllUsersAsync(bool deleted = false)
    {
        EnsureAdmin();

        await using var context = await _contextFactory.CreateDbContextAsync();

        var users = await context.Users
            .AsNoTracking()
            .Where(u => (u.DeletedAt != null) == deleted)
            .Include(u => u.Role)
            .OrderBy(u => u.Id)
            .ToListAsync();

        return users.Select(u => u.ToDto()).ToList();
    }

    public async Task<Result> SetDeletedAsync(int userId, bool deleted)
    {
        EnsureAdmin();
        if (userId == _currentUser.UserId)
            return Result.Failure("Không thể xóa tài khoản đang đăng nhập.");

        await using var context = await _contextFactory.CreateDbContextAsync();
        var now = DateTime.UtcNow;
        // Tách khỏi IsActive để không mở khóa tài khoản khi khôi phục.
        var changed = await context.Users
            .Where(u => u.Id == userId && (u.DeletedAt == null) == deleted)
            .ExecuteUpdateAsync(set => set
                .SetProperty(u => u.DeletedAt, deleted ? now : (DateTime?)null)
                .SetProperty(u => u.UpdatedAt, now));
        if (changed != 1) return Result.Failure("Tài khoản đã thay đổi. Vui lòng làm mới danh sách.");

        _ = _logService.WriteAsync(deleted ? "DeleteUser" : "RestoreUser",
            $"Admin '{_currentUser.Username}' {(deleted ? "xóa mềm" : "khôi phục")} tài khoản #{userId}",
            userId: _currentUser.UserId, entityName: nameof(User), entityId: userId);
        return Result.Success();
    }

    public async Task<Result<UserDto>> CreateUserAsync(string username, string email, string password, string fullName, int roleId, bool isActive)
    {
        EnsureAdmin();

        if (string.IsNullOrWhiteSpace(username) ||
            string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(password) ||
            string.IsNullOrWhiteSpace(fullName))
        {
            return Result<UserDto>.Failure("Vui lòng nhập đầy đủ thông tin.");
        }

        username = username.Trim();
        email = email.Trim();
        fullName = fullName.Trim();

        if (username.Length < 3 || username.Length > 50)
        {
            return Result<UserDto>.Failure("Tên đăng nhập phải từ 3 đến 50 ký tự.");
        }

        if (password.Length < 6)
        {
            return Result<UserDto>.Failure("Mật khẩu phải từ 6 ký tự trở lên.");
        }

        if (email.Length > 100)
        {
            return Result<UserDto>.Failure("Email tối đa 100 ký tự.");
        }

        if (!MailAddress.TryCreate(email, out _))
        {
            return Result<UserDto>.Failure("Email không đúng định dạng.");
        }

        if (fullName.Length > 100)
        {
            return Result<UserDto>.Failure("Họ tên tối đa 100 ký tự.");
        }

        await using var context = await _contextFactory.CreateDbContextAsync();

        if (await context.Users.AnyAsync(u => u.Username == username))
        {
            return Result<UserDto>.Failure("Tên đăng nhập đã tồn tại.");
        }

        if (await context.Users.AnyAsync(u => u.Email == email))
        {
            return Result<UserDto>.Failure("Email đã được sử dụng.");
        }

        var role = await context.Roles.FirstOrDefaultAsync(r => r.Id == roleId);

        if (role is null)
        {
            return Result<UserDto>.Failure("Vai trò không tồn tại.");
        }

        // Transaction: tạo User (+ ví cho Player và Publisher) cùng lúc.
        await using var transaction = await context.Database.BeginTransactionAsync();
        try
        {
            var newUser = new User
            {
                Username = username,
                Email = email,
                PasswordHash = await Task.Run(() => PasswordHasher.Hash(password)),
                FullName = fullName,
                RoleId = roleId,
                IsActive = isActive
            };

            context.Users.Add(newUser);
            await context.SaveChangesAsync();

            if (role.Name is "Player" or "Publisher")
            {
                context.Wallets.Add(new Wallet
                {
                    UserId = newUser.Id,
                    Balance = 0m
                });
                await context.SaveChangesAsync();
            }

            await transaction.CommitAsync();

            // Load Role cho DTO
            newUser.Role = role;

            _ = _logService.WriteAsync(
                action: "CreateUser",
                details: $"Admin '{_currentUser.Username}' tạo user '{newUser.Username}' (Id={newUser.Id})",
                userId: _currentUser.UserId,
                entityName: nameof(User),
                entityId: newUser.Id);

            return Result<UserDto>.Success(newUser.ToDto());
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<Result<UserDto>> UpdateUserAsync(int userId, string email, string fullName, int roleId, bool isActive)
    {
        EnsureAdmin();

        if (string.IsNullOrWhiteSpace(email))
        {
            return Result<UserDto>.Failure("Email không được để trống.");
        }

        var cleanEmail = email.Trim();

        if (cleanEmail.Length > 100)
        {
            return Result<UserDto>.Failure("Email tối đa 100 ký tự.");
        }

        if (!MailAddress.TryCreate(cleanEmail, out _))
        {
            return Result<UserDto>.Failure("Email không đúng định dạng.");
        }

        if (string.IsNullOrWhiteSpace(fullName))
        {
            return Result<UserDto>.Failure("Họ tên không được để trống.");
        }

        if (fullName.Length > 100)
        {
            return Result<UserDto>.Failure("Họ tên tối đa 100 ký tự.");
        }

        await using var context = await _contextFactory.CreateDbContextAsync();

        var user = await context.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == userId && u.DeletedAt == null);

        if (user is null)
        {
            throw new AppException($"Không tìm thấy người dùng với Id = {userId}.");
        }

        // Chặn Admin tự tước quyền / tự khoá chính mình qua form sửa.
        if (userId == _currentUser.UserId)
        {
            if (user.RoleId != roleId || user.IsActive != isActive)
            {
                return Result<UserDto>.Failure("Không thể tự thay đổi quyền hoặc trạng thái hoạt động của chính mình.");
            }
        }

        var emailTaken = await context.Users
            .AnyAsync(u => u.Email == cleanEmail && u.Id != userId);

        if (emailTaken)
        {
            return Result<UserDto>.Failure("Email đã được sử dụng bởi tài khoản khác.");
        }

        var role = await context.Roles.FirstOrDefaultAsync(r => r.Id == roleId);

        if (role is null)
        {
            return Result<UserDto>.Failure("Vai trò không tồn tại.");
        }

        user.Email = cleanEmail;
        user.FullName = fullName.Trim();
        if (user.RoleId != roleId) user.CanPublish = user.Role.Name == "Player" && role.Name == "Publisher";
        user.RoleId = roleId;
        user.IsActive = isActive;
        user.UpdatedAt = DateTime.UtcNow;

        // Tài khoản có quyền chơi chưa có ví → tạo Wallet (Balance = 0).
        // Dùng lại biến 'role' đã load ở trên (chính là Role mới).
        if (role.Name is "Player" or "Publisher")
        {
            var hasWallet = await context.Wallets.AnyAsync(w => w.UserId == userId);
            if (!hasWallet)
            {
                context.Wallets.Add(new Wallet { UserId = userId, Balance = 0 });
            }
        }

        await context.SaveChangesAsync();

        _ = _logService.WriteAsync(
            action: "UpdateUser",
            details: $"Admin '{_currentUser.Username}' cập nhật user '{user.Username}' (Id={user.Id})",
            userId: _currentUser.UserId,
            entityName: nameof(User),
            entityId: user.Id);

        // Load lại Role để map DTO đúng RoleName mới.
        user.Role = role;

        return Result<UserDto>.Success(user.ToDto());
    }

    public async Task<Result> ChangeRoleAsync(int userId, int roleId)
    {
        EnsureAdmin();

        if (userId == _currentUser.UserId)
        {
            throw new AppException("Không thể tự đổi Role của mình.");
        }

        await using var context = await _contextFactory.CreateDbContextAsync();

        var user = await context.Users.FirstOrDefaultAsync(u => u.Id == userId && u.DeletedAt == null);

        if (user is null)
        {
            throw new AppException($"Không tìm thấy người dùng với Id = {userId}.");
        }

        var role = await context.Roles.FirstOrDefaultAsync(r => r.Id == roleId);
        if (role is null) return Result.Failure("Vai trò không tồn tại.");
        if (user.RoleId == roleId) return Result.Success();

        user.CanPublish = role.Name == "Publisher" && await context.Roles.AnyAsync(r => r.Id == user.RoleId && r.Name == "Player");
        user.RoleId = roleId;
        user.UpdatedAt = DateTime.UtcNow;

        if (role.Name is "Player" or "Publisher" && !await context.Wallets.AnyAsync(w => w.UserId == userId))
            context.Wallets.Add(new Wallet { UserId = userId, Balance = 0 });

        await context.SaveChangesAsync();

        _ = _logService.WriteAsync(
            action: "ChangeRole",
            details: $"Admin '{_currentUser.Username}' đổi Role của user '{user.Username}' (Id={user.Id}) thành RoleId={roleId}",
            userId: _currentUser.UserId,
            entityName: nameof(User),
            entityId: user.Id);

        return Result.Success();
    }

    public async Task<Result> SetActiveStatusAsync(int userId, bool isActive)
    {
        EnsureAdmin();

        if (userId == _currentUser.UserId)
        {
            throw new AppException("Không thể tự khoá tài khoản của mình.");
        }

        await using var context = await _contextFactory.CreateDbContextAsync();

        var user = await context.Users.FirstOrDefaultAsync(u => u.Id == userId && u.DeletedAt == null);

        if (user is null)
        {
            throw new AppException($"Không tìm thấy người dùng với Id = {userId}.");
        }

        user.IsActive = isActive;
        user.UpdatedAt = DateTime.UtcNow;
        await context.SaveChangesAsync();

        _ = _logService.WriteAsync(
            action: "SetActiveStatus",
            details: $"Admin '{_currentUser.Username}' {(isActive ? "mở khoá" : "khoá")} tài khoản '{user.Username}' (Id={user.Id})",
            userId: _currentUser.UserId,
            entityName: nameof(User),
            entityId: user.Id);

        return Result.Success();
    }

    /// <summary>
    /// Admin nâng cấp tài khoản Player lên Role Publisher (chỉ Publisher mới được phát hành game),
    /// đồng thời giữ nguyên ví, thư viện và mọi chức năng người chơi.
    /// Thu hồi trả tài khoản đã nâng cấp về Role Player; không đổi dữ liệu người chơi.
    /// </summary>
    public async Task<Result> SetPublishAccessAsync(int userId, bool canPublish)
    {
        EnsureAdmin();

        if (userId == _currentUser.UserId && !canPublish)
            throw new AppException("Không thể tự thu hồi quyền phát hành của mình.");

        await using var context = await _contextFactory.CreateDbContextAsync();
        var user = await context.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == userId && u.DeletedAt == null);

        if (user is null)
            throw new AppException($"Không tìm thấy người dùng với Id = {userId}.");

        if (canPublish && !string.Equals(user.Role?.Name, "Player", StringComparison.OrdinalIgnoreCase))
            return Result.Failure("Chỉ có thể nâng cấp quyền phát hành cho tài khoản Player.");
        if (!canPublish && (!user.CanPublish || user.Role?.Name != "Publisher"))
            return Result.Failure("Chỉ thu hồi được quyền phát hành đã cấp cho tài khoản nâng cấp.");

        var targetRoleName = canPublish ? "Publisher" : "Player";
        var role = await context.Roles.FirstOrDefaultAsync(r => r.Name == targetRoleName);
        if (role is null) return Result.Failure($"Vai trò {targetRoleName} không tồn tại.");

        if (user.RoleId == role.Id && user.CanPublish == canPublish)
            return Result.Success();

        user.RoleId = role.Id;
        user.Role = role;
        user.CanPublish = canPublish;
        user.UpdatedAt = DateTime.UtcNow;

        await context.SaveChangesAsync();

        _ = _logService.WriteAsync(
            action: canPublish ? "GrantPublishAccess" : "RevokePublishAccess",
            details: $"Admin '{_currentUser.Username}' {(canPublish ? "nâng cấp" : "thu hồi")} quyền phát hành của user '{user.Username}' (Id={user.Id}) → Role={role.Name}",
            userId: _currentUser.UserId,
            entityName: nameof(User),
            entityId: user.Id);

        return Result.Success();
    }

    public async Task<IReadOnlyList<RoleDto>> GetAllRolesAsync()
    {
        EnsureAdmin();

        await using var context = await _contextFactory.CreateDbContextAsync();

        var roles = await context.Roles
            .OrderBy(r => r.Id)
            .ToListAsync();

        return roles.Select(r => new RoleDto
        {
            Id = r.Id,
            Name = r.Name,
            Description = r.Description
        }).ToList();
    }
}
