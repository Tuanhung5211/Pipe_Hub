using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Controls;

/// <summary>
/// Cache ảnh bìa dùng chung (T3c): tải bất đồng bộ, giữ tối đa N ảnh gốc (mặc định 200),
/// ảnh bị đẩy ra khỏi cache sẽ Dispose. Mỗi lần lấy trả về một Bitmap copy mới để người
/// gọi tự Dispose mà không ảnh hưởng bản gốc trong cache.
/// </summary>
public sealed class ImageCache : IDisposable
{
    private readonly int _capacity;
    private readonly object _lock = new();
    private readonly LinkedList<string> _lru = new();
    private readonly Dictionary<string, (LinkedListNode<string> Node, Bitmap Master)> _items = new();
    private bool _disposed;

    public ImageCache(int capacity = 200)
    {
        _capacity = Math.Max(1, capacity);
    }

    public int Count
    {
        get { lock (_lock) return _items.Count; }
    }

    /// <summary>Lấy bản copy của ảnh từ đường dẫn đã resolve, hoặc null nếu không đọc được.</summary>
    public Image? GetCopy(string? resolvedPath)
    {
        if (string.IsNullOrWhiteSpace(resolvedPath)) return null;
        lock (_lock)
        {
            if (_disposed) return null;
            if (_items.TryGetValue(resolvedPath, out var entry))
            {
                _lru.Remove(entry.Node);
                _lru.AddFirst(entry.Node);
                return new Bitmap(entry.Master);
            }
        }
        return LoadAndCache(resolvedPath);
    }

    // GetCopy cũng đọc đĩa khi cache chưa có ảnh. Không chạy bước này trên luồng vẽ.
    public Task<Image?> GetCopyAsync(string? resolvedPath) =>
        string.IsNullOrWhiteSpace(resolvedPath)
            ? Task.FromResult<Image?>(null)
            : Task.Run(() => GetCopy(resolvedPath));

    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<PictureBox, Request> _requests = new();
    private sealed class Request { public int Version; }

    /// <summary>Tải ảnh vào PictureBox bất đồng bộ; an toàn khi form đã Dispose giữa chừng.</summary>
    public async Task LoadIntoAsync(PictureBox target, string? path)
    {
        var request = _requests.GetOrCreateValue(target);
        int version = ++request.Version;
        var resolved = SteamGameCard.ResolveImagePath(path);
        var img = await GetCopyAsync(resolved);
        if (img is null) return;
        if (target.IsDisposed || version != request.Version)
        {
            img.Dispose();
            return;
        }
        var old = target.Image;
        target.Image = img;
        old?.Dispose();
    }

    private Image? LoadAndCache(string resolvedPath)
    {
        Bitmap master;
        try
        {
            using var src = Image.FromFile(resolvedPath);
            master = new Bitmap(src);
        }
        catch
        {
            return null; // Không đọc được ảnh → người gọi vẽ placeholder như trước.
        }

        lock (_lock)
        {
            if (_disposed)
            {
                master.Dispose();
                return null;
            }
            if (_items.TryGetValue(resolvedPath, out var existing))
            {
                _lru.Remove(existing.Node);
                _lru.AddFirst(existing.Node);
                master.Dispose();
                return new Bitmap(existing.Master);
            }
            var node = _lru.AddFirst(resolvedPath);
            _items[resolvedPath] = (node, master);
            TrimLocked();
            return new Bitmap(master);
        }
    }

    private void TrimLocked()
    {
        while (_items.Count > _capacity && _lru.Last is not null)
        {
            var key = _lru.Last.Value;
            _lru.RemoveLast();
            if (_items.TryGetValue(key, out var entry))
            {
                entry.Master.Dispose();
                _items.Remove(key);
            }
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed) return;
            _disposed = true;
            foreach (var entry in _items.Values) entry.Master.Dispose();
            _items.Clear();
            _lru.Clear();
        }
    }
}
