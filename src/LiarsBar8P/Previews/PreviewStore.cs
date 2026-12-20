using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace LiarsBar8P;

/// <summary>
/// What a preview keeps from one time to the next (its records, its settings), in the mod's own
/// storage and never in the game's PlayerPrefs: one small text file a preview, under
/// %LOCALAPPDATA%\LiarsBar8P\previews, which no installer or uninstaller touches (as the block
/// list and the kept display size are kept). A test copy with a role keeps its own file
/// (<c>mayhem-c2.txt</c>), as it does for the others.
///
/// One <c>key=value</c> a line. A key is letters, digits and <c>. _ -</c>; a value is any text on
/// one line (a new line or a backslash is written escaped). Read the first time it is asked for;
/// written through a temporary file and a replace, as the block list is, by <see cref="Save"/>, and
/// by the hub whenever a preview closes. A file that cannot be read starts empty, and a write that
/// fails says so once in the log and loses nothing else.
/// </summary>
internal sealed class PreviewStore
{
    private const string Folder = "LiarsBar8P";
    private const string Sub = "previews";

    private static readonly Dictionary<string, PreviewStore> _stores = new(StringComparer.Ordinal);

    private readonly string _id;
    private string _path;
    private Dictionary<string, string> _values;
    private bool _dirty, _saidWrite, _testFile;

    private PreviewStore(string id) { _id = id; }

    /// <summary>The store of the preview with this id (<see cref="IPreview.Id"/>).</summary>
    internal static PreviewStore For(string id)
    {
        if (string.IsNullOrEmpty(id) || !Fits(id)) throw new ArgumentException($"'{id}' is not a preview id a file can be named after");
        if (!_stores.TryGetValue(id, out var store)) _stores[id] = store = new PreviewStore(id);
        return store;
    }

    /// <summary>Every store with something unsaved, saved. From the hub as a preview closes.</summary>
    internal static void SaveAll()
    {
        foreach (var store in _stores.Values) store.Save();
    }

    // ------------------------------------------------------------------ reading

    internal bool Has(string key) => Values.ContainsKey(key);

    internal string GetString(string key, string fallback = null) =>
        Values.TryGetValue(key, out string value) ? value : fallback;

    internal int GetInt(string key, int fallback = 0) =>
        Values.TryGetValue(key, out string value) &&
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : fallback;

    internal long GetLong(string key, long fallback = 0) =>
        Values.TryGetValue(key, out string value) &&
        long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long n) ? n : fallback;

    internal float GetFloat(string key, float fallback = 0f) =>
        Values.TryGetValue(key, out string value) &&
        float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) ? f : fallback;

    internal bool GetBool(string key, bool fallback = false) =>
        Values.TryGetValue(key, out string value) ? value == "1" : fallback;

    /// <summary>Every key it holds.</summary>
    internal IEnumerable<string> Keys => Values.Keys;

    // ------------------------------------------------------------------ writing

    internal void Set(string key, string value)
    {
        if (!Fits(key)) throw new ArgumentException($"'{key}' is not a key the store can keep");
        if (value == null) { Remove(key); return; }
        if (Values.TryGetValue(key, out string was) && was == value) return;
        Values[key] = value;
        _dirty = true;
    }

    internal void Set(string key, int value) => Set(key, value.ToString(CultureInfo.InvariantCulture));
    internal void Set(string key, long value) => Set(key, value.ToString(CultureInfo.InvariantCulture));
    internal void Set(string key, float value) => Set(key, value.ToString("R", CultureInfo.InvariantCulture));
    internal void Set(string key, bool value) => Set(key, value ? "1" : "0");

    internal void Remove(string key)
    {
        if (Values.Remove(key)) _dirty = true;
    }

    /// <summary>Written now if anything changed. Never throws.</summary>
    internal void Save()
    {
        if (!_dirty || _values == null) return;
        try
        {
            string path = PathOf();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var lines = new List<string>(_values.Count);
            foreach (var pair in _values) lines.Add(pair.Key + "=" + Escape(pair.Value));
            string temp = path + ".tmp";
            File.WriteAllLines(temp, lines, new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
            _dirty = false;
        }
        catch (Exception e)
        {
            if (!_saidWrite) Plugin.Log.LogWarning($"[preview] {_id}: could not keep what it saves: {e.Message}");
            _saidWrite = true;
        }
    }

    // ------------------------------------------------------------------ the file

    private Dictionary<string, string> Values
    {
        get
        {
            if (_values != null) return _values;
            _values = new Dictionary<string, string>(StringComparer.Ordinal);
            try
            {
                string path = PathOf();
                if (!File.Exists(path)) return _values;
                foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
                {
                    int cut = line.IndexOf('=');
                    if (cut <= 0) continue;
                    string key = line.Substring(0, cut);
                    if (Fits(key)) _values[key] = Unescape(line.Substring(cut + 1));
                }
                Plugin.Log.LogInfo($"[preview] {_id}: {_values.Count} thing(s) kept from last time{(_testFile ? " (this copy's test file)" : "")}");
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"[preview] {_id}: could not read what it kept last time - starting afresh: {e.Message}");
                _values.Clear();
            }
            return _values;
        }
    }

    private string PathOf()
    {
        if (_path != null) return _path;
        string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Folder, Sub);
        string role = null;
        try { role = Environment.GetEnvironmentVariable("LIARSBAR8P_ROLE"); }
        catch { }
        _testFile = Dev.Enabled && !string.IsNullOrEmpty(role) && role.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
        _path = Path.Combine(root, _testFile ? $"{_id}-{role}.txt" : $"{_id}.txt");
        return _path;
    }

    /// <summary>Letters, digits and . _ - only: a key and an id are written as they are.</summary>
    private static bool Fits(string key)
    {
        if (string.IsNullOrEmpty(key) || key.Length > 128) return false;
        foreach (char c in key)
            if (!(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '.' || c == '_' || c == '-')) return false;
        return true;
    }

    private static string Escape(string value) => value.Replace("\\", "\\\\").Replace("\r", "\\r").Replace("\n", "\\n");

    private static string Unescape(string value)
    {
        if (value.IndexOf('\\') < 0) return value;
        var sb = new StringBuilder(value.Length);
        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            if (c != '\\' || i + 1 == value.Length) { sb.Append(c); continue; }
            char next = value[++i];
            sb.Append(next == 'n' ? '\n' : next == 'r' ? '\r' : next);
        }
        return sb.ToString();
    }

    /// <summary>For the test driver: how much it holds, never what.</summary>
    internal string Describe() => $"{(_values == null ? "not read yet" : $"{_values.Count} key(s)")}{(_dirty ? ", unsaved changes" : "")}";
}
