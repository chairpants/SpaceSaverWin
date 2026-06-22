using System.Diagnostics;

namespace SpaceSaver.Utilities;

// In-memory cache for scan results with per-entry TTL. Cleared on app launch
// (no disk persistence, for simplicity/safety), mirroring the macOS ScanCache.
// Lets each feature show last results instantly while a fresh scan runs.
public sealed class ScanCache
{
    public static readonly ScanCache Shared = new();
    private ScanCache() { }

    public enum Ttl { Short, Medium, Long }

    private static TimeSpan Interval(Ttl ttl) => ttl switch
    {
        Ttl.Short => TimeSpan.FromMinutes(1),
        Ttl.Long => TimeSpan.FromMinutes(30),
        _ => TimeSpan.FromMinutes(5),
    };

    private sealed record Entry(object Value, DateTime Timestamp, TimeSpan Ttl)
    {
        public bool IsExpired => DateTime.UtcNow - Timestamp > Ttl;
    }

    private readonly Dictionary<string, Entry> _cache = new();
    private readonly object _gate = new();

    public T? Get<T>(string key) where T : class
    {
        lock (_gate)
        {
            if (!_cache.TryGetValue(key, out var e)) return null;
            if (e.IsExpired) { _cache.Remove(key); return null; }
            return e.Value as T;
        }
    }

    public void Set<T>(string key, T value, Ttl ttl = Ttl.Medium) where T : class
    {
        lock (_gate) _cache[key] = new Entry(value, DateTime.UtcNow, Interval(ttl));
    }

    public void Invalidate(string key) { lock (_gate) _cache.Remove(key); }
    public void InvalidateAll() { lock (_gate) _cache.Clear(); }

    public TimeSpan? Age(string key)
    {
        lock (_gate)
            return _cache.TryGetValue(key, out var e) ? DateTime.UtcNow - e.Timestamp : null;
    }

    public string? AgeDescription(string key)
    {
        var age = Age(key);
        if (age is not { } a) return null;
        if (a.TotalSeconds < 60) return "just now";
        if (a.TotalMinutes < 60) return $"{(int)a.TotalMinutes} min ago";
        return $"{(int)a.TotalHours} hour ago";
    }

    public static class Keys
    {
        public const string LargeFiles = "largeFiles";
        public const string Duplicates = "duplicates";
        public const string CacheCleaner = "cacheCleaner";
        public const string Downloads = "downloads";
        public const string Trash = "trash";
        public const string Apps = "apps";
        public const string LoginItems = "loginItems";
    }
}
