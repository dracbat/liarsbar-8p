using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace LiarsBar8P.Maps;

// The maps' SHA-256 check (design §1.4): lazy, because hashing seven maps of about 20 MB each at every
// start would cost seconds of disk and CPU for nothing; cached by path, size and write time in
// %LOCALAPPDATA%\LiarsBar8P\maps-ok.txt, so a map is hashed once after each install or update and never
// again until its file changes. Plain .NET (no Unity type) so the offline checks run it too, and so the
// registry can run it on a worker thread: nothing here touches the engine.

internal static class MapFileCheck
{
    /// <summary>The cache file. Set by the registry at install (and by the offline checks); null: no cache.</summary>
    internal static string CachePath;

    private static readonly object Gate = new();
    private static Dictionary<string, (long Bytes, long Ticks, string Sha)> _cache;

    /// <summary>
    /// Every file of a map, and the shared bundle when there is one, against the SHA-256 the index lists.
    /// Returns null when all match, else the first cause, for the log. Safe on any thread.
    /// </summary>
    internal static string CheckMap(MapDefinition def, MapFile shared)
    {
        try
        {
            if (shared != null)
            {
                string why = Check(shared, out _);
                if (why != null) return $"the shared bundle: {why}";
            }
            foreach (var f in def.Files)
            {
                string why = Check(f, out _);
                if (why != null) return why;
            }
            return null;
        }
        catch (Exception e)
        {
            return $"the check failed: {e.GetType().Name}: {e.Message}";
        }
    }

    /// <summary>One file: there, the listed size, the listed SHA-256. <paramref name="cached"/>: no hashing was needed.</summary>
    internal static string Check(MapFile f, out bool cached)
    {
        cached = false;
        var info = new FileInfo(f.Path);
        if (!info.Exists) return $"{f.File} is missing";
        if (info.Length != f.Bytes) return $"{f.File} is {info.Length} bytes, not the {f.Bytes} the index lists";
        long ticks = info.LastWriteTimeUtc.Ticks;
        string key = Key(info.FullName);

        string sha = null;
        lock (Gate)
        {
            Load();
            if (_cache.TryGetValue(key, out var c) && c.Bytes == info.Length && c.Ticks == ticks) { sha = c.Sha; cached = true; }
        }
        if (sha == null)
        {
            sha = Sha256Of(info.FullName);
            lock (Gate)
            {
                _cache[key] = (info.Length, ticks, sha);
                Save();
            }
        }
        return string.Equals(sha, f.Sha256, StringComparison.OrdinalIgnoreCase)
            ? null
            : $"{f.File} has SHA-256 {sha.Substring(0, 12)}..., not the {f.Sha256.Substring(0, 12)}... the index lists";
    }

    internal static string Sha256Of(string path)
    {
        using var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16);
        using var h = SHA256.Create();
        return Convert.ToHexString(h.ComputeHash(s)).ToLowerInvariant();
    }

    /// <summary>Forget every cached hash (a rescan after the files were replaced keeps it: size and write time say so).</summary>
    internal static void Forget()
    {
        lock (Gate) _cache = null;
    }

    // Case-insensitive like the Windows file system, so one file never has two cache lines.
    private static string Key(string fullPath) => fullPath.ToLowerInvariant();

    private static void Load()
    {
        if (_cache != null) return;
        _cache = new Dictionary<string, (long, long, string)>(StringComparer.Ordinal);
        if (string.IsNullOrEmpty(CachePath) || !File.Exists(CachePath)) return;
        try
        {
            foreach (string line in File.ReadAllLines(CachePath, Encoding.UTF8))
            {
                // path <tab> bytes <tab> write-time ticks <tab> sha256. A line that does not read is skipped:
                // the worst a damaged cache does is one more hash.
                var p = line.Split('\t');
                if (p.Length != 4 || p[3].Length != 64) continue;
                if (!long.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out long bytes)) continue;
                if (!long.TryParse(p[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out long ticks)) continue;
                _cache[p[0]] = (bytes, ticks, p[3].ToLowerInvariant());
            }
        }
        catch { /* an unreadable cache is an empty one */ }
    }

    private static void Save()
    {
        if (string.IsNullOrEmpty(CachePath)) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(CachePath));
            var lines = new List<string>(_cache.Count);
            foreach (var kv in _cache)
                lines.Add(string.Join("\t", kv.Key, kv.Value.Bytes.ToString(CultureInfo.InvariantCulture), kv.Value.Ticks.ToString(CultureInfo.InvariantCulture), kv.Value.Sha));
            // Written beside and moved over, so a copy that exits mid-write never leaves half a cache.
            string tmp = $"{CachePath}.{Environment.ProcessId}.tmp"; // test copies share the folder
            File.WriteAllLines(tmp, lines, Encoding.UTF8);
            File.Move(tmp, CachePath, true);
        }
        catch { /* the cache is only a shortcut */ }
    }
}
