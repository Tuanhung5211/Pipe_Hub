using System.IO.Compression;
using Microsoft.EntityFrameworkCore;
using Pipe_Hub.BLL.Common;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Services;
using Xunit;

namespace Pipe_Hub.Tests.Services;

public partial class CheckoutProfileWalletTests
{
    private sealed class PackageFixture : IDisposable
    {
        public string Root { get; } = Directory.CreateTempSubdirectory("PipeHub-Tests-").FullName;
        public string MakeZip(string name = "game.exe")
        {
            var path = Path.Combine(Root, Guid.NewGuid() + ".zip");
            using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
            // Use the local test runner as a PE fixture. Tests never launch any binary.
            zip.CreateEntryFromFile(Environment.ProcessPath!, name);
            using var data = zip.CreateEntry("resources/data.bin", CompressionLevel.NoCompression).Open();
            data.Write(new byte[1100000]);
            return path;
        }
        public void Dispose() => Directory.Delete(Root, true);
    }

    private void PlayerSession() => _currentUser.SetUser(_userId, "checkoutuser", "Checkout User", "Player");
    private sealed class TestProgress(Action<int>? report = null) : IProgress<int>
    {
        public void Report(int value) => report?.Invoke(value);
    }

    private async Task<BuildDto> ReleasePackageAsync(string version, string? zip)
    {
        var builds = await PublisherBuildsAsync();
        var result = await builds.CreateBuildAsync(_gameIds[0], version, "Stable", "Demo", null,
            zip == null ? null : new PackageUpload(zip));
        var build = Assert.IsType<BuildDto>(result.Data);
        if (zip != null)
        {
            Assert.True((await builds.SubmitPackageAsync(build.Id, build.UpdatedAt)).IsSuccess);
            _currentUser.SetUser(_userId, "testadmin", "Admin", "Admin");
            var pending = (await builds.PendingPackagesAsync()).Single(b => b.Id == build.Id);
            Assert.True((await builds.ReviewPackageAsync(pending.Id, pending.UpdatedAt, true)).IsSuccess);
            await PublisherBuildsAsync();
            build = (await builds.GetBuildsByGameAsync(_gameIds[0])).Single(b => b.Id == build.Id);
        }
        Assert.True((await builds.PublishAsync(build.Id, build.UpdatedAt)).IsSuccess);
        PlayerSession();
        return build;
    }

