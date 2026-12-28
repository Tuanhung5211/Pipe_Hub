using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

// Một phiên cho mỗi cửa sổ đăng nhập. Đổi trang chỉ hủy bộ đếm giao diện.
internal sealed class LibrarySession
{
    internal LibrarySession() => Downloads = new(id => GameId == id || ManagingGame == id);
    internal DownloadQueue Downloads { get; }
    internal int? ManagingGame { get; set; }
    internal int? GameId { get; private set; }
    internal DateTime StartedUtc { get; private set; }
    private System.Diagnostics.Process? _process;
    internal bool Running => _process is { HasExited: false };
    internal event Action? Finished;
    private Task? _saving;
    internal bool Saving => _saving is { IsCompleted: false };

    internal void Start(int gameId)
    {
        if (GameId.HasValue || Saving) return;
        StartedUtc = DateTime.UtcNow;
        GameId = gameId;
    }

    internal async Task TrackAsync(System.Diagnostics.Process process, ILibraryService library)
    {
        _process = process;
        try
        {
            await process.WaitForExitAsync();
            if (_process != process || GameId == null) return;
            await StopAsync(library);
            Finished?.Invoke();
        }
        catch (Exception e) { Serilog.Log.Error(e, "Không thể kết thúc phiên chơi"); }
        finally
        {
            if (_process == process) _process = null;
            process.Dispose();
        }
    }

    internal bool RequestClose() => Running && _process!.CloseMainWindow();

    internal Task StopAsync(ILibraryService library)
    {
        if (Saving) return _saving!;
        if (GameId is not int id) return Task.CompletedTask;
        return _saving = SaveAsync(library, id);
    }

    private async Task SaveAsync(ILibraryService library, int gameId)
    {
        await library.RecordPlaySessionAsync(gameId, StartedUtc, DateTime.UtcNow);
        GameId = null;
    }

    // Form.ShowDialog có thể đóng trước khi ghi xong nếu chờ trực tiếp trong FormClosing.
    private bool _closing;
    internal void FinishBeforeClose(Form form, FormClosingEventArgs e, Func<Task> save, Action? onFailure = null)
    {
        if (e.Cancel || GameId == null) return;
        e.Cancel = true;
        if (_closing) return;
        _closing = true;
        form.Enabled = false;
        form.BeginInvoke(async () =>
        {
            await form.RunSafeAsync(save);
            if (form.IsDisposed) return;
            form.Enabled = true;
            _closing = false;
            if (GameId == null) form.Close();
            else onFailure?.Invoke();
        });
    }
}
