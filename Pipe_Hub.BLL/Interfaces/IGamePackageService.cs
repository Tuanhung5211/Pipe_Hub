using Pipe_Hub.BLL.DTOs;

namespace Pipe_Hub.BLL.Interfaces;

public interface IGamePackageService
{
    Task<GameStorage> StorageAsync(int gameId);
    Task ConfigureAsync(int gameId, StorageSettings settings);
    Task<int> RepairAsync(int gameId, CancellationToken token);
    Task UninstallAsync(int gameId);
    Task CleanCacheAsync(int gameId);
    Task<PackageState> GetStateAsync(int gameId);
    Task DownloadAsync(int gameId, GamePackage package, IProgress<int> progress, CancellationToken token,
        bool resumable = false);
    Task DiscardPartialAsync(int gameId, GamePackage package);
    Task InstallPortableAsync(int gameId, GamePackage package, IProgress<int> progress, CancellationToken token);
    Task<string> GetInstallerAsync(int gameId, GamePackage package, CancellationToken token);
    Task RegisterInstalledAsync(int gameId, GamePackage package, string executable);
    Task<string> GetFolderAsync(int gameId);
    Task<string> GetLaunchPathAsync(int gameId);
}
