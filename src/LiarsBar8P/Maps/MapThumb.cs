using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace LiarsBar8P.Maps;

/// <summary>
/// A map's picture (design §1.4: <c>thumbs/&lt;id&gt;.jpg</c>, 512x288, 150 KB or less), for the
/// lobby's MAP strip and for the loading screen.
///
/// Read from the maps folder and decoded with <c>ImageConversion.LoadImage</c> (unstripped; the spike
/// decoded a JPG with it), once per map version and kept for the session: seven pictures of that size
/// are about 3 MB. A picture that is missing, too big, outside the maps folder or not an image is
/// tried once, logged, and left out; the strip then shows a plain card with the map's name.
///
/// <b>The loading screen.</b> The game's lobby plays a short film of the bar while a match loads
/// (<c>Loading/Image/LoadingPlayer</c>, a RawImage showing the lobby's video). With a custom map that
/// film is the base bar's, not the map's, so on every copy that will show the map its picture is laid
/// over the film, filling it and cropped to its shape. The film plays on underneath; nothing of the
/// game's is changed or switched off. If that object is not where it was, there is no cover and the
/// game's film shows, as before.
/// </summary>
internal static class MapThumb
{
    /// <summary>Under the lobby's <c>Loading</c> panel: the picture the loading film plays in.</summary>
    private const string FilmPath = "Image/LoadingPlayer";

    /// <summary>A picture file larger than this is refused unread: the pipeline makes them 150 KB or less.</summary>
    private const long MostBytes = MapIndex.MaxThumbBytes;   // design §1.3: 150 KB, the registry's cap too

    /// <summary>A decoded picture wider or taller than this is refused: it would cost memory for nothing.</summary>
    private const int MostPixels = 2048;

    private static readonly Dictionary<string, Texture2D> _made = new();
    private static readonly HashSet<string> _refused = new();

    private static RectTransform _coverBox;
    private static UnityEngine.UI.RawImage _cover;
    private static IntPtr _coverShows;
    private static string _coverWhy = "not built";

    /// <summary>The map's picture, or null when it has none that can be shown. Cheap after the first call.</summary>
    internal static Texture2D For(MapDefinition def)
    {
        if (def == null || string.IsNullOrEmpty(def.Id)) return null;
        string key = $"{def.Id}:{def.Hash:x8}";
        if (_made.TryGetValue(key, out var tex))
        {
            if (tex != null && !tex.WasCollected) return tex;
            _made.Remove(key);                                  // unloaded under us: read it again
        }
        if (_refused.Contains(key)) return null;

        tex = Load(def, out string why);
        if (tex == null)
        {
            _refused.Add(key);
            MapApi.Log($"{def.Id}: no picture ({why}) - the strip shows a card with its name");
            return null;
        }
        _made[key] = tex;
        MapApi.Log($"{def.Id}: picture {tex.width}x{tex.height} ready");
        return tex;
    }

    private static Texture2D Load(MapDefinition def, out string why)
    {
        string folder, path;
        try
        {
            folder = Path.GetFullPath(MapRegistry.Folder);   // the registry's folder, beside the DLL
            path = Find(def, folder);
        }
        catch (Exception e)
        {
            why = $"the maps folder could not be read: {e.Message}";
            return null;
        }
        if (path == null) { why = "no picture file"; return null; }

        try
        {
            var info = new FileInfo(path);
            if (info.Length <= 0 || info.Length > MostBytes)
            {
                why = $"{info.Name} is {info.Length} bytes";
                return null;
            }
            return Decode(File.ReadAllBytes(path), def.Id, out why);
        }
        catch (Exception e)
        {
            why = $"could not read it: {e.Message}";
            return null;
        }
    }

