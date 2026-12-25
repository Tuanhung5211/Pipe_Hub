using System.Diagnostics;
using Microsoft.Web.WebView2.WinForms;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

/// <summary>
/// Xem trailer game ngay trong app bằng WebView2 + hls.js (tương đương hover trailer của web).
/// Nếu máy không có WebView2 runtime hoặc khởi tạo lỗi → fallback mở trình duyệt mặc định.
/// Chưa có trailer → hiển thị ảnh bìa. Phần lõi ứng dụng vẫn là WinForms thuần, WebView2 chỉ là control phát video bổ sung.
/// </summary>
public class TrailerForm : Form
{
    private readonly PictureBox _cover = new() { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom };
    private readonly Label _lblEmpty = new()
    {
        Dock = DockStyle.Top,
        Height = 28,
        TextAlign = ContentAlignment.MiddleCenter,
        Text = "Game này chưa có trailer. Hiển thị ảnh bìa:",
        Font = FrostyTheme.UiFont
    };
    private readonly FrostyButton _btnClose = new() { Text = "Đóng", Size = new Size(110, 34) };
    private WebView2? _webView;

    public TrailerForm(string title, string? trailerUrl, string? coverImagePath)
    {
        Text = $"Trailer — {title}";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(880, 540);
        MinimumSize = new Size(640, 420);
        Font = FrostyTheme.UiFont;

        var bottom = new FrostyPanel { Dock = DockStyle.Bottom, Height = 48, Padding = new Padding(8) };
        _btnClose.Location = new Point(8, 7);
        _btnClose.Click += (s, e) => Close();
        bottom.Controls.Add(_btnClose);

        var hasTrailer = !string.IsNullOrWhiteSpace(trailerUrl)
            && (trailerUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                || trailerUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase));

        if (hasTrailer)
        {
            _webView = new WebView2 { Dock = DockStyle.Fill };
            Controls.Add(_webView);
            _ = InitWebViewAsync(trailerUrl!, coverImagePath, bottom);
        }
        else
        {
            Controls.Add(_cover);
            Controls.Add(_lblEmpty);
            TryLoadCover(coverImagePath);
        }

        Controls.Add(bottom);
        FrostyTheme.ApplyAll(this);
        _btnClose.Focus();
    }

    private async Task InitWebViewAsync(string url, string? coverImagePath, Panel bottom)
    {
        try
        {
            await _webView!.EnsureCoreWebView2Async(null);
            if (IsDisposed) return;
            _webView.NavigateToString(BuildPlayerHtml(url));
        }
        catch (Exception)
        {
            if (!IsDisposed) ShowFallback(url, coverImagePath, bottom);
        }
    }

    private void ShowFallback(string url, string? coverImagePath, Panel bottom)
    {
        if (_webView is not null)
        {
            Controls.Remove(_webView);
            _webView.Dispose();
            _webView = null;
        }

        _lblEmpty.Text = "Không khởi tạo được trình phát trong app — bấm nút bên dưới để xem trên trình duyệt mặc định:";
        Controls.Add(_cover);
        Controls.Add(_lblEmpty);
        TryLoadCover(coverImagePath);

        var btnOpen = new FrostyButton(primary: true)
        {
            Text = "Mở trailer trên trình duyệt",
            Size = new Size(240, 34),
            Location = new Point(128, 7)
        };
        btnOpen.Click += (s, e) => OpenInBrowser(url);
        bottom.Controls.Add(btnOpen);
    }

    private static string BuildPlayerHtml(string url)
    {
        var escaped = url.Replace("\\", "\\\\").Replace("'", "\\'");
        return $$"""
            <!DOCTYPE html>
            <html>
            <head>
              <meta charset="utf-8" />
              <style>html,body{margin:0;padding:0;background:#000;height:100%;width:100%}video{width:100%;height:100%;background:#000}</style>
              <script src="https://cdn.jsdelivr.net/npm/hls.js@1"></script>
            </head>
            <body>
              <video id="v" controls autoplay muted playsinline></video>
              <script>
                var url = '{{escaped}}';
                var v = document.getElementById('v');
                if (window.Hls && Hls.isSupported()) {
                  var hls = new Hls();
                  hls.loadSource(url);
                  hls.attachMedia(v);
                  hls.on(Hls.Events.MANIFEST_PARSED, function () { v.play().catch(function () {}); });
                } else {
                  v.src = url;
                  v.play().catch(function () {});
                }
              </script>
            </body>
            </html>
            """;
    }

    /// <summary>Trang phát tối giản cho hover-preview trên thẻ game: không controls, tắt tiếng, lặp vô hạn.</summary>
    internal static string BuildHoverHtml(string url)
    {
        var escaped = url.Replace("\\", "\\\\").Replace("'", "\\'");
        return $$"""
            <!DOCTYPE html>
            <html>
            <head>
              <meta charset="utf-8" />
              <style>html,body{margin:0;padding:0;background:#000;height:100%;width:100%;overflow:hidden}video{width:100%;height:100%;object-fit:cover;background:#000}</style>
              <script src="https://cdn.jsdelivr.net/npm/hls.js@1"></script>
            </head>
            <body>
              <video id="v" muted loop autoplay playsinline></video>
              <script>
                var url = '{{escaped}}';
                var v = document.getElementById('v');
                if (window.Hls && Hls.isSupported()) {
                  var hls = new Hls({ maxBufferLength: 20 });
                  hls.loadSource(url);
                  hls.attachMedia(v);
                  hls.on(Hls.Events.MANIFEST_PARSED, function () {
                    v.play().catch(function () {});
                    if (window.chrome && window.chrome.webview) window.chrome.webview.postMessage('ready');
                  });
                  hls.on(Hls.Events.ERROR, function (data) {
                    if (data && data.fatal && window.chrome && window.chrome.webview) window.chrome.webview.postMessage('error');
                  });
                } else {
                  v.src = url;
                  v.play().catch(function () {});
                }
              </script>
            </body>
            </html>
            """;
    }

    private void OpenInBrowser(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception)
        {
            MessageBox.Show("Không mở được trình duyệt mặc định. Hãy kiểm tra kết nối mạng rồi thử lại.",
                "Trailer", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void TryLoadCover(string? path)
    {
        var resolved = SteamGameCard.ResolveImagePath(path);
        if (resolved is null) return;
        try
        {
            _cover.Image = Image.FromFile(resolved);
        }
        catch
        {
            // Ảnh bìa không đọc được thì giữ khung trống, không làm crash form.
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _cover.Image?.Dispose();
            _webView?.Dispose();
        }
        base.Dispose(disposing);
    }
}
