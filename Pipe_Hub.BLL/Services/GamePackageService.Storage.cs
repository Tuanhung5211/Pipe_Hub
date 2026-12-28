using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Pipe_Hub.BLL.Common;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.DAL.Enums;

namespace Pipe_Hub.BLL.Services;

public sealed partial class GamePackageService
{
    private sealed record Index(string Directory, int Build, string Hash, Dictionary<string, string> Files);
    private static long FreeSpace(string path) => new DriveInfo(Path.GetPathRoot(path)!).AvailableFreeSpace;
    private static string SettingsPath(Location l) => Path.Combine(l.Root, "preferences.json");

    private static void RejectLinks(string path)
    {
        if (!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\"))
            throw new AppException("Hãy sử dụng thư mục trên ổ đĩa cục bộ.");
        for (var d = new DirectoryInfo(path); d != null; d = d.Parent)
            if (d.LinkTarget != null || (d.Exists && d.Attributes.HasFlag(FileAttributes.ReparsePoint)))
                throw new AppException("Không thể quản lý game qua liên kết thư mục.");
    }

    private static async Task<StorageSettings> PreferencesAsync(Location location) =>
        File.Exists(SettingsPath(location))
            ? JsonSerializer.Deserialize<StorageSettings>(await File.ReadAllTextAsync(SettingsPath(location))) ?? new()
            : new();

    public async Task ConfigureAsync(int gameId, StorageSettings settings)
    {
        var location = await ResolveAsync(gameId);
        if (settings.Directory != null)
        {
            var absolute = Path.GetFullPath(settings.Directory);
            RejectLinks(absolute);
            if (!Directory.Exists(absolute)) throw new AppException("Thư mục cài đặt không tồn tại.");
            settings = settings with { Directory = absolute };
        }
        await SaveSettingsAsync(location, settings);
    }

    private static async Task SaveSettingsAsync(Location location, StorageSettings settings)
    {
        Directory.CreateDirectory(location.Root);
        var temp = SettingsPath(location) + "." + Guid.NewGuid().ToString("N");
        try
        {
            await File.WriteAllTextAsync(temp, JsonSerializer.Serialize(settings));
            File.Move(temp, SettingsPath(location), true);
        }
        finally { File.Delete(temp); }
    }

    private static async Task DisableUpdatesAsync(Location location)
    {
        var settings = await PreferencesAsync(location);
        if (settings.Automatic) await SaveSettingsAsync(location, settings with { Automatic = false });
    }

    // Check the marker without reading every file hash during each maintenance tick.
    private static bool HasIndex(Location location, InstalledGame installed)
    {
        var prefix = $"build-{installed.BuildId}-";
        for (var d = new FileInfo(installed.Executable).Directory; d != null; d = d.Parent)
            if (d.Name.StartsWith(prefix, StringComparison.Ordinal) &&
                Guid.TryParseExact(d.Name[prefix.Length..], "N", out _) &&
                File.Exists(Path.Combine(location.Root, d.Name + ".json"))) return true;
        return false;
    }

    private static async Task<string> Digest(string path, CancellationToken token = default)
    {
        await using var file = File.OpenRead(path);
        return Convert.ToHexString(await SHA256.HashDataAsync(file, token));
    }

    private static async Task SaveIndexAsync(Location location, string folder, GamePackage package, CancellationToken token)
    {
        var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
            files[Path.GetRelativePath(folder, file)] = await Digest(file, token);
        var index = new Index(folder, package.BuildId, package.Hash, files);
        var name = Path.Combine(location.Root, Path.GetFileName(folder) + ".json");
        await File.WriteAllTextAsync(name, JsonSerializer.Serialize(index), token);
    }

    private static string SafeFile(Index index, string relative)
    {
        var file = Path.GetFullPath(Path.Combine(index.Directory, relative));
        if (!file.StartsWith(index.Directory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new AppException("Đường dẫn ngoài thư mục đã cài.");
        RejectLinks(Path.GetDirectoryName(file)!);
        if (new FileInfo(file).LinkTarget != null) throw new AppException("Không thao tác trên liên kết tệp.");
        return file;
    }

    private static async Task<List<(string Path, Index Data)>> Indexes(Location l)
    {
        var list = new List<(string, Index)>();
        if (!Directory.Exists(l.Root)) return list;
        foreach (var path in Directory.EnumerateFiles(l.Root, "build-*.json"))
        {
            var index = JsonSerializer.Deserialize<Index>(await File.ReadAllTextAsync(path));
            if (index == null || !Directory.Exists(index.Directory)) continue;
            string name = Path.GetFileName(index.Directory);
            if (name != Path.GetFileNameWithoutExtension(path) ||
                !name.StartsWith($"build-{index.Build}-") || !Guid.TryParseExact(name.Split('-').Last(), "N", out _))
                throw new AppException("Thông tin cài đặt không hợp lệ.");
            RejectLinks(index.Directory);
            list.Add((path, index));
        }
        return list;
    }

    private static IEnumerable<FileInfo> CachedFiles(Location l) =>
        Directory.Exists(l.Root) ? new DirectoryInfo(l.Root).EnumerateFiles("download-*")
            .Where(f => System.Text.RegularExpressions.Regex.IsMatch(f.Name,
                @"^download-\d+-[A-F0-9]{64}\.(zip|exe|msi)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            : [];

    public async Task<GameStorage> StorageAsync(int gameId)
    {
        var location = await ResolveAsync(gameId);
        var settings = await PreferencesAsync(location);
        var destination = settings.Directory ?? location.Root;
        var installed = await ReadInstalledAsync(location, true);
        var indexes = await Indexes(location);
        long total = await Task.Run(() => indexes.Sum(pair => pair.Data.Files.Keys.Sum(key =>
        {
            var file = new FileInfo(SafeFile(pair.Data, key));
            return file.Exists ? file.Length : 0;
        })));
        bool managed = indexes.Any(i => installed?.Executable.StartsWith(i.Data.Directory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) == true);
        return new GameStorage(destination, FreeSpace(destination), total, CachedFiles(location).Sum(f => f.Length),
            managed, managed && settings.Automatic, installed);
    }

    public async Task CleanCacheAsync(int gameId)
    {
        var location = await ResolveAsync(gameId);
        foreach (var file in CachedFiles(location)) file.Delete();
    }

    public async Task<int> RepairAsync(int gameId, CancellationToken token)
    {
        var location = await ResolveAsync(gameId, null, token);
        var installed = await ReadInstalledAsync(location, true) ?? throw new AppException("Chưa cài game.");
        var index = (await Indexes(location)).FirstOrDefault(i =>
            installed.Executable.StartsWith(i.Data.Directory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)).Data;
        if (index == null) throw new AppException("Hãy dùng trình sửa chữa của nhà phát hành.");
        var damaged = new List<string>();
        foreach (var (name, digest) in index.Files)
        {
            token.ThrowIfCancellationRequested();
            var file = SafeFile(index, name);
            if (!File.Exists(file) || await Digest(file, token) != digest) damaged.Add(name);
        }
        if (damaged.Count == 0) return 0;

        await using var db = await factory.CreateDbContextAsync(token);
        var build = await db.GameBuilds.AsNoTracking().SingleOrDefaultAsync(b =>
            b.Id == installed.BuildId && b.GameId == gameId && b.PackageHash == installed.PackageHash &&
            b.Channel == BuildChannel.Stable && b.ReleasedAt <= DateTime.UtcNow &&
            !b.Game.IsDeleted && b.Game.Status == GameStatus.Approved, token);
        if (build?.PackageName == null) throw new AppException("Phiên bản đã cài không còn được phát hành.");
        var source = location with { Package = new(build.Id, build.Version, build.PackageName, build.PackageBytes!.Value, build.PackageHash!) };
        if (!File.Exists(source.Cache) || await Digest(source.Cache, token) != installed.PackageHash)
        {
            var temp = source.Cache + "." + Guid.NewGuid().ToString("N");
            try
            {
                await using (var output = File.Create(temp))
                {
                    await foreach (var chunk in db.BuildChunks.AsNoTracking().Where(c => c.BuildId == build.Id)
                        .OrderBy(c => c.Sequence).AsAsyncEnumerable().WithCancellation(token))
                        await output.WriteAsync(chunk.Data, token);
                }
                if (await Digest(temp, token) != installed.PackageHash) throw new AppException("Bộ cài lỗi.");
                MarkDownload(temp);
                File.Move(temp, source.Cache, true);
            }
            finally { File.Delete(temp); }
        }
        await using var input = await VerifiedAsync(source, token);
        using var zip = new ZipArchive(input, ZipArchiveMode.Read);
        var entries = zip.Entries.ToDictionary(e => e.FullName.Replace('/', Path.DirectorySeparatorChar));
        foreach (var name in damaged)
        {
            var target = SafeFile(index, name);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            var temp = target + "." + Guid.NewGuid().ToString("N");
            try
            {
                await using (var file = File.Create(temp))
                await using (var data = entries[name].Open()) await data.CopyToAsync(file, token);
                if (await Digest(temp, token) != index.Files[name]) throw new AppException("Tệp khôi phục không đúng phiên bản.");
                if (target == installed.Executable) MarkDownload(temp);
                if (File.Exists(target)) File.Replace(temp, target, target + ".bak-" + Guid.NewGuid().ToString("N"));
                else File.Move(temp, target);
            }
            finally { File.Delete(temp); }
        }
        return damaged.Count;
    }

    public async Task UninstallAsync(int gameId)
    {
        var location = await ResolveAsync(gameId);
        var installed = await ReadInstalledAsync(location, true);
        var indexes = await Indexes(location);
        if (installed != null && File.Exists(installed.Executable) &&
            !indexes.Any(i => installed.Executable.StartsWith(i.Data.Directory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)))
            throw new AppException("Hãy gỡ game bằng Windows trước khi xóa liên kết.");
        foreach (var (path, index) in indexes)
        {
            foreach (var (key, hash) in index.Files)
            {
                var file = SafeFile(index, key);
                if (!File.Exists(file) || await Digest(file) != hash) continue;
                File.Delete(file);
                var folder = Path.GetDirectoryName(file)!;
                while (folder != index.Directory && !Directory.EnumerateFileSystemEntries(folder).Any())
                {
                    Directory.Delete(folder);
                    folder = Path.GetDirectoryName(folder)!;
                }
            }
            if (!Directory.EnumerateFileSystemEntries(index.Directory).Any()) Directory.Delete(index.Directory);
            File.Delete(path);
        }
        await DisableUpdatesAsync(location);
        File.Delete(location.Manifest);
    }
}
