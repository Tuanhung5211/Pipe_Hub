using Pipe_Hub.UI.Helpers;
using Pipe_Hub.BLL.Common;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;

namespace Pipe_Hub.UI.Forms.Player;

internal enum DownloadPhase { Waiting, Running, Pausing, Paused, Failed, Discarding, Complete }

internal sealed class DownloadJob(int gameId, string title, GamePackage package)
{
    public int GameId { get; } = gameId;
    public string Title { get; } = title;
    public GamePackage Package { get; } = package;
    public bool Automatic { get; set; }
    public bool Installing { get; set; }
    public PackageState? Updated { get; set; }
    public string Rate { get; set; } = "";
    public int Percent { get; set; }
    public string? Error { get; set; }
    public DownloadPhase Phase { get; set; }
    public bool Busy => Phase is DownloadPhase.Running or DownloadPhase.Waiting or DownloadPhase.Pausing or DownloadPhase.Discarding;
    public bool CanPause => Phase is DownloadPhase.Running or DownloadPhase.Waiting;
    public string Status => Phase switch
    {
        DownloadPhase.Waiting => "Trong hàng đợi",
        DownloadPhase.Running when Installing => "Đang cập nhật",
        DownloadPhase.Running => Percent == 100 ? "Đang kiểm tra" : "Đang tải",
        DownloadPhase.Pausing => "Đang tạm dừng",
        DownloadPhase.Paused => "Đã tạm dừng",
        DownloadPhase.Failed => "Tải lỗi",
        DownloadPhase.Discarding => "Đang hủy tải",
        _ => Updated != null ? "Đã cập nhật" : "Đã tải về"
    };
    internal TaskCompletionSource<bool> Completion { get; set; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
}

// Owned by one signed-in window. UI mutations stay on its synchronization context.
internal sealed class DownloadQueue(Func<int, bool> inUse) : IDisposable
{
    private readonly List<DownloadJob> _jobs = [];
    private Dictionary<int, string>? _updateCandidates;
    public IReadOnlyList<DownloadJob> Jobs => _jobs;
    public event Action<DownloadJob>? Changed;
    private CancellationTokenSource? _active;
    private bool _disposed;
    public DownloadJob? Find(int gameId) => _jobs.FirstOrDefault(j => j.GameId == gameId);

    private static int PartialPercent(GamePackage package, long bytes) =>
        package.Bytes <= 0 ? 0 : (int)Math.Clamp(100d * bytes / package.Bytes, 0, 100);

    // Scan once per login. Library and Downloads refresh this list when local settings change.
    // Ownership and the current package are still checked by the service before each update.
    internal async Task CheckUpdatesAsync(ILibraryService library, IGamePackageService service)
    {
        if (_disposed) return;
        _updateCandidates ??= (await library.GetMyLibraryAsync()).ToDictionary(g => g.GameId, g => g.GameTitle);
        foreach (var (id, title) in _updateCandidates.ToArray())
        {
            if (_disposed) return;
            if (inUse(id) || Find(id)?.Busy == true) continue;
            PackageState state;
            try { state = await service.GetStateAsync(id); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or
                System.Text.Json.JsonException or AppException)
            {
                Serilog.Log.Warning(ex, "Không đọc được trạng thái game {GameId}", id);
                continue;
            }
            if (_disposed) return;
            var previous = Find(id);
            if (inUse(id) || previous?.Busy == true) continue;
            if (!state.Automatic)
            {
                _updateCandidates.Remove(id);
                continue;
            }
            if (state.Current || state.Installed == null || state.ResumeBytes > 0 ||
                state.Available is not { Portable: true } package ||
                (previous?.Package == package && previous.Phase is DownloadPhase.Paused or DownloadPhase.Failed)) continue;
            _ = StartAsync(id, title, package, service, automatic: true);
        }
    }

    public void Restore(int id, string title, PackageState state)
    {
        if (_disposed) return;
        if (_updateCandidates != null)
        {
            if (state.Automatic) _updateCandidates[id] = title;
            else _updateCandidates.Remove(id);
        }
        var old = Find(id);
        if (old?.Busy == true) return;
        if (old != null && (old.Package != state.Available ||
            (old.Phase == DownloadPhase.Complete && (!state.Downloaded || state.ResumeBytes > 0))))
        {
            _jobs.Remove(old);
            Changed?.Invoke(old);
            old = null;
        }
        if (state.Available is not { } package) return;
        if (old != null)
        {
            // Giữ lượt đã tạm dừng trước khi tải byte đầu tiên. Tiến độ lấy từ tệp thực.
            if (old.Phase is DownloadPhase.Paused or DownloadPhase.Failed)
            {
                int percent = PartialPercent(package, state.ResumeBytes);
                if (old.Percent != percent)
                {
                    old.Percent = percent;
                    Changed?.Invoke(old);
                }
            }
            return;
        }
        if (!state.Downloaded && state.ResumeBytes == 0) return;
        var job = new DownloadJob(id, title, package)
        {
            Percent = state.ResumeBytes > 0 ? PartialPercent(package, state.ResumeBytes) : 100,
            Phase = state.ResumeBytes > 0 ? DownloadPhase.Paused : DownloadPhase.Complete
        };
        _jobs.Add(job);
        Changed?.Invoke(job);
    }

