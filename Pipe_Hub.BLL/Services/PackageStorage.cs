using System.IO.Compression;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Pipe_Hub.BLL.Common;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.DAL.Data;
using Pipe_Hub.DAL.Entities;

namespace Pipe_Hub.BLL.Services;

internal static class PackageStorage
{
    internal const int ChunkSize = 1024 * 1024;
    private const long MaxExpanded = 4L * 1024 * 1024 * 1024;

    // Part of the caller's draft transaction. Only one chunk is tracked at a time.
    internal static async Task UploadAsync(PipeHubDbContext db, GameBuild build, PackageUpload upload)
    {
        var token = upload.Cancellation;
        token.ThrowIfCancellationRequested();
        await using var input = new FileStream(upload.Path, FileMode.Open, FileAccess.Read, FileShare.Read,
            81920, FileOptions.Asynchronous);
        if (input.Length is <= 0 or > 1073741824) throw new AppException("Bộ cài phải có dữ liệu và không vượt quá 1 GiB.");
        try
        {
            switch (Path.GetExtension(input.Name).ToLowerInvariant())
            {
                case ".zip":
                    using (var zip = new ZipArchive(input, ZipArchiveMode.Read, true))
                        Inspect(zip);
                    break;
                case ".exe":
                    CheckExecutable(input);
                    break;
                case ".msi":
                    byte[] header = new byte[8];
                    await input.ReadExactlyAsync(header, token);
                    if (!header.SequenceEqual(Convert.FromHexString("D0CF11E0A1B11AE1")))
                        throw new AppException("Tệp không có định dạng MSI.");
                    break;
                default: throw new AppException("Chọn bộ cài EXE, MSI hoặc gói game ZIP.");
            }
        }
        catch (Exception e) when (e is InvalidDataException or EndOfStreamException or BadImageFormatException)
        {
            throw new AppException("Định dạng bộ cài không hợp lệ.", e);
        }

        await db.BuildChunks.Where(c => c.BuildId == build.Id).ExecuteDeleteAsync(token);
        input.Position = 0;
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        for (int index = 0; input.Position < input.Length; index++)
        {
            var data = new byte[(int)Math.Min(ChunkSize, input.Length - input.Position)];
            await input.ReadExactlyAsync(data, token);
            hash.AppendData(data);
            var chunk = new BuildChunk { BuildId = build.Id, Sequence = index, Data = data };
            db.BuildChunks.Add(chunk);
            await db.SaveChangesAsync(token);
            db.Entry(chunk).State = EntityState.Detached;
            upload.Progress?.Report((int)(100 * input.Position / input.Length));
        }
        build.PackageName = Path.GetFileName(input.Name);
        build.PackageBytes = input.Length;
        build.PackageHash = Convert.ToHexString(hash.GetHashAndReset());
        build.FilePath = null;
        await db.SaveChangesAsync(token);
    }

    internal static void CheckExecutable(Stream input)
    {
        using var reader = new PEReader(input, PEStreamOptions.LeaveOpen);
        if (reader.PEHeaders.PEHeader == null || !reader.PEHeaders.IsExe || reader.PEHeaders.IsDll)
            throw new AppException("Hãy chọn tệp chạy Windows hợp lệ.");
    }

    internal static string Inspect(ZipArchive zip)
    {
        if (zip.Entries.Count > 30000) throw new AppException("Gói ZIP có quá nhiều tệp.");
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var executables = new List<string>();
        long total = 0;
        foreach (var entry in zip.Entries)
        {
            var name = entry.FullName.Replace('\\', '/').TrimEnd('/');
            if (name.Length == 0 || !names.Add(name) || name.Split('/').Any(InvalidPart) ||
                (entry.ExternalAttributes & (int)FileAttributes.ReparsePoint) != 0 ||
                ((entry.ExternalAttributes >> 16) & 0xF000) == 0xA000 || entry.IsEncrypted)
                throw new AppException("ZIP chứa đường dẫn không hợp lệ, trùng tên, liên kết hoặc tệp mã hóa.");
            if (entry.Length > MaxExpanded - total) throw new AppException("Dung lượng sau giải nén vượt quá 4 GiB.");
            total += entry.Length;
            if (entry.FullName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) executables.Add(name);
        }
        if (executables.Count == 1) return executables[0];
        if (executables.FirstOrDefault(n => n.Equals("game.exe", StringComparison.OrdinalIgnoreCase)) is { } game)
            return game;
        throw new AppException("ZIP cần một tệp EXE. Nếu có nhiều tệp EXE, đặt game.exe tại thư mục gốc.");
    }

    private static bool InvalidPart(string part)
    {
        if (part.Length == 0 || part.EndsWith('.') || part.EndsWith(' ') ||
            part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || part.Contains(':')) return true;
        var stem = part.Split('.')[0].TrimEnd().ToUpperInvariant();
        return stem is "CON" or "NUL" or "AUX" or "PRN" or "CONIN$" or "CONOUT$" ||
            (stem.Length == 4 && (stem.StartsWith("COM") || stem.StartsWith("LPT")) && "0123456789¹²³".Contains(stem[3]));
    }

    internal static async Task<string> ExtractAsync(Stream input, string directory, IProgress<int> progress, CancellationToken token)
    {
        using var zip = new ZipArchive(input, ZipArchiveMode.Read, true);
        var executable = Inspect(zip);
        long total = Math.Max(1, zip.Entries.Sum(e => e.Length)), done = 0;
        var buffer = new byte[81920];
        int previous = -1;
        foreach (var entry in zip.Entries)
        {
            token.ThrowIfCancellationRequested();
            string target = Path.GetFullPath(Path.Combine(directory, entry.FullName.Replace('\\', '/')));
            if (!target.StartsWith(directory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new AppException("Đường dẫn nằm ngoài thư mục cài đặt.");
            if (entry.FullName.EndsWith('/') || entry.FullName.EndsWith('\\'))
            {
                Directory.CreateDirectory(target);
                continue;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            await using var source = entry.Open();
            await using var file = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None, buffer.Length, true);
            long remaining = entry.Length;
            int n;
            while ((n = await source.ReadAsync(buffer, token)) != 0)
            {
                if ((remaining -= n) < 0) throw new InvalidDataException();
                await file.WriteAsync(buffer.AsMemory(0, n), token);
                done += n;
                int percent = (int)(100 * done / total);
                if (percent != previous) progress.Report(previous = percent);
            }
            if (remaining != 0) throw new InvalidDataException();
        }
        return Path.GetFullPath(Path.Combine(directory, executable));
    }
}