    /// <summary>The definition's own file, else <c>thumbs/&lt;id&gt;.jpg</c> or <c>.png</c>; only ever inside the maps folder.</summary>
    private static string Find(MapDefinition def, string folder)
    {
        var tries = new List<string>();
        string named = def.PickerThumbFile();
        if (!string.IsNullOrWhiteSpace(named))
        {
            tries.Add(Path.Combine(folder, named));
            tries.Add(Path.Combine(folder, "thumbs", named));
        }
        tries.Add(Path.Combine(folder, "thumbs", def.Id + ".jpg"));
        tries.Add(Path.Combine(folder, "thumbs", def.Id + ".png"));

        string inside = folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        foreach (string one in tries)
        {
            string full = Path.GetFullPath(one);
            if (!full.StartsWith(inside, StringComparison.OrdinalIgnoreCase)) continue;   // "../" in a file name
            if (File.Exists(full)) return full;
        }
        return null;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Texture2D Decode(byte[] bytes, string id, out string why)
    {
        Texture2D tex = null;
        try
        {
            // Without smaller steps: the quality level would take the finest three of them away, and a picture that
            // fills the screen stood there as a mosaic at the lowest one.
            tex = new Texture2D(2, 2, TextureFormat.RGB24, false) { name = $"LB8P_MapThumb_{id}", hideFlags = HideFlags.HideAndDontSave };
            // No longer readable once decoded: the picture is only drawn, so its copy in memory goes.
            if (!ImageConversion.LoadImage(tex, bytes, true))
            {
                why = "not a picture LoadImage can read";
                UnityEngine.Object.Destroy(tex);
                return null;
            }
            if (tex.width > MostPixels || tex.height > MostPixels || tex.width < 8 || tex.height < 8)
            {
                why = $"{tex.width}x{tex.height} is not a picture size the strip uses";
                UnityEngine.Object.Destroy(tex);
                return null;
            }
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            why = null;
            return tex;
        }
        catch (Exception e)
        {
            why = $"decoding failed: {e.Message}";
            if (tex != null) { try { UnityEngine.Object.Destroy(tex); } catch { } }
            return null;
        }
    }

    // ------------------------------------------------------------------ over the loading film

    /// <summary>From the lobby's Start: a hidden picture over the loading film, or none if the film is not where it was.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void BuildCover(LobbyController room)
    {
        _coverBox = null;
        _cover = null;
        _coverShows = IntPtr.Zero;
        _coverWhy = "not built";
        if (room == null) return;
        // Nothing of ours goes near ranked, not even a hidden object under the game's loading film.
        if (RankedGuard.Near) { _coverWhy = "ranked"; return; }

        var loading = room.Loading;
        var film = loading != null ? loading.transform.Find(FilmPath) : null;
        var raw = film != null ? film.GetComponent<UnityEngine.UI.RawImage>() : null;
        if (raw == null)
        {
            _coverWhy = "the loading film is not where it was";
            MapApi.Log($"no map picture on the loading screen: {_coverWhy}");
            return;
        }

        var go = new GameObject("LB8P_MapCover") { layer = 5 };
        var box = go.AddComponent<RectTransform>();
        box.SetParent(film, false);
        box.anchorMin = Vector2.zero;
        box.anchorMax = Vector2.one;
        box.pivot = new Vector2(0.5f, 0.5f);
        box.sizeDelta = Vector2.zero;
        box.anchoredPosition = Vector2.zero;
        var picture = go.AddComponent<UnityEngine.UI.RawImage>();
        picture.raycastTarget = false;
        go.SetActive(false);

        _coverBox = box;
        _cover = picture;
        _coverWhy = "hidden";
    }

    /// <summary>Shows <paramref name="tex"/> over the loading film, or takes the cover away (null). From the 4 Hz upkeep.</summary>
    internal static void Cover(Texture2D tex)
    {
        if (_cover == null) return;
        if (_cover.WasCollected) { _cover = null; _coverBox = null; return; }

        var go = _cover.gameObject;
        if (tex == null)
        {
            if (go.activeSelf) go.SetActive(false);
            _coverShows = IntPtr.Zero;
            _coverWhy = "hidden";
            return;
        }

        if (_coverShows != tex.Pointer)
        {
            _cover.texture = tex;
            _cover.uvRect = Fill(_coverBox.rect.width, _coverBox.rect.height, tex.width, tex.height);
            _coverShows = tex.Pointer;
            _coverWhy = $"{tex.name} over the loading film";
        }
        if (!go.activeSelf) go.SetActive(true);
    }

    /// <summary>True while a map's picture is over the loading film.</summary>
    internal static bool Covering => _cover != null && _coverShows != IntPtr.Zero;

    /// <summary>The part of the picture that fills a box of this shape, cut evenly from both sides or top and bottom.</summary>
    private static Rect Fill(float boxWide, float boxHigh, int picWide, int picHigh)
    {
        if (boxWide <= 0f || boxHigh <= 0f || picWide <= 0 || picHigh <= 0) return new Rect(0f, 0f, 1f, 1f);
        float box = boxWide / boxHigh, pic = (float)picWide / picHigh;
        if (box > pic)
        {
            float high = pic / box;
            return new Rect(0f, (1f - high) / 2f, 1f, high);
        }
        float wide = box / pic;
        return new Rect((1f - wide) / 2f, 0f, wide, 1f);
    }

    /// <summary>For the test driver: the pictures kept and the cover's state.</summary>
    internal static string Describe() =>
        $"pictures {_made.Count} kept, {_refused.Count} refused; loading cover {_coverWhy}";
}
