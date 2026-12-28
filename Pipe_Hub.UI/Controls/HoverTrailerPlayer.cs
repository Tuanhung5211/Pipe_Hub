using System.Globalization;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Controls;

/// <summary>Một WebView2 cho mỗi trang. Chỉ đổi video, không nạp lại trình phát khi đổi thẻ.</summary>
internal sealed class HoverTrailerPlayer : IDisposable
{
    private const string PlayerHost = "trailers.pipehub.example";
    private const string PlayerPage = "https://" + PlayerHost + "/hover.html";
    private readonly System.Windows.Forms.Timer _timeout = new() { Interval = 12000 };
    private Panel? _surface;
    private WebView2? _video;
    private Action? _fallback;
    private bool _disposed, _loading, _ready, _sent;
    private Preview? _active;
    private Task _saving = Task.CompletedTask;

    // Chỉ giữ trong phiên đang chạy. Cùng game nhưng đổi URL phải bắt đầu trailer mới.
    private sealed record Preview(long Version, int GameId, string Url, string Kind);
    private static long _sequence;
    private static readonly Dictionary<int, (string Url, long Version, double Seconds)> Positions = [];

    public HoverTrailerPlayer() => _timeout.Tick += (_, _) => Fail();

    private static string? SourceKind(Uri url)
    {
        if (url.Scheme is not ("https" or "http")) return null;
        if (url.Host is "www.youtube.com" or "youtube.com" && url.AbsolutePath.StartsWith("/embed/", StringComparison.Ordinal))
            return "youtube";
        return Path.GetExtension(url.AbsolutePath).ToLowerInvariant() switch
        {
            ".m3u8" => "hls",
            ".mp4" or ".webm" or ".m4v" => "video",
            _ => null
        };
    }

    public async Task PlayAsync(Control host, Rectangle bounds, GameDto game, Action? fallback = null)
    {
        if (_disposed) return;
        Stop();
        if (host.IsDisposed || !host.Visible || bounds.Width <= 0 || bounds.Height <= 0) return;
        if (!Uri.TryCreate(game.TrailerUrl, UriKind.Absolute, out var url) || SourceKind(url) is not { } kind)
        {
            fallback?.Invoke();
            return;
        }

        var request = new Preview(++_sequence, game.Id, url.AbsoluteUri, kind);
        _active = request;
        _fallback = fallback;
        _timeout.Start();
        try
        {
            // A → B → A: chờ lấy currentTime cuối cùng trước khi đọc lại vị trí.
            await _saving;
            if (_active != request) return;
            if (host.IsDisposed || !host.Visible) { Stop(); return; }
            if (_surface is null || _surface.IsDisposed)
            {
                _loading = _ready = false;
                _surface = new Panel
                {
                    Enabled = false, Visible = false, TabStop = false,
                    Tag = FrostyTheme.StoreStyled, BackColor = FrostyTheme.StorePrice
                };
                _video = new WebView2
                {
                    Dock = DockStyle.Fill, TabStop = false, DefaultBackgroundColor = FrostyTheme.StorePrice
                };
                _surface.Controls.Add(_video);
            }

            _surface.Bounds = bounds;
            if (_surface.Parent != host) host.Controls.Add(_surface);
            _surface.SendToBack(); // chừa các nút điều hướng hero
            _surface.Visible = true;
            var video = _video!;
            await video.EnsureCoreWebView2Async(null);
            if (_active != request) return;
            if (video.IsDisposed || !host.Visible) { Stop(); return; }
            if (_ready) { SendPreview(); return; }
            // Lần rê mới trong lúc trang phát còn tải chỉ thay yêu cầu đang chờ.
            if (_loading) return;

            var core = video.CoreWebView2;
            core.IsMuted = true;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.IsZoomControlEnabled = false;
            core.Settings.AreDevToolsEnabled = false;
            core.SetVirtualHostNameToFolderMapping(PlayerHost, Path.Combine(AppContext.BaseDirectory, "Trailer"),
                CoreWebView2HostResourceAccessKind.Deny);
            core.WebMessageReceived += (_, e) =>
            {
                if (ReferenceEquals(video, _video)) OnMessage(e);
            };
            _loading = true;
            core.Navigate(PlayerPage);
        }
        catch (Exception)
        {
            if (_active == request) Fail();
        }
    }

    private void SendPreview()
    {
        if (!_ready || _sent || _active is not { } request) return;
        double seconds = Positions.TryGetValue(request.GameId, out var last) && last.Url == request.Url
            ? last.Seconds : 0;
        _video!.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new
        {
            version = request.Version, src = request.Url, kind = request.Kind, seconds
        }));
        _sent = true;
    }

    private void OnMessage(CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (_disposed || _video is not { IsDisposed: false } || e.Source != PlayerPage) return;
        try
        {
            using var doc = JsonDocument.Parse(e.WebMessageAsJson);
            var msg = doc.RootElement;
            if (!msg.TryGetProperty("state", out var state)) return;
            if (state.GetString() == "ready")
            {
                _loading = false;
                _ready = true;
                SendPreview();
                return;
            }
            if (_active is not { } request || !msg.TryGetProperty("version", out var version) ||
                version.GetInt64() != request.Version) return;
            switch (state.GetString())
            {
                case "playing": _timeout.Stop(); break;
                case "time" when msg.TryGetProperty("seconds", out var value):
                    if (value.TryGetDouble(out var seconds)) Remember(request, seconds);
                    break;
                case "error": Fail(); break;
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or JsonException or System.Runtime.InteropServices.COMException)
        {
            Fail();
        }
    }

    private static void Remember(Preview request, double seconds)
    {
        if (!double.IsFinite(seconds) || seconds < 0) return;
        if (Positions.TryGetValue(request.GameId, out var last) && last.Version > request.Version) return;
        Positions[request.GameId] = (request.Url, request.Version, seconds);
    }

    private static async Task PauseAsync(CoreWebView2 core, Preview request)
    {
        try
        {
            string time = await core.ExecuteScriptAsync($"window.stopPreview?.({request.Version})")
                .WaitAsync(TimeSpan.FromSeconds(1));
            if (double.TryParse(time, NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds))
                Remember(request, seconds);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException
            or TaskCanceledException or TimeoutException)
        {
            // Trang đã đóng: vẫn còn mốc gần nhất do trình phát gửi định kỳ.
        }
    }

    private void Fail()
    {
        var fallback = _fallback;
        Stop();
        _ready = false;
        _surface?.Dispose();
        fallback?.Invoke();
    }

    public void Stop()
    {
        if (_disposed) return;
        _timeout.Stop();
        _fallback = null;
        if (_sent && _active is { } request && _video is { IsDisposed: false, CoreWebView2: { } core })
            _saving = PauseAsync(core, request);
        _sent = false;
        _active = null;
        if (_surface is { IsDisposed: false }) _surface.Visible = false;
    }

    public void Dispose()
    {
        if (_disposed) return;
        Stop();
        _disposed = true;
        _timeout.Dispose();
        _surface?.Dispose();
    }
}
