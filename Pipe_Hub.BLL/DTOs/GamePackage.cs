namespace Pipe_Hub.BLL.DTOs;

public record PackageUpload(string Path, IProgress<int>? Progress = null, CancellationToken Cancellation = default);
public record GamePackage(int BuildId, string Version, string FileName, long Bytes, string Hash)
{
    public bool Portable => Path.GetExtension(FileName).Equals(".zip", StringComparison.OrdinalIgnoreCase);
}

public record InstalledGame(int BuildId, string Version, string Executable, string ExecutableHash, string PackageHash);
public record StorageSettings(string? Directory = null, bool Automatic = false);
public record GameStorage(string Directory, long Free, long InstalledBytes, long CachedBytes,
    bool Managed, bool Automatic, InstalledGame? Installed);

public record PackageState(GamePackage? Available, InstalledGame? Installed, bool Downloaded)
{
    public bool Automatic { get; init; }
    public long ResumeBytes { get; init; }
    public bool Current => Available != null && Installed?.BuildId == Available.BuildId && Installed.PackageHash == Available.Hash;
}