    public Task<bool> StartAsync(int id, string title, GamePackage package, IGamePackageService service, bool automatic = false)
    {
        if (_disposed) return Task.FromResult(false);
        var job = Find(id);
        if (job?.Phase == DownloadPhase.Discarding) return Task.FromResult(false);
        if (job?.Busy == true)
            return job.Package == package ? job.Completion.Task : Task.FromResult(false);
        if (job != null) _jobs.Remove(job);
        if (job == null || job.Package != package) job = new DownloadJob(id, title, package);
        if (job.Phase == DownloadPhase.Complete) job.Percent = 0;
        job.Phase = DownloadPhase.Waiting;
        job.Error = null;
        job.Rate = "";
        job.Updated = null;
        job.Automatic = automatic;
        job.Completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _jobs.Add(job);
        Changed?.Invoke(job);
        if (_active == null) _ = PumpAsync(service);
        return job.Completion.Task;
    }

    public void Pause(DownloadJob job)
    {
        if (job.Phase == DownloadPhase.Waiting)
        {
            job.Phase = DownloadPhase.Paused;
            job.Completion.TrySetResult(false);
        }
        else if (job.Phase == DownloadPhase.Running)
        {
            job.Phase = DownloadPhase.Pausing;
            _active?.Cancel();
        }
        else return;
        Changed?.Invoke(job);
    }

    public async Task DiscardAsync(DownloadJob job, IGamePackageService service)
    {
        if (_disposed || job.Busy || job.Phase == DownloadPhase.Complete || Find(job.GameId) != job) return;
        var previous = job.Phase;
        job.Phase = DownloadPhase.Discarding;
        try
        {
            Changed?.Invoke(job);
            await service.DiscardPartialAsync(job.GameId, job.Package);
            _jobs.Remove(job);
        }
        finally
        {
            // Nếu xóa tệp thất bại, người dùng vẫn có thể tiếp tục hoặc thử lại.
            job.Phase = previous;
            if (!_disposed) Changed?.Invoke(job);
        }
    }

    private async Task PumpAsync(IGamePackageService service)
    {
        while (!_disposed && _jobs.FirstOrDefault(j => j.Phase == DownloadPhase.Waiting) is { } job)
        {
            using var cts = new CancellationTokenSource();
            _active = cts;
            job.Phase = DownloadPhase.Running;
            Changed?.Invoke(job);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            int baseline = job.Percent;
            var progress = new Progress<int>(percent =>
            {
                if (_disposed || _active != cts || job.Phase != DownloadPhase.Running || job.Percent == percent) return;
                double seconds = watch.Elapsed.TotalSeconds;
                if (percent >= 100) job.Rate = "";
                else if (!job.Installing && seconds > 0 && percent > baseline)
                {
                    double speed = job.Package.Bytes * (percent - baseline) / (100d * seconds);
                    double eta = Math.Ceiling((100 - percent) * seconds / (percent - baseline));
                    job.Rate = $"{PackageDisplay.Size((long)speed)}/s   •   Còn khoảng {TimeSpan.FromSeconds(eta):g}";
                }
                job.Percent = percent;
                Changed?.Invoke(job);
            });
            DownloadPhase outcome;
            try
            {
                if (!job.Automatic || !(await service.GetStateAsync(job.GameId)).Downloaded)
                    await Task.Run(() => service.DownloadAsync(job.GameId, job.Package, progress, cts.Token, resumable: true), cts.Token);
                if (job.Automatic && job.Package.Portable && !inUse(job.GameId))
                {
                    var state = await service.GetStateAsync(job.GameId);
                    if (state.Automatic && state.Installed != null && !state.Current &&
                        state.Available == job.Package && !inUse(job.GameId))
                    {
                        job.Installing = true;
                        job.Rate = "";
                        job.Percent = 0;
                        Changed?.Invoke(job);
                        await Task.Run(() => service.InstallPortableAsync(job.GameId, job.Package, progress, cts.Token), cts.Token);
                        job.Updated = await service.GetStateAsync(job.GameId);
                    }
                }
                job.Percent = 100;
                outcome = DownloadPhase.Complete;
            }
            catch (OperationCanceledException) { outcome = DownloadPhase.Paused; }
            catch (Exception e)
            {
                Serilog.Log.Warning(e, "Tải game {GameId} bị gián đoạn", job.GameId);
                job.Error = e is AppException ? e.Message : "Hãy kiểm tra kết nối, dung lượng ổ đĩa rồi thử lại.";
                outcome = DownloadPhase.Failed;
            }
            if (!_disposed && outcome != DownloadPhase.Complete)
            {
                job.Phase = DownloadPhase.Pausing;
                try
                {
                    var state = await service.GetStateAsync(job.GameId);
                    job.Percent = state.Available == job.Package ? PartialPercent(job.Package, state.ResumeBytes) : 0;
                }
                catch (Exception e) { Serilog.Log.Warning(e, "Không đọc được tiến độ"); }
            }
            job.Rate = "";
            job.Installing = false;
            job.Phase = outcome;
            job.Completion.TrySetResult(outcome == DownloadPhase.Complete);
            if (!_disposed) Changed?.Invoke(job);
            _active = null;
        }
    }

    public void Dispose()
    {
        _disposed = true;
        Changed = null;
        _active?.Cancel();
        foreach (var job in _jobs) job.Completion.TrySetResult(false);
    }
}
