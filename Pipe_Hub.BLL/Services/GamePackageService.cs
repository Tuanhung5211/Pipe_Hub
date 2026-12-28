using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Pipe_Hub.BLL.Common;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.BLL.Security;
using Pipe_Hub.DAL.Data;
using Pipe_Hub.DAL.Enums;

namespace Pipe_Hub.BLL.Services;

public sealed partial class GamePackageService(IDbContextFactory<PipeHubDbContext> factory, CurrentUserContext user,
    string? libraryRoot = null) : IGamePackageService
{
    private sealed record Location(int UserId, string Root, GamePackage? Package)
    {
        public string Partial => Cache + ".partial";
        public string Manifest => Path.Combine(Root, "installed.json");
        public string Cache => Path.Combine(Root, $"download-{Package!.BuildId}-{Package.Hash}{Path.GetExtension(Package.FileName)}");
    }

    // Không nhận đường dẫn lưu từ Publisher. Mỗi DB, tài khoản và game có vùng cài riêng.
    private async Task<Location> ResolveAsync(int gameId, GamePackage? expected = null, CancellationToken token = default)
    {
        if (!user.HasPlayerAccess || user.UserId is not int uid) throw new AppException("Hãy đăng nhập tài khoản người chơi.");
        await using var db = await factory.CreateDbContextAsync(token);
        var owned = await db.OrderItems.AnyAsync(i => i.GameId == gameId &&
            i.Order.UserId == uid && i.Order.Status == OrderStatus.Completed &&
            i.Order.User.IsActive && i.Order.User.DeletedAt == null, token);
        if (!owned) throw new AppException("Bạn chưa sở hữu trò chơi này.");
        var now = DateTime.UtcNow;
        var package = await db.GameBuilds.AsNoTracking()
            .Where(b => b.GameId == gameId && b.Channel == BuildChannel.Stable && b.ReleasedAt <= now
                && b.Game.Status == GameStatus.Approved && !b.Game.IsDeleted
                && b.PackageName != null && b.PackageBytes > 0 && b.PackageHash != null)
            .OrderByDescending(b => b.ReleasedAt).ThenByDescending(b => b.Id)
            .Select(b => new GamePackage(b.Id, b.Version, b.PackageName!, b.PackageBytes!.Value, b.PackageHash!))
            .FirstOrDefaultAsync(token);
        if (uid != user.UserId || !user.HasPlayerAccess) throw new OperationCanceledException();
        if (expected != null && package != expected) throw new AppException("Bộ cài đã thay đổi hoặc ngừng phát hành. Hãy làm mới Thư viện.");
        if (package != null && (package.Hash.Length != 64 || !package.Hash.All(Uri.IsHexDigit)
            || Path.GetExtension(package.FileName).ToLowerInvariant() is not (".zip" or ".exe" or ".msi")))
            throw new AppException("Thông tin bộ cài không hợp lệ.");
        var connection = db.Database.GetDbConnection();
        var scope = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{connection.DataSource}|{connection.Database}")))[..16];
        var root = libraryRoot ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PipeHub", "Library");
        return new Location(uid, Path.GetFullPath(Path.Combine(root, scope, uid.ToString(), gameId.ToString())), package);
    }

    private static async Task<InstalledGame?> ReadInstalledAsync(Location location, bool includeMissing = false)
    {
        try
        {
            if (!File.Exists(location.Manifest)) return null;
            var game = JsonSerializer.Deserialize<InstalledGame>(await File.ReadAllTextAsync(location.Manifest));
            return game != null && (includeMissing || File.Exists(game.Executable)) ? game : null;
        }
        catch (JsonException) { return null; }
    }

    public async Task<PackageState> GetStateAsync(int gameId)
    {
        var location = await ResolveAsync(gameId);
        var downloaded = location.Package != null && File.Exists(location.Cache) &&
            new FileInfo(location.Cache).Length == location.Package.Bytes;
        var partial = location.Package != null ? new FileInfo(location.Partial) : null;
        var installed = await ReadInstalledAsync(location);
        return new PackageState(location.Package, installed, downloaded)
        {
            Automatic = installed != null && (await PreferencesAsync(location)).Automatic && HasIndex(location, installed),
            ResumeBytes = partial is { Exists: true } ? CompleteBytes(partial.Length, location.Package!.Bytes) : 0
        };
    }

    // A stopped write can leave a fraction of the last SQL chunk. Re-fetch just that chunk.
    private static long CompleteBytes(long length, long total) =>
        length > total ? 0 : length == total ? total : length - length % PackageStorage.ChunkSize;

    public async Task DiscardPartialAsync(int gameId, GamePackage package)
    {
        var location = await ResolveAsync(gameId, package);
        File.Delete(location.Partial);
    }

    public async Task DownloadAsync(int gameId, GamePackage package, IProgress<int> progress, CancellationToken token,
        bool resumable = false)
    {
        var location = await ResolveAsync(gameId, package, token);
        Directory.CreateDirectory(location.Root);
        var temp = resumable ? location.Partial : Path.Combine(location.Root, Guid.NewGuid().ToString("N") + ".partial");
        bool discard = !resumable;
        try
        {
            await using var db = await factory.CreateDbContextAsync(token);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            long bytes;
            await using (var stream = new FileStream(temp, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 81920, true))
            {
                bytes = CompleteBytes(stream.Length, package.Bytes);
                if (FreeSpace(location.Root) < package.Bytes - bytes) throw new AppException("Ổ đĩa lưu bộ cài không đủ chỗ.");
                stream.SetLength(bytes);
                if (bytes > 0)
                {
                    byte[] buffer = new byte[81920];
                    int read;
                    while ((read = await stream.ReadAsync(buffer, token)) > 0) hash.AppendData(buffer, 0, read);
                    progress.Report((int)(100 * bytes / package.Bytes));
                }
                int first = (int)((bytes + PackageStorage.ChunkSize - 1) / PackageStorage.ChunkSize);
                int sequence = first;
                var chunks = db.BuildChunks.AsNoTracking().Where(c => c.BuildId == package.BuildId && c.Sequence >= first)
                    .OrderBy(c => c.Sequence).AsAsyncEnumerable();
                await foreach (var chunk in chunks.WithCancellation(token))
                {
                    token.ThrowIfCancellationRequested();
                    if (chunk.Sequence != sequence++ || chunk.Data.Length != Math.Min(PackageStorage.ChunkSize, package.Bytes - bytes))
                    {
                        discard = true;
                        throw new AppException("Dữ liệu tải về không đầy đủ.");
                    }
                    hash.AppendData(chunk.Data);
                    await stream.WriteAsync(chunk.Data, token);
                    bytes += chunk.Data.Length;
                    progress.Report((int)(100 * bytes / package.Bytes));
                }
            }
            token.ThrowIfCancellationRequested();
            if (bytes != package.Bytes || Convert.ToHexString(hash.GetHashAndReset()) != package.Hash)
            {
                discard = true;
                throw new AppException("Bộ cài không khớp mã SHA-256. Đã bỏ dữ liệu lỗi. Hãy tải lại từ đầu.");
            }
            if (location != await ResolveAsync(gameId, package, token)) throw new OperationCanceledException();
            MarkDownload(temp);
            token.ThrowIfCancellationRequested();
            File.Move(temp, location.Cache, true);
        }
        finally { if (discard) File.Delete(temp); }
    }

    private static void MarkDownload(string file)
    {
        if (OperatingSystem.IsWindows())
            File.WriteAllText(file + ":Zone.Identifier", "[ZoneTransfer]\r\nZoneId=3\r\n");
    }

    private static async Task<FileStream> VerifiedAsync(Location location, CancellationToken token)
    {
        var stream = File.OpenRead(location.Cache);
        try
        {
            if (Convert.ToHexString(await SHA256.HashDataAsync(stream, token)) != location.Package!.Hash)
                throw new AppException("Bộ cài trên máy đã thay đổi. Hãy tải lại.");
            stream.Position = 0;
            return stream;
        }
        catch { await stream.DisposeAsync(); throw; }
    }

    public async Task<string> GetInstallerAsync(int gameId, GamePackage package, CancellationToken token)
    {
        var location = await ResolveAsync(gameId, package, token);
        if (package.Portable) throw new AppException("Hãy cài gói ZIP trong Thư viện.");
        await using var verified = await VerifiedAsync(location, token);
        return location.Cache;
    }

    public async Task InstallPortableAsync(int gameId, GamePackage package, IProgress<int> progress, CancellationToken token)
    {
        var location = await ResolveAsync(gameId, package, token);
        if (!package.Portable) throw new AppException("Hãy dùng trình cài đặt Windows.");
        await using var verified = await VerifiedAsync(location, token);
        // Thư mục mới cho mỗi lần cài. Chỉ đổi manifest sau khi giải nén và kiểm tra thành công.
        var settings = await PreferencesAsync(location);
        var destination = settings.Directory ?? location.Root;
        Directory.CreateDirectory(destination);
        RejectLinks(destination);
        using (var zip = new System.IO.Compression.ZipArchive(verified, System.IO.Compression.ZipArchiveMode.Read, true))
        {
            PackageStorage.Inspect(zip);
            if (FreeSpace(destination) < zip.Entries.Sum(e => e.Length)) throw new AppException("Ổ đĩa không đủ chỗ để giải nén trò chơi.");
        }
        verified.Position = 0;
        var folder = Path.Combine(destination, $"build-{package.BuildId}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        try
        {
            var executable = await Task.Run(() => PackageStorage.ExtractAsync(verified, folder, progress, token), token);
            MarkDownload(executable);
            await SaveIndexAsync(location, folder, package, token);
            await CommitAsync(gameId, location, executable, token);
        }
        catch
        {
            Directory.Delete(folder, recursive: true);
            throw;
        }
    }

    public async Task RegisterInstalledAsync(int gameId, GamePackage package, string executable)
    {
        var location = await ResolveAsync(gameId, package);
        if (package.Portable) throw new AppException("Hãy cài gói ZIP trong Thư viện.");
        await using var verified = await VerifiedAsync(location, default);
        if (string.Equals(Path.GetFullPath(executable), location.Cache, StringComparison.OrdinalIgnoreCase))
            throw new AppException("Chọn tệp của game đã cài, không chọn lại bộ cài.");
        await CommitAsync(gameId, location, executable, default);
        await DisableUpdatesAsync(location);
    }

    private static async Task<string> ExecutableHashAsync(string path, CancellationToken token)
    {
        if (!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\") ||
            !Path.GetExtension(path).Equals(".exe", StringComparison.OrdinalIgnoreCase))
            throw new AppException("Chọn tệp .exe của game trên máy này.");
        await using var file = File.OpenRead(path);
        try { PackageStorage.CheckExecutable(file); }
        catch (BadImageFormatException e) { throw new AppException("Tệp chạy của game không hợp lệ.", e); }
        file.Position = 0;
        return Convert.ToHexString(await SHA256.HashDataAsync(file, token));
    }

    private async Task CommitAsync(int gameId, Location location, string path, CancellationToken token)
    {
        var package = location.Package!;
        var installed = new InstalledGame(package.BuildId, package.Version, path,
            await ExecutableHashAsync(path, token), package.Hash);
        if (location != await ResolveAsync(gameId, package, token)) throw new OperationCanceledException();
        var temp = location.Manifest + "." + Guid.NewGuid().ToString("N");
        try
        {
            await File.WriteAllTextAsync(temp, JsonSerializer.Serialize(installed), token);
            token.ThrowIfCancellationRequested();
            File.Move(temp, location.Manifest, true);
        }
        finally { File.Delete(temp); }
    }

    public async Task<string> GetFolderAsync(int gameId)
    {
        var location = await ResolveAsync(gameId);
        var installed = await ReadInstalledAsync(location);
        if (installed != null && Path.IsPathFullyQualified(installed.Executable) && !installed.Executable.StartsWith(@"\\")
            && (location.Package == null || installed.PackageHash == location.Package.Hash || !File.Exists(location.Cache)))
            return Path.GetDirectoryName(installed.Executable)!;
        if (location.Package != null && File.Exists(location.Cache)) return location.Root;
        throw new AppException("Không tìm thấy thư mục game. Hãy tải lại bộ cài.");
    }

    public async Task<string> GetLaunchPathAsync(int gameId)
    {
        var location = await ResolveAsync(gameId);
        var game = await ReadInstalledAsync(location) ?? throw new AppException("Hãy cài lại game.");
        if (await ExecutableHashAsync(game.Executable, default) != game.ExecutableHash)
            throw new AppException("Tệp chạy đã thay đổi. Hãy cài lại game trước khi chơi.");
        return game.Executable;
    }
}