    [Fact]
    public async Task DownloadInstallUpdate_SurvivesCancelAndCorruption_AndDoesNotRequirePublisherFile()
    {
        using var files = new PackageFixture();
        var svc = new GamePackageService(_factory, _currentUser, files.Root);
        var game = _gameIds[0];
        var zip = files.MakeZip();
        await ReleasePackageAsync("1", zip);
        File.Delete(zip);
        await Assert.ThrowsAsync<AppException>(() => svc.GetStateAsync(game));
        Assert.True((await Orders().PurchaseAsync(game)).IsSuccess);
        var first = Assert.IsType<GamePackage>((await svc.GetStateAsync(game)).Available);
        var progress = new TestProgress();
        using var cts = new CancellationTokenSource();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            svc.DownloadAsync(game, first, new TestProgress(_ => cts.Cancel()), cts.Token));
        Assert.False((await svc.GetStateAsync(game)).Downloaded);
        Assert.Empty(Directory.GetFiles(files.Root, "*.partial", SearchOption.AllDirectories));
        await svc.DownloadAsync(game, first, progress, default);
        Assert.True((await svc.GetStateAsync(game)).Downloaded);
        await svc.InstallPortableAsync(game, first, progress, default);
        Assert.True((await svc.GetStateAsync(game)).Current);
        string old = await svc.GetLaunchPathAsync(game);
        Assert.True(File.Exists(old));
        await ReleasePackageAsync("notes", null);
        Assert.True((await svc.GetStateAsync(game)).Current);
        await ReleasePackageAsync("2", files.MakeZip());
        var state = await svc.GetStateAsync(game);
        Assert.False(state.Current);
        var next = Assert.IsType<GamePackage>(state.Available);
        await Assert.ThrowsAsync<AppException>(() => svc.DownloadAsync(game, first, progress, default));
        await Assert.ThrowsAsync<AppException>(() => svc.DownloadAsync(game, next with { FileName = "other.zip" }, progress, default));
        await svc.DownloadAsync(game, next, progress, default);
        var cache = Assert.Single(Directory.GetFiles(files.Root, $"download-{next.BuildId}-*.zip", SearchOption.AllDirectories));
        await File.WriteAllTextAsync(cache, "corrupt");
        await Assert.ThrowsAsync<AppException>(() => svc.InstallPortableAsync(game, next, progress, default));
        Assert.Equal(old, await svc.GetLaunchPathAsync(game));
        await svc.DownloadAsync(game, next, progress, default);
        await svc.InstallPortableAsync(game, next, progress, default);
        var restarted = new GamePackageService(_factory, _currentUser, files.Root);
        Assert.True((await restarted.GetStateAsync(game)).Current);
        var current = await restarted.GetLaunchPathAsync(game);
        Assert.NotEqual(old, current);
        Assert.True(File.Exists(old));
        await File.AppendAllTextAsync(current, "tamper");
        await Assert.ThrowsAsync<AppException>(() => restarted.GetLaunchPathAsync(game));
    }

    [Fact]
    public async Task PackageUpload_RollbackProtectsExistingDraft_DeletedDraftRemovesChunks()
    {
        using var files = new PackageFixture();
        int game = _gameIds[0];
        Assert.True((await Orders().PurchaseAsync(game)).IsSuccess);
        var builds = await PublisherBuildsAsync();
        string zip = files.MakeZip();
        var draft = (await builds.CreateBuildAsync(game, "v1", "Stable", "notes", null, new(zip))).Data!;
        Assert.Equal(Path.GetFileName(zip), draft.PackageName);
        Assert.Null(draft.FilePath);
        using var cts = new CancellationTokenSource();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => builds.UpdateBuildAsync(draft.Id,
            "v2", "Beta", "failed", null, new(zip, new TestProgress(_ => cts.Cancel()), cts.Token)));
        Assert.Equal("v1", Assert.Single(await builds.GetBuildsByGameAsync(game)).Version);
        PlayerSession();
        var svc = new GamePackageService(_factory, _currentUser, files.Root);
        Assert.Null((await svc.GetStateAsync(game)).Available);
        await Assert.ThrowsAsync<AppException>(() => builds.UpdateBuildAsync(draft.Id, "v2", "Stable", "notes", null, new(zip)));
        await PublisherBuildsAsync();
        await using var db = _factory.CreateDbContext();
        Assert.True(await db.BuildChunks.CountAsync() >= 2);
        Assert.True((await builds.DeleteBuildAsync(draft.Id)).IsSuccess);
        Assert.Empty(await db.BuildChunks.ToListAsync());
    }

    [Fact]
    public async Task Release_RequiresPackageDecisionAndSupportsCancellationAndDueRelease()
    {
        using var files = new PackageFixture();
        var builds = await PublisherBuildsAsync();
        int game = _gameIds[0];
        var draft = (await builds.CreateBuildAsync(game, "1", "Stable", "Notes", null, new(files.MakeZip()))).Data!;
        async Task<BuildDto> Current() => Assert.Single(await builds.GetBuildsByGameAsync(game));
        Assert.False((await builds.PublishAsync(draft.Id, null)).IsSuccess);
        Assert.False((await builds.ScheduleAsync(draft.Id, null, DateTime.UtcNow.AddDays(1))).IsSuccess);
        Assert.True((await builds.SubmitPackageAsync(draft.Id, null)).IsSuccess);
        var pending = await Current();
        await Assert.ThrowsAsync<AppException>(() => builds.ReviewPackageAsync(pending.Id, pending.UpdatedAt, true));
        Assert.False((await builds.DeleteBuildAsync(draft.Id)).IsSuccess);
        Assert.False((await builds.UpdateBuildAsync(draft.Id, "1", "Stable", "Replace", null)).IsSuccess);
        _currentUser.SetUser(_userId, "testadmin", "Admin", "Admin");
        Assert.False((await builds.ReviewPackageAsync(draft.Id, pending.UpdatedAt, false, " ")).IsSuccess);
        Assert.True((await builds.ReviewPackageAsync(draft.Id, pending.UpdatedAt, false, "Fix")).IsSuccess);
        Assert.Equal("Fix", (await Current()).Rejection);
        for (int i = 0; i < 2; i++)
        {
            await PublisherBuildsAsync();
            Assert.True((await builds.UpdateBuildAsync(draft.Id, "1", "Stable", "Updated", null)).IsSuccess);
            var current = await Current();
            Assert.Null(current.ApprovedAt);
            Assert.True((await builds.SubmitPackageAsync(current.Id, current.UpdatedAt)).IsSuccess);
            _currentUser.SetUser(_userId, "testadmin", "Admin", "Admin");
            var submitted = Assert.Single(await builds.PendingPackagesAsync());
            Assert.False((await builds.ReviewPackageAsync(draft.Id, null, true)).IsSuccess);
            Assert.True((await builds.ReviewPackageAsync(draft.Id, submitted.UpdatedAt, true)).IsSuccess);
        }
        await PublisherBuildsAsync();
        var revision = (await Current()).UpdatedAt;
        Assert.False((await builds.ScheduleAsync(draft.Id, revision, DateTime.UtcNow.AddMinutes(-1))).IsSuccess);
        Assert.True((await builds.ScheduleAsync(draft.Id, revision, DateTime.UtcNow.AddDays(2))).IsSuccess);
        Assert.True((await builds.ScheduleAsync(draft.Id, (await Current()).UpdatedAt, null)).IsSuccess);
        Assert.True((await builds.ScheduleAsync(draft.Id, (await Current()).UpdatedAt, DateTime.UtcNow.AddDays(1))).IsSuccess);
        await builds.ReleaseDueAsync();
        Assert.Empty(await builds.GetPublicReleasesAsync(game));
        await using var db = _factory.CreateDbContext();
        await db.GameBuilds.Where(b => b.Id == draft.Id).ExecuteUpdateAsync(s => s.SetProperty(b => b.ScheduledAt, DateTime.UtcNow.AddMinutes(-1)));
        PlayerSession();
        await builds.ReleaseDueAsync();
        await builds.ReleaseDueAsync();
        Assert.Single(await builds.GetPublicReleasesAsync(game));
        Assert.Equal(1, await db.LogEntries.CountAsync(l => l.Action == "PublishBuild"));
    }

    [Fact]
    public async Task Storage_RepairsMissingAndChangedFilesAndPreservesSavesOnUninstall()
    {
        using var files = new PackageFixture();
        int game = _gameIds[0];
        Assert.True((await Orders().PurchaseAsync(game)).IsSuccess);
        await ReleasePackageAsync("1", files.MakeZip());
        var svc = new GamePackageService(_factory, _currentUser, files.Root);
        var folder = Directory.CreateDirectory(Path.Combine(files.Root, "selected")).FullName;
        await svc.ConfigureAsync(game, new(folder));
        var package = (await svc.GetStateAsync(game)).Available!;
        await svc.DownloadAsync(game, package, new TestProgress(), default);
        await svc.InstallPortableAsync(game, package, new TestProgress(), default);
        var installed = await svc.StorageAsync(game);
        Assert.True(installed.InstalledBytes > 1100000 && installed.Free > 0 && installed.Managed);
        Assert.False((await svc.GetStateAsync(game)).Automatic);
        await svc.ConfigureAsync(game, new(folder, true));
        Assert.True((await svc.GetStateAsync(game)).Automatic);
        var exe = await svc.GetLaunchPathAsync(game);
        Assert.StartsWith(folder, exe);
        var save = Path.Combine(Path.GetDirectoryName(exe)!, "save.dat");
        await File.WriteAllTextAsync(save, "keep");
        File.Delete(exe);
        await File.WriteAllTextAsync(Path.Combine(Path.GetDirectoryName(exe)!, "resources", "data.bin"), "changed");
        await svc.CleanCacheAsync(game);
        Assert.Equal(0, (await svc.StorageAsync(game)).CachedBytes);
        Assert.Equal(2, await svc.RepairAsync(game, default));
        Assert.Equal(0, await svc.RepairAsync(game, default));
        Assert.Equal(exe, await svc.GetLaunchPathAsync(game));
        await svc.UninstallAsync(game);
        Assert.False(File.Exists(exe));
        Assert.Equal("keep", await File.ReadAllTextAsync(save));
        Assert.Null((await svc.GetStateAsync(game)).Installed);
        await svc.InstallPortableAsync(game, package, new TestProgress(), default);
        Assert.False((await svc.GetStateAsync(game)).Automatic);
        Assert.StartsWith(folder, await svc.GetLaunchPathAsync(game));
    }

    [Fact]
    public async Task Resume_RestartsAtLastFullChunkAndRechecksOwnership()
    {
        using var files = new PackageFixture();
        var game = _gameIds[0];
        Assert.True((await Orders().PurchaseAsync(game)).IsSuccess);
        await ReleasePackageAsync("1", files.MakeZip());
        var svc = new GamePackageService(_factory, _currentUser, files.Root);
        var package = Assert.IsType<GamePackage>((await svc.GetStateAsync(game)).Available);
        using var stop = new CancellationTokenSource();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            svc.DownloadAsync(game, package, new TestProgress(_ => stop.Cancel()), stop.Token, true));
        var partial = Assert.Single(Directory.GetFiles(files.Root, "*.partial", SearchOption.AllDirectories));
        await File.AppendAllTextAsync(partial, "incomplete");
        var restarted = new GamePackageService(_factory, _currentUser, files.Root);
        Assert.Equal(1048576L, (await restarted.GetStateAsync(game)).ResumeBytes);
        _currentUser.SetUser(987, "other", "Other", "Player");
        await Assert.ThrowsAsync<AppException>(() => restarted.DownloadAsync(game, package, new TestProgress(), default, true));
        await Assert.ThrowsAsync<AppException>(() => restarted.DiscardPartialAsync(game, package));
        PlayerSession();

        // In this temporary DB only, remove the first chunk to prove it is not fetched again.
        await using var db = _factory.CreateDbContext();
        await db.BuildChunks.Where(c => c.BuildId == package.BuildId && c.Sequence == 0).ExecuteDeleteAsync();
        await restarted.DownloadAsync(game, package, new TestProgress(), default, true);
        Assert.False(File.Exists(partial));
        Assert.True((await restarted.GetStateAsync(game)).Downloaded);
        await restarted.InstallPortableAsync(game, package, new TestProgress(), default);
        Assert.True((await restarted.GetStateAsync(game)).Current);
    }

    [Fact]
    public async Task Resume_CorruptPrefixIsRejectedAndDiscardDoesNotTouchInstalledGame()
    {
        using var files = new PackageFixture();
        int game = _gameIds[0];
        Assert.True((await Orders().PurchaseAsync(game)).IsSuccess);
        await ReleasePackageAsync("1", files.MakeZip());
        var svc = new GamePackageService(_factory, _currentUser, files.Root);
        var package = Assert.IsType<GamePackage>((await svc.GetStateAsync(game)).Available);
        await svc.DownloadAsync(game, package, new TestProgress(), default, true);
        await svc.InstallPortableAsync(game, package, new TestProgress(), default);
        var original = await svc.GetLaunchPathAsync(game);
        async Task Pause()
        {
            using var cts = new CancellationTokenSource();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                svc.DownloadAsync(game, package, new TestProgress(_ => cts.Cancel()), cts.Token, true));
        }
        await Pause();
        var partial = Assert.Single(Directory.GetFiles(files.Root, "*.partial", SearchOption.AllDirectories));
        await File.WriteAllBytesAsync(partial, new byte[1048576]);
        await Assert.ThrowsAsync<AppException>(() => svc.DownloadAsync(game, package, new TestProgress(), default, true));
        Assert.False(File.Exists(partial));
        await Pause();
        await svc.DiscardPartialAsync(game, package);
        var state = await svc.GetStateAsync(game);
        Assert.True(state.Downloaded);
        Assert.Equal(0L, state.ResumeBytes);
        Assert.Equal(original, await svc.GetLaunchPathAsync(game));
    }

    [Fact]
    public async Task WindowsPackage_VerifiesDownloadAndRequiresExplicitGameSelection()
    {
        using var files = new PackageFixture();
        int game = _gameIds[0];
        Assert.True((await Orders().PurchaseAsync(game)).IsSuccess);
        var svc = new GamePackageService(_factory, _currentUser, files.Root);
        var exe = Path.Combine(files.Root, "setup.exe");
        File.Copy(Environment.ProcessPath!, exe);
        await ReleasePackageAsync("windows", exe);
        var package = Assert.IsType<GamePackage>((await svc.GetStateAsync(game)).Available);
        await svc.DownloadAsync(game, package, new TestProgress(), default);
        var installer = await svc.GetInstallerAsync(game, package, default);
        Assert.Equal(Path.GetDirectoryName(installer), await svc.GetFolderAsync(game));
        Assert.Null((await svc.GetStateAsync(game)).Installed);
        await Assert.ThrowsAsync<AppException>(() => svc.RegisterInstalledAsync(game, package, installer));
        string app = Path.Combine(files.Root, "player.exe");
        File.Copy(exe, app);
        await svc.RegisterInstalledAsync(game, package, app);
        Assert.True((await svc.GetStateAsync(game)).Current);
        Assert.Equal(app, await svc.GetLaunchPathAsync(game));
        Assert.Equal(files.Root, await svc.GetFolderAsync(game));
        _currentUser.SetUser(999, "other", "Other", "Player");
        await Assert.ThrowsAsync<AppException>(() => svc.GetLaunchPathAsync(game));
        await Assert.ThrowsAsync<AppException>(() => svc.DownloadAsync(game, package, new TestProgress(), default));
    }

    [Theory]
    [InlineData("../outside.exe")]
    [InlineData("C:/outside.exe")]
    [InlineData("games/CON.exe")]
    [InlineData("games\\..\\bad.exe")]
    public async Task PackageUpload_RejectsInvalidZipPaths(string name)
    {
        using var files = new PackageFixture();
        var svc = await PublisherBuildsAsync();
        await Assert.ThrowsAsync<AppException>(() => svc.CreateBuildAsync(_gameIds[0], "test", "Stable", "notes", null,
            new PackageUpload(files.MakeZip(name))));
        Assert.Empty(await svc.GetBuildsByGameAsync(_gameIds[0]));
    }
}
