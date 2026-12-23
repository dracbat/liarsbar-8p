using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;

namespace LiarsBar8P.Maps;

// The maps folder's index, maps.json (design §1.3, format 1), read and checked. This file is plain .NET
// on purpose: no Unity, game or BepInEx type appears in it, so the same code runs in the game and in the
// offline checks (tools/isil_out/ov/maps/regtest), which feed it good and broken folders without a
// game. Everything that needs the engine (the folder's place, the game's fingerprint, thumbnails, the
// lazy hash's thread) is in MapRegistry.cs.
//
// What a refusal looks like: every map the index names gets an entry. An entry the mod cannot show
// carries Why, the player's reason (one of MapWords' English keys, translated later by Words.T), and
// Detail, the exact cause for the log. Nothing here throws on bad data: a broken index is a refusal,
// never an exception, so a hand-edited or half-copied folder only ever means "the game's own bar".

/// <summary>One bundle (or the shared bundle) a map needs, as maps.json lists it.</summary>
internal sealed class MapFile
{
    internal string File;
    internal long Bytes;
    /// <summary>Lower-case hex, 64 characters.</summary>
    internal string Sha256;
    /// <summary>Full path, set once the folder is known.</summary>
    internal string Path;
}

/// <summary>A material the loader re-points to the game's own shader (route B, design §1.9).</summary>
internal sealed class MapMaterial
{
    internal string Name;
    internal string Bundle;
    internal string Shader;
    internal string[] Keywords;
    internal int Queue;
}

/// <summary>
/// One marker of "cameras.spectators": where one of the bar's far spectator cameras stands in this map. The registry
/// (<see cref="MapIndex"/>) and the loader (<c>MapPlan</c>) both read the list with <see cref="ReadAll"/>, and the map
/// tools read the same two forms (MapDef.FromJson):
/// <c>{ "camera": "SpecCams/Virtual Camera (3)", "anchor": "Anchors/Cam_Far" }</c> moves the camera it names, and a plain
/// string, the first form, is an anchor that takes the far camera nearest to it.
/// </summary>
internal sealed class MapSpectator
{
    /// <summary>The bar's camera, as a path or its last part; null for the first form.</summary>
    internal string Camera;
    /// <summary>The marker, a path under the map's root.</summary>
    internal string Anchor;

    /// <summary>The list's markers, in its order. What is neither form is left out, as everywhere in this folder's index.</summary>
    internal static List<MapSpectator> ReadAll(JsonElement list)
    {
        var all = new List<MapSpectator>();
        if (list.ValueKind != JsonValueKind.Array) return all;
        foreach (var e in list.EnumerateArray())
        {
            string Text(string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String && v.GetString().Length > 0 ? v.GetString() : null;
            var one = e.ValueKind == JsonValueKind.String ? new MapSpectator { Anchor = e.GetString() }
                : e.ValueKind == JsonValueKind.Object ? new MapSpectator { Camera = Text("camera"), Anchor = Text("anchor") } : null;
            if (!string.IsNullOrEmpty(one?.Anchor)) all.Add(one);
        }
        return all;
    }

    /// <summary>
    /// Which of the bar's far cameras this marker takes, or -1 when none is left: the one it names, else the nearest. A name
    /// the bar does not have falls back to the nearest too (<paramref name="lost"/>), so the view never stays inside a wall.
    /// </summary>
    internal int Pick(IReadOnlyList<(string Path, float Distance)> free, out bool lost)
    {
        lost = false;
        if (Camera != null)
        {
            for (int i = 0; i < free.Count; i++)
                if (free[i].Path == Camera || free[i].Path.EndsWith("/" + Camera, StringComparison.Ordinal)) return i;
            lost = true;
        }
        int best = -1;
        for (int i = 0; i < free.Count; i++) if (best < 0 || free[i].Distance < free[best].Distance) best = i;
        return best;
    }
}

/// <summary>A one-shot sound the map plays now and then (design §1.12).</summary>
internal sealed class MapOneShot
{
    internal string[] Clips;
    internal float EveryMin, EveryMax;
    internal float Volume;
    internal string At;
}

/// <summary>
/// "audio.start": the map's own start music. It plays once, where the game would play its own (<c>MapMusic</c>).
/// Volumes here and in <see cref="MapMatchMusic"/> are the AudioSource's own, 0 to 1, on the game's source, heard flat.
///
/// People play with voice chat, so music stays well under a voice. The numbers are for a file at -20 LUFS, which every
/// map's music is brought to: <c>Usual</c> puts the start music 14 dB under a voice and the match music 25 dB, and
/// <c>Top</c> is the most the mod plays (11 and 22 dB under), whatever a definition asks for. The map tools hold the
/// same numbers (MapSound.cs) and measure the files.
/// </summary>
internal sealed class MapStartMusic
{
    /// <summary>The clip's asset name in the map's bundles (no path).</summary>
    internal string Clip;
    internal const float Usual = 0.2f, Top = 0.28f;
    /// <summary>What is played, and what the definition asked for: more than <see cref="Top"/> is brought down to it.</summary>
    internal float Volume = Usual, Asked = Usual;

    internal string Describe() => string.Format(CultureInfo.InvariantCulture, "{0} at {1:0.###}{2}", Clip, Volume, Lowered(Asked, Volume));

    internal static string Lowered(float asked, float volume) => asked > volume ? string.Format(CultureInfo.InvariantCulture, " (brought down from {0:0.###})", asked) : "";
}

/// <summary>"audio.music": what the map plays through the match instead of the bar's music, piece after piece.</summary>
internal sealed class MapMatchMusic
{
    internal const int MaxClips = 8;
    internal const float MaxGap = 600f;

    /// <summary>Clip names in the order they play. A match begins with any one of them.</summary>
    internal string[] Clips = Array.Empty<string>();
    internal const float Usual = 0.091f, Top = 0.127f;
    /// <summary>What is played, and what the definition asked for, as in <see cref="MapStartMusic"/>.</summary>
    internal float Volume = Usual, Asked = Usual;
    /// <summary>Seconds of quiet between two plays, picked anew each time. Both 0: one after the other, no pause.</summary>
    internal float GapMin, GapMax;

    internal string Describe() => string.Format(CultureInfo.InvariantCulture, "{0} at {1:0.###}{4}, gap {2:0.#}-{3:0.#} s", string.Join(", ", Clips), Volume, GapMin, GapMax, MapStartMusic.Lowered(Asked, Volume));
}

/// <summary>One of the framework's fixed effects (design §1.3 "fx"). Unknown kinds are kept and skipped by the effects.</summary>
internal sealed class MapFxDef
{
    internal string Kind;
    internal string Lights;
    internal float Amount;
    internal float Speed;
    /// <summary>The whole entry, for fields a later effect reads.</summary>
    internal JsonElement Raw;
}

/// <summary>
/// A map's own chair (design §1.14, maps:chairs): one prefab in the map's assets bundle, shown at every seat in place
/// of the game's chair. Its frame is the seat's: metres, x to the sitter's right, y up from the floor, z towards the
/// table; the prefab's root is the pivot, at the chair's base centre. Offset, rotation and scale fine-tune it from
/// there. The game's chair stays (its collider included); only its renderers are switched off (MapChairs.cs).
/// A map may name up to <see cref="MaxVariants"/> more prefabs, "variants": seat n then shows model n modulo
/// (1 + variants), the base prefab being model 0. The seat's number is the synced one, so every player at the table sees
/// the same chair at the same seat. A build without variants ignores the list and shows the base at every seat.
/// </summary>
internal sealed class MapChairDef
{
    /// <summary>The <c>needs</c> word of a map that cannot be shown without its chairs.</summary>
    internal const string Need = "chairs";

    /// <summary><see cref="Layers"/>: the game chair's light and decal layers (lit like the players). The default.</summary>
    internal const string LayersPlayers = "players";
    /// <summary><see cref="Layers"/>: the prefab's own layers, as authored.</summary>
    internal const string LayersOwn = "own";

    // The limits of the fine-tune. The model itself is made to fit (pivot, seat height, footprint): these only
    // nudge it, so a large value is a mistake in the definition, not a style.
    internal const float MaxShift = 0.15f;      // offset x and z, metres
    internal const float MaxLift = 0.05f;       // offset y, metres
    internal const float MaxTilt = 10f;         // rotation x and z, degrees (y is free)
    internal const float MinScale = 0.8f, MaxScale = 1.25f;
    internal const int MaxNameLength = 64;
    /// <summary>With the base prefab that is one for each of the eight seats.</summary>
    internal const int MaxVariants = 7;

    /// <summary>The prefab's asset name in the map's bundles (no path).</summary>
    internal string Prefab;
    /// <summary>The other chairs' asset names, in the definition's order. Null for a name that cannot be used: it keeps its
    /// place, and its seats show the base, so the other seats' chairs do not move up.</summary>
    internal string[] Variants = Array.Empty<string>();
    /// <summary>What is wrong with the variants list, for the log; null when nothing is. The base chair is shown all the same.</summary>
    internal string VariantsWhy;
    internal float OffsetX, OffsetY, OffsetZ;
    /// <summary>Euler degrees, as Unity's Quaternion.Euler takes them.</summary>
    internal float RotX, RotY, RotZ;
    internal float ScaleX = 1f, ScaleY = 1f, ScaleZ = 1f;
    internal string Layers = LayersPlayers;

    /// <summary>How many models the seats share out: the base and every variant listed, usable or not.</summary>
    internal int Models => 1 + Variants.Length;

    /// <summary>Which model a seat shows: its number modulo <see cref="Models"/>. 0 (the base) for a number not known yet.</summary>
    internal int ModelAt(int seat) => seat <= 0 ? 0 : seat % Models;

    /// <summary>A model's asset name: 0 is the base. Null for a variant whose name cannot be used.</summary>
    internal string ModelName(int model) => model == 0 ? Prefab : Variants[model - 1];

    /// <summary>For the driver's lines.</summary>
    internal string Describe() =>
        string.Format(CultureInfo.InvariantCulture,
            "{0} offset ({1:0.###}, {2:0.###}, {3:0.###}), rotation ({4:0.#}, {5:0.#}, {6:0.#}), scale ({7:0.###}, {8:0.###}, {9:0.###}), layers {10}",
            Prefab, OffsetX, OffsetY, OffsetZ, RotX, RotY, RotZ, ScaleX, ScaleY, ScaleZ, Layers) +
        (Variants.Length > 0 ? $", variants {string.Join(", ", Array.ConvertAll(Variants, v => v ?? "(unusable)"))}" : "");
}

/// <summary>Where a map stands with its files' SHA-256 (checked lazily, design §1.4).</summary>
internal enum MapFilesState { Unchecked, Checking, Ok, Bad }

internal sealed partial class MapDefinition
{
    // Id, Name, Hash and Base are declared in MapApi.cs.

    /// <summary>The def's own version: it goes into the hash, so a rebuilt map with the same files still differs.</summary>
    internal int Version;
    /// <summary>The hash as maps.json writes it: eight lower-case hex digits.</summary>
    internal string HashText;
    /// <summary>en, tr, ru, zh-Hans (words.tsv's columns). A missing or unsafe one is left out; English is the fallback.</summary>
    internal readonly Dictionary<string, string> Description = new(StringComparer.Ordinal);
    /// <summary>The thumbnail's file name (in thumbs/), or null.</summary>
    internal string Thumb;
    /// <summary>The thumbnail's full path, or null when there is no thumbnail file.</summary>
    internal string ThumbPath;
    internal string[] Needs = Array.Empty<string>();
    internal readonly List<MapFile> Files = new();
    internal string Scene;
    internal string Root;

    // origin: the base bar's table pose the map was built around.
    internal float OriginX, OriginY, OriginZ, OriginYaw;
    internal float PosTolerance = 0.01f, YawTolerance = 0.5f;

    // table and clear zone.
    internal bool HideGameTable = true;
    internal float TableTop, TableRadius;
    internal float ClearRadius, ClearHeight;

    // cameras.
    internal string WaitingCamera;
    internal List<MapSpectator> Spectators = new();

    // lighting.
    internal string Probes;
    internal string BarApv;
    internal bool KeepKeyLight = true;
    internal int VolumePriority = 100;

    // tiers.
    internal string TierMedium;
    internal string TierHigh;
    internal int LowForceLod = 1;

    // audio and effects.
    internal string MixerFrom;
    internal readonly List<MapOneShot> OneShots = new();
    /// <summary>The map's own start music, or null: the game's plays (no entry, or one that failed its checks).</summary>
    internal MapStartMusic Start;
    /// <summary>Why the start entry was dropped, for the log; null when it was taken or there was none.</summary>
    internal string StartWhy;
    /// <summary>The map's own music during the match, or null: the bar's plays.</summary>
    internal MapMatchMusic Music;
    /// <summary>Why the music entry was dropped, for the log.</summary>
    internal string MusicWhy;
    internal readonly List<MapFxDef> Fx = new();
    internal readonly List<MapMaterial> Materials = new();

    // the chair (optional, cosmetic).
    /// <summary>The map's own chair, or null: the game's chairs show (no entry, or one that failed its checks).</summary>
    internal MapChairDef Chair;
    /// <summary>Why the chair entry was dropped, for the log; null when it was taken or there was none.</summary>
    internal string ChairWhy;

    /// <summary>The map's folder (the maps folder itself: every map's files sit side by side).</summary>
    internal string Folder;
    /// <summary>A developer map (an ID that starts with '_').</summary>
    internal bool Dev;

    /// <summary>The whole entry as maps.json has it, for any field a later part reads that this half does not.</summary>
    internal JsonElement Raw;

    // The lazy SHA-256 check. Set only by MapRegistry (main thread) and its check's continuation.
    internal volatile MapFilesState FilesState = MapFilesState.Unchecked;
    internal string FilesDetail;

    /// <summary>The description in one of words.tsv's languages (en, tr, ru, zh-Hans), English when that one is missing.</summary>
    internal string DescriptionIn(string language)
    {
        if (language != null && Description.TryGetValue(language, out var s) && s.Length > 0) return s;
        return Description.TryGetValue("en", out var en) ? en : "";
    }
}

/// <summary>maps.json's "pack" and "game" blocks: what the maps were built with and against.</summary>
internal sealed class MapPackInfo
{
    internal int Format;
    internal string Version;
    internal string Unity;
    internal string Hdrp;
    /// <summary>The fingerprint the maps were built against (MapFingerprint.Compare).</summary>
    internal readonly MapFingerprint.Expected Game = new();
    /// <summary>lb8p_shared.bundle, which every map's materials may use; null when the index has none.</summary>
    internal MapFile Shared;
}

/// <summary>One map the index names, shown or refused.</summary>
internal sealed class MapEntry
{
    /// <summary>The ID as written (may be bad: then it is only for the log).</summary>
    internal string Id;
    /// <summary>The parsed map, null when it could not be read at all.</summary>
    internal MapDefinition Def;
    /// <summary>null: the map passed every cheap check. Otherwise a MapWords reason (English key).</summary>
    internal string Why;
    /// <summary>The exact cause, for the log.</summary>
    internal string Detail;
    internal bool Ok => Why == null && Def != null;
}

/// <summary>The whole folder as the last scan read it.</summary>
internal sealed class MapIndexResult
{
    /// <summary>The maps folder (absent: no maps installed, which is not an error).</summary>
    internal string Folder;
    internal bool FolderFound;
    internal bool IndexFound;
    /// <summary>A refusal of the whole index (bad JSON, wrong format): every entry carries it too.</summary>
    internal string Why;
    internal string Detail;
    internal MapPackInfo Pack;
    internal readonly List<MapEntry> Entries = new();
}

/// <summary>What the scan may accept, set by the running mod (and by the offline checks).</summary>
internal sealed class MapIndexOptions
{
    /// <summary>Developer maps (<c>_spike</c>) are listed: developer mode is on.</summary>
    internal bool Dev;
    /// <summary>The base bars this DLL can hide and load over (scene names; v1: the Underground, <c>Game</c>).</summary>
    internal ICollection<string> Bases = new[] { "Game" };
    /// <summary>The framework features a map may name in <c>needs</c>.</summary>
    internal ICollection<string> Supports = Array.Empty<string>();
    /// <summary>Check that every listed file is there with its listed size (cheap: one stat each).</summary>
    internal bool StatFiles = true;
}

/// <summary>Reads and checks maps.json (design §1.3-1.4). Pure .NET; never throws on bad data.</summary>
internal static class MapIndex
{
    /// <summary>The one format this DLL reads. A higher one is a newer pipeline: "it needs a newer mod".</summary>
    internal const int Format = 1;

    /// <summary>The longest name the lobby strip shows whole.</summary>
    internal const int MaxNameLength = 40;

    /// <summary>The thumbnail's size cap (design §1.4: 512x288, 150 KB or less). A bigger one is not decoded.</summary>
    internal const long MaxThumbBytes = 150 * 1024;

    /// <summary>The four description languages, words.tsv's columns.</summary>
    internal static readonly string[] Languages = { "en", "tr", "ru", "zh-Hans" };

    /// <summary>Reads the folder: no folder or no index means no maps; anything else is listed, shown or refused.</summary>
    internal static MapIndexResult Scan(string folder, MapIndexOptions options)
    {
        var result = new MapIndexResult { Folder = folder };
        try
        {
            result.FolderFound = !string.IsNullOrEmpty(folder) && Directory.Exists(folder);
            if (!result.FolderFound) return result;
            string index = System.IO.Path.Combine(folder, MapApi.IndexName);
            result.IndexFound = File.Exists(index);
            if (!result.IndexFound)
            {
                result.Why = MapWords.Damaged;
                result.Detail = $"the maps folder has no {MapApi.IndexName}";
                return result;
            }
            string json = File.ReadAllText(index, Encoding.UTF8);
            return Parse(json, folder, options, result);
        }
        catch (Exception e)
        {
            result.Why = MapWords.Damaged;
            result.Detail = $"the maps folder could not be read: {e.GetType().Name}: {e.Message}";
            return result;
        }
    }

    /// <summary>Checks an index's text against a folder. <paramref name="into"/> is the result to fill (Scan's), or null.</summary>
    internal static MapIndexResult Parse(string json, string folder, MapIndexOptions options, MapIndexResult into = null)
    {
        var result = into ?? new MapIndexResult { Folder = folder, FolderFound = true, IndexFound = true };
        options ??= new MapIndexOptions();
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(json ?? "", new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        }
        catch (Exception e)
        {
            result.Why = MapWords.Damaged;
            result.Detail = $"{MapApi.IndexName} is not valid JSON: {e.Message}";
            return result;
        }

        using (doc)
        {
            var top = doc.RootElement;
            if (top.ValueKind != JsonValueKind.Object)
            {
                result.Why = MapWords.Damaged;
                result.Detail = $"{MapApi.IndexName} is not a JSON object";
                return result;
            }

            // The format first: a newer one may have changed anything below, so nothing else is trusted.
            if (!Int(top, "format", out int format))
            {
                result.Why = MapWords.Damaged;
                result.Detail = $"{MapApi.IndexName} has no format number";
                return result;
            }
            var pack = new MapPackInfo { Format = format };
            result.Pack = pack;
            if (format > Format)
            {
                result.Why = MapWords.NeedsNewer;
                result.Detail = $"{MapApi.IndexName} is format {format}; this mod reads format {Format}";
                ListOnly(top, result);
                return result;
            }
            if (format < 1)
            {
                result.Why = MapWords.Damaged;
                result.Detail = $"{MapApi.IndexName} has format {format}, which no build writes";
                return result;
            }

            string packWhy = ReadPack(top, folder, options, pack);
            if (packWhy != null)
            {
                result.Why = MapWords.Damaged;
                result.Detail = packWhy;
                ListOnly(top, result);
                return result;
            }

            if (!top.TryGetProperty("maps", out var maps) || maps.ValueKind != JsonValueKind.Array)
            {
                result.Why = MapWords.Damaged;
                result.Detail = $"{MapApi.IndexName} has no maps list";
                return result;
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            int n = 0;
            foreach (var m in maps.EnumerateArray())
            {
                n++;
                var entry = ReadMap(m, n, folder, options, pack);
                if (entry.Ok && !seen.Add(entry.Id))
                {
                    entry.Why = MapWords.Damaged;
                    entry.Detail = $"a second map with the ID '{entry.Id}' (the first one is kept)";
                }
                result.Entries.Add(entry);
            }
        }
        return result;
    }

    /// <summary>A refused index still names its maps in the list, so the log says which ones it took down.</summary>
    private static void ListOnly(JsonElement top, MapIndexResult result)
    {
        if (!top.TryGetProperty("maps", out var maps) || maps.ValueKind != JsonValueKind.Array) return;
        int n = 0;
        foreach (var m in maps.EnumerateArray())
        {
            n++;
            string id = m.ValueKind == JsonValueKind.Object ? Str(m, "id") : null;
            result.Entries.Add(new MapEntry { Id = id ?? $"#{n}", Why = result.Why, Detail = result.Detail });
        }
    }

    private static string ReadPack(JsonElement top, string folder, MapIndexOptions options, MapPackInfo pack)
    {
        if (!top.TryGetProperty("pack", out var p) || p.ValueKind != JsonValueKind.Object) return "the index has no pack block";
        pack.Version = Str(p, "version");
        pack.Unity = Str(p, "unity");
        pack.Hdrp = Str(p, "hdrp");
        if (string.IsNullOrEmpty(pack.Unity)) return "the pack block names no Unity version (the fingerprint needs it)";
        pack.Game.Unity = pack.Unity;

        // "game": the fingerprint. Every part but the quality assets may be 0 or absent (not recorded):
        // then that part is not compared. A missing block would leave nothing to compare, so it is a refusal.
        if (!top.TryGetProperty("game", out var g) || g.ValueKind != JsonValueKind.Object) return "the index has no game block (the fingerprint)";
        pack.Game.QualityAssets = Strings(g, "qualityAssets");
        if (pack.Game.QualityAssets.Length == 0) return "the game block lists no quality assets";
        if (Int(g, "litKeywords", out int lk)) pack.Game.LitKeywords = lk;
        if (Int(g, "litSets", out int ls)) pack.Game.LitSets = ls;
        if (Int(g, "unlitKeywords", out int uk)) pack.Game.UnlitKeywords = uk;
        var probes = Strings(g, "qualityProbes");
        if (probes.Length > 0) pack.Game.QualityProbes = probes;
        var gfx = Strings(g, "graphics");
        if (gfx.Length > 0) pack.Game.Graphics = gfx;

        if (top.TryGetProperty("shared", out var s) && s.ValueKind == JsonValueKind.Object)
        {
            string why = ReadFile(s, folder, options, out var shared);
            if (why != null) return $"the shared bundle: {why}";
            pack.Shared = shared;
        }
        return null;
    }

    private static MapEntry ReadMap(JsonElement m, int n, string folder, MapIndexOptions options, MapPackInfo pack)
    {
        var entry = new MapEntry();
        if (m.ValueKind != JsonValueKind.Object)
        {
            entry.Id = $"#{n}";
            entry.Why = MapWords.Damaged;
            entry.Detail = $"map #{n} is not a JSON object";
            return entry;
        }

        string id = Str(m, "id");
        entry.Id = id ?? $"#{n}";
        if (string.IsNullOrEmpty(id)) return Refuse(entry, MapWords.Damaged, $"map #{n} has no ID");
        bool dev = id.StartsWith("_", StringComparison.Ordinal);
        if (!MapApi.IsMapId(id, true))
            return Refuse(entry, MapWords.Damaged, $"'{Clip(id)}' is not a map ID ([a-z0-9_], 1-{MapApi.MaxIdLength}, not stock or random)");
        if (dev && !options.Dev)
            return Refuse(entry, MapWords.NotInstalled, "a developer map, listed only with developer mode on");

        var def = new MapDefinition { Id = id, Dev = dev, Folder = folder, Raw = m.Clone() };
        entry.Def = def;

        if (!Int(m, "version", out def.Version) || def.Version < 1) return Refuse(entry, MapWords.Damaged, "no version (a whole number from 1)");

        def.Name = Str(m, "name");
        if (string.IsNullOrWhiteSpace(def.Name)) return Refuse(entry, MapWords.Damaged, "no name");
        if (def.Name.Length > MaxNameLength) return Refuse(entry, MapWords.Damaged, $"its name is longer than {MaxNameLength} characters");
        if (Unsafe(def.Name)) return Refuse(entry, MapWords.Damaged, "its name has '<' or '>' (rich text is not allowed)");

        if (m.TryGetProperty("description", out var d) && d.ValueKind == JsonValueKind.Object)
            foreach (string lang in Languages)
            {
                string text = Str(d, lang);
                if (string.IsNullOrEmpty(text)) continue;
                if (Unsafe(text)) continue; // the words.tsv rule: no '<' or '>'. That language falls back to English.
                def.Description[lang] = text;
            }

        // The base bar: one this DLL knows how to hide. A map over another bar needs a newer mod.
        def.Base = Str(m, "base");
        if (string.IsNullOrEmpty(def.Base)) return Refuse(entry, MapWords.Damaged, "no base bar");
        if (!Contains(options.Bases, def.Base)) return Refuse(entry, MapWords.NeedsNewer, $"its base bar '{Clip(def.Base)}' is not one this mod knows ({string.Join(", ", options.Bases)})");

        def.Needs = Strings(m, "needs");
        foreach (string need in def.Needs)
            if (!Contains(options.Supports, need)) return Refuse(entry, MapWords.NeedsNewer, $"it needs '{Clip(need)}', which this mod does not have");

        // The files: plain names in the maps folder, each with its size and SHA-256.
        if (!m.TryGetProperty("files", out var files) || files.ValueKind != JsonValueKind.Array) return Refuse(entry, MapWords.Damaged, "no files list");
        foreach (var f in files.EnumerateArray())
        {
            string why = ReadFile(f, folder, options, out var file);
            if (why != null) return Refuse(entry, MapWords.Damaged, why);
            def.Files.Add(file);
        }
        if (def.Files.Count == 0) return Refuse(entry, MapWords.Damaged, "its files list is empty");

        // The hash is what the sync sends, so it must be the one these files give, or two copies
        // with different builds would think they match. The pipeline's rule (MapBuild.Fnv):
        // FNV-1a 32 over UTF-8 of the version then every file's SHA-256, in list order.
        def.HashText = Str(m, "hash");
        if (def.HashText == null || def.HashText.Length != 8 || !uint.TryParse(def.HashText, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out def.Hash))
            return Refuse(entry, MapWords.Damaged, "no hash (eight hex digits)");
        def.HashText = def.HashText.ToLowerInvariant();
        uint expected = HashOf(def.Version, def.Files);
        if (expected != def.Hash)
            return Refuse(entry, MapWords.Damaged, $"its hash {def.HashText} is not the one its version and files give ({expected:x8})");

        def.Scene = Str(m, "scene");
        if (string.IsNullOrEmpty(def.Scene)) return Refuse(entry, MapWords.Damaged, "no scene path");
        def.Root = Str(m, "root");
        if (string.IsNullOrEmpty(def.Root)) return Refuse(entry, MapWords.Damaged, "no root name");

        if (!m.TryGetProperty("origin", out var o) || o.ValueKind != JsonValueKind.Object || !Floats(o, "pos", 3, out var pos))
            return Refuse(entry, MapWords.Damaged, "no origin (pos, three numbers)");
        def.OriginX = pos[0]; def.OriginY = pos[1]; def.OriginZ = pos[2];
        Float(o, "yaw", ref def.OriginYaw);
        Float(o, "posTol", ref def.PosTolerance);
        Float(o, "yawTol", ref def.YawTolerance);
        if (def.PosTolerance <= 0f || def.YawTolerance <= 0f) return Refuse(entry, MapWords.Damaged, "its origin tolerances are not above 0");

        if (m.TryGetProperty("table", out var t) && t.ValueKind == JsonValueKind.Object)
        {
            Bool(t, "hideGameTable", ref def.HideGameTable);
            Float(t, "top", ref def.TableTop);
            Float(t, "radius", ref def.TableRadius);
        }
        if (m.TryGetProperty("clear", out var c) && c.ValueKind == JsonValueKind.Object)
        {
            Float(c, "radius", ref def.ClearRadius);
            Float(c, "height", ref def.ClearHeight);
        }
        if (m.TryGetProperty("cameras", out var cams) && cams.ValueKind == JsonValueKind.Object)
        {
            def.WaitingCamera = Str(cams, "waiting");
            if (cams.TryGetProperty("spectators", out var far)) def.Spectators = MapSpectator.ReadAll(far);
        }
        if (m.TryGetProperty("lighting", out var l) && l.ValueKind == JsonValueKind.Object)
        {
            def.Probes = Str(l, "probes");
            def.BarApv = Str(l, "barApv");
            Bool(l, "keepKeyLight", ref def.KeepKeyLight);
            if (Int(l, "volumePriority", out int vp)) def.VolumePriority = vp;
        }
        if (m.TryGetProperty("tiers", out var tiers) && tiers.ValueKind == JsonValueKind.Object)
        {
            def.TierMedium = Str(tiers, "medium");
            def.TierHigh = Str(tiers, "high");
            if (Int(tiers, "lowForceLod", out int lod)) def.LowForceLod = lod;
        }
        if (m.TryGetProperty("audio", out var a) && a.ValueKind == JsonValueKind.Object)
        {
            def.MixerFrom = Str(a, "mixerFrom");
            if (a.TryGetProperty("oneShots", out var shots) && shots.ValueKind == JsonValueKind.Array)
                foreach (var s in shots.EnumerateArray())
                {
                    if (s.ValueKind != JsonValueKind.Object) continue;
                    var one = new MapOneShot { Clips = Strings(s, "clips"), At = Str(s, "at"), Volume = 1f };
                    Float(s, "volume", ref one.Volume);
                    if (Floats(s, "every", 2, out var every)) { one.EveryMin = every[0]; one.EveryMax = every[1]; }
                    if (one.Clips.Length > 0) def.OneShots.Add(one);
                }
            // Optional like the chair: an entry that fails its checks leaves the game's own music there, never the map out.
            if (a.TryGetProperty("start", out var start) && start.ValueKind != JsonValueKind.Null)
                def.Start = ReadStart(start, out def.StartWhy);
            if (a.TryGetProperty("music", out var music) && music.ValueKind != JsonValueKind.Null)
                def.Music = ReadMusic(music, out def.MusicWhy);
        }
        if (m.TryGetProperty("fx", out var fx) && fx.ValueKind == JsonValueKind.Array)
            foreach (var e in fx.EnumerateArray())
            {
                if (e.ValueKind != JsonValueKind.Object) continue;
                var one = new MapFxDef { Kind = Str(e, "kind"), Lights = Str(e, "lights"), Raw = e.Clone() };
                Float(e, "amount", ref one.Amount);
                Float(e, "speed", ref one.Speed);
                if (!string.IsNullOrEmpty(one.Kind)) def.Fx.Add(one);
            }
        if (m.TryGetProperty("materials", out var mats) && mats.ValueKind == JsonValueKind.Array)
            foreach (var e in mats.EnumerateArray())
            {
                if (e.ValueKind != JsonValueKind.Object) continue;
                var one = new MapMaterial { Name = Str(e, "name"), Bundle = Str(e, "bundle"), Shader = Str(e, "shader"), Keywords = Strings(e, "keywords") };
                if (Int(e, "queue", out int q)) one.Queue = q;
                if (!string.IsNullOrEmpty(one.Name)) def.Materials.Add(one);
            }

        // The chair is cosmetic: an entry that fails its checks is dropped (the game's chairs show) and the map
        // stays, as an unsafe description or a bad thumbnail name does. Only a map that says it cannot be shown
        // without its chairs ("needs": ["chairs"]) is refused for it.
        if (m.TryGetProperty("chair", out var chair) && chair.ValueKind != JsonValueKind.Null)
            def.Chair = ReadChair(chair, out def.ChairWhy);
        if (def.Chair == null && Contains(def.Needs, MapChairDef.Need))
            return Refuse(entry, MapWords.Damaged, def.ChairWhy != null
                ? $"it needs its chairs, and its chair entry cannot be used: {def.ChairWhy}"
                : "it needs its chairs, and names none");

        // The thumbnail is optional: without it the picker shows a plain card with the name. A name that
        // is not a plain file is ignored rather than refused (it is only a picture).
        def.Thumb = Str(m, "thumb");
        if (!string.IsNullOrEmpty(def.Thumb) && PlainName(def.Thumb) && folder != null)
        {
            string inThumbs = System.IO.Path.Combine(folder, "thumbs", def.Thumb);
            string beside = System.IO.Path.Combine(folder, def.Thumb);
            def.ThumbPath = File.Exists(inThumbs) ? inThumbs : File.Exists(beside) ? beside : null;
        }
        return entry;
    }

    private static MapEntry Refuse(MapEntry entry, string why, string detail)
    {
        entry.Why = why;
        entry.Detail = detail;
        return entry;
    }

    /// <summary>One file entry: a plain name, its size, its SHA-256, and (when asked) there with that size.</summary>
    private static string ReadFile(JsonElement f, string folder, MapIndexOptions options, out MapFile file)
    {
        file = null;
        if (f.ValueKind != JsonValueKind.Object) return "a file entry is not a JSON object";
        string name = Str(f, "file");
        if (string.IsNullOrEmpty(name)) return "a file entry has no name";
        // Only plain names: a path in the index would let a damaged or hostile maps.json open files
        // anywhere on the disk. Bundles always sit in the maps folder itself.
        if (!PlainName(name)) return $"'{Clip(name)}' is not a plain file name";
        if (!Long(f, "bytes", out long bytes) || bytes <= 0) return $"{name} has no size";
        string sha = Str(f, "sha256");
        if (sha == null || sha.Length != 64 || !IsHex(sha)) return $"{name} has no SHA-256 (64 hex digits)";
        file = new MapFile { File = name, Bytes = bytes, Sha256 = sha.ToLowerInvariant(), Path = folder != null ? System.IO.Path.Combine(folder, name) : name };
        if (!options.StatFiles || folder == null) return null;
        var info = new FileInfo(file.Path);
        if (!info.Exists) return $"{name} is missing";
        if (info.Length != bytes) return $"{name} is {info.Length} bytes, not the {bytes} the index lists";
        return null;
    }

    /// <summary>
    /// The map's "chair" entry (maps:chairs), checked. Null and why when it cannot be used: the map then shows the
    /// game's chairs. The shape:
    /// <code>"chair": { "prefab": "CH_keep", "offset": [0, 0, 0], "rotation": [0, 0, 0], "scale": 1, "layers": "players",
    ///   "variants": ["CH_keep_B", "CH_keep_C"] }</code>
    /// Only "prefab" is required. "scale" is one number or three. Unknown fields are left for a later mod. A fault in
    /// "variants" never costs the map its chair: it is noted in <see cref="MapChairDef.VariantsWhy"/> and the base stands in.
    /// </summary>
    internal static MapChairDef ReadChair(JsonElement e, out string why)
    {
        why = null;
        if (e.ValueKind != JsonValueKind.Object) { why = "the chair entry is not a JSON object"; return null; }
        var c = new MapChairDef { Prefab = Str(e, "prefab") };
        if (string.IsNullOrWhiteSpace(c.Prefab)) { why = "the chair names no prefab"; return null; }
        if (!AssetName(c.Prefab)) { why = $"the chair's prefab '{Clip(c.Prefab)}' is not a plain asset name (letters, digits, space, _ - . ( ), at most {MapChairDef.MaxNameLength})"; return null; }

        if (e.TryGetProperty("offset", out _))
        {
            if (!Floats(e, "offset", 3, out var o)) { why = "the chair's offset is not three numbers"; return null; }
            c.OffsetX = o[0]; c.OffsetY = o[1]; c.OffsetZ = o[2];
            if (Math.Abs(c.OffsetX) > MapChairDef.MaxShift || Math.Abs(c.OffsetZ) > MapChairDef.MaxShift || Math.Abs(c.OffsetY) > MapChairDef.MaxLift)
            {
                why = string.Format(CultureInfo.InvariantCulture,
                    "the chair's offset ({0:0.###}, {1:0.###}, {2:0.###}) is past the fine-tune limits (x and z within {3} m, y within {4} m): make the model fit instead",
                    c.OffsetX, c.OffsetY, c.OffsetZ, MapChairDef.MaxShift, MapChairDef.MaxLift);
                return null;
            }
        }
        if (e.TryGetProperty("rotation", out _))
        {
            if (!Floats(e, "rotation", 3, out var r)) { why = "the chair's rotation is not three numbers (Euler degrees)"; return null; }
            c.RotX = r[0]; c.RotY = r[1]; c.RotZ = r[2];
            if (Math.Abs(c.RotX) > MapChairDef.MaxTilt || Math.Abs(c.RotZ) > MapChairDef.MaxTilt || Math.Abs(c.RotY) > 360f)
            {
                why = string.Format(CultureInfo.InvariantCulture,
                    "the chair's rotation ({0:0.#}, {1:0.#}, {2:0.#}) tilts it more than {3} degrees (or turns it past 360): a chair stands upright",
                    c.RotX, c.RotY, c.RotZ, MapChairDef.MaxTilt);
                return null;
            }
        }
        if (e.TryGetProperty("scale", out var s))
        {
            if (s.ValueKind == JsonValueKind.Number)
            {
                if (!s.TryGetDouble(out double one) || double.IsNaN(one) || double.IsInfinity(one)) { why = "the chair's scale is not a number"; return null; }
                c.ScaleX = c.ScaleY = c.ScaleZ = (float)one;
            }
            else if (Floats(e, "scale", 3, out var three)) { c.ScaleX = three[0]; c.ScaleY = three[1]; c.ScaleZ = three[2]; }
            else { why = "the chair's scale is not one number or three"; return null; }
            foreach (float v in new[] { c.ScaleX, c.ScaleY, c.ScaleZ })
                if (v < MapChairDef.MinScale || v > MapChairDef.MaxScale)
                {
                    why = string.Format(CultureInfo.InvariantCulture,
                        "the chair's scale ({0:0.###}, {1:0.###}, {2:0.###}) is outside {3}-{4}: model the chair at its real size",
                        c.ScaleX, c.ScaleY, c.ScaleZ, MapChairDef.MinScale, MapChairDef.MaxScale);
                    return null;
                }
        }
        if (e.TryGetProperty("layers", out var layers))
        {
            string l = layers.ValueKind == JsonValueKind.String ? layers.GetString() : null;
            if (l != MapChairDef.LayersPlayers && l != MapChairDef.LayersOwn)
            {
                why = $"the chair's layers is '{Clip(l ?? layers.ValueKind.ToString())}', not '{MapChairDef.LayersPlayers}' or '{MapChairDef.LayersOwn}'";
                return null;
            }
            c.Layers = l;
        }
        if (e.TryGetProperty("variants", out var variants) && variants.ValueKind != JsonValueKind.Null) ReadVariants(variants, c);
        return c;
    }

    /// <summary>
    /// The chair's "variants": at most <see cref="MapChairDef.MaxVariants"/> names under the prefab's own name rules. A
    /// list that is no list, or too long, is left out whole; one bad name costs only its own seats, which show the base.
    /// </summary>
    private static void ReadVariants(JsonElement list, MapChairDef c)
    {
        if (list.ValueKind != JsonValueKind.Array) { c.VariantsWhy = "the chair's variants is not a list of prefab names"; return; }
        int n = list.GetArrayLength();
        if (n > MapChairDef.MaxVariants) { c.VariantsWhy = $"the chair has {n} variants, at most {MapChairDef.MaxVariants}"; return; }
        var names = new string[n];
        var bad = new List<string>();
        int i = 0;
        foreach (var v in list.EnumerateArray())
        {
            string name = v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            if (!string.IsNullOrWhiteSpace(name) && AssetName(name)) names[i] = name;
            else bad.Add(v.ValueKind == JsonValueKind.String ? $"'{Clip(name)}'" : $"number {i + 1} ({v.ValueKind})");
            i++;
        }
        c.Variants = names;
        if (bad.Count > 0) c.VariantsWhy = $"not a plain asset name in the chair's variants: {string.Join(", ", bad)}";
    }

    /// <summary>
    /// The map's "audio.start" entry, checked. Null and why when it cannot be used: the game's own start music plays.
    /// <code>"start": { "clip": "mus_hk_start", "volume": 0.2 }</code>
    /// </summary>
    internal static MapStartMusic ReadStart(JsonElement e, out string why)
    {
        why = null;
        if (e.ValueKind != JsonValueKind.Object) { why = "audio.start is not a JSON object"; return null; }
        var s = new MapStartMusic { Clip = Str(e, "clip") };
        if (string.IsNullOrWhiteSpace(s.Clip)) { why = "audio.start names no clip"; return null; }
        if (!AssetName(s.Clip)) { why = $"audio.start's clip '{Clip(s.Clip)}' is not a plain asset name"; return null; }
        why = Volume(e, "audio.start", ref s.Asked);
        s.Volume = Math.Min(s.Asked, MapStartMusic.Top);
        return why == null ? s : null;
    }

    /// <summary>
    /// The map's "audio.music" entry, checked. Null and why when it cannot be used: the bar's music plays.
    /// <code>"music": { "clips": ["mus_hk_1", "mus_hk_2"], "volume": 0.091, "gap": [20, 60] }</code>
    /// </summary>
    internal static MapMatchMusic ReadMusic(JsonElement e, out string why)
    {
        why = null;
        if (e.ValueKind != JsonValueKind.Object) { why = "audio.music is not a JSON object"; return null; }
        if (!e.TryGetProperty("clips", out var clips) || clips.ValueKind != JsonValueKind.Array || clips.GetArrayLength() == 0)
        {
            why = "audio.music names no clips";
            return null;
        }
        int n = clips.GetArrayLength();
        if (n > MapMatchMusic.MaxClips) { why = $"audio.music has {n} clips, at most {MapMatchMusic.MaxClips}"; return null; }
        var names = new List<string>();
        foreach (var c in clips.EnumerateArray())
        {
            string name = c.ValueKind == JsonValueKind.String ? c.GetString() : null;
            if (string.IsNullOrWhiteSpace(name) || !AssetName(name))
            {
                why = $"audio.music's clip {names.Count + 1} ({(name != null ? $"'{Clip(name)}'" : c.ValueKind.ToString())}) is not a plain asset name";
                return null;
            }
            names.Add(name);
        }
        var m = new MapMatchMusic { Clips = names.ToArray() };
        why = Volume(e, "audio.music", ref m.Asked);
        if (why != null) return null;
        m.Volume = Math.Min(m.Asked, MapMatchMusic.Top);
        if (e.TryGetProperty("gap", out _))
        {
            if (!Floats(e, "gap", 2, out var gap) || gap[0] < 0f || gap[1] < gap[0] || gap[1] > MapMatchMusic.MaxGap)
            {
                why = $"audio.music's gap is not two numbers of seconds, the smaller first, 0 to {MapMatchMusic.MaxGap}";
                return null;
            }
            m.GapMin = gap[0];
            m.GapMax = gap[1];
        }
        return m;
    }

    /// <summary>A "volume" from 0 to 1, left alone when there is none. Null, or what is wrong with it.</summary>
    private static string Volume(JsonElement e, string where, ref float volume)
    {
        if (!e.TryGetProperty("volume", out var v)) return null;
        if (v.ValueKind != JsonValueKind.Number || !v.TryGetDouble(out double d) || !(d >= 0.0 && d <= 1.0)) return $"{where}'s volume is not a number from 0 to 1";
        volume = (float)d;
        return null;
    }

    /// <summary>An asset's name as a bundle lists it: no path, no wildcard, nothing a log or a lookup could misread.</summary>
    private static bool AssetName(string name)
    {
        if (name.Length > MapChairDef.MaxNameLength || name.Trim().Length != name.Length) return false;
        foreach (char ch in name)
            if (!(ch >= 'a' && ch <= 'z') && !(ch >= 'A' && ch <= 'Z') && !(ch >= '0' && ch <= '9') &&
                ch != '_' && ch != '-' && ch != '.' && ch != ' ' && ch != '(' && ch != ')') return false;
        return true;
    }

    /// <summary>FNV-1a, 32 bits, over UTF-8 of the version then every file's SHA-256 (lower-case hex), in order. The pipeline's MapBuild.Fnv.</summary>
    internal static uint HashOf(int version, IEnumerable<MapFile> files)
    {
        var text = new StringBuilder(version.ToString(CultureInfo.InvariantCulture));
        foreach (var f in files) text.Append(f.Sha256);
        uint h = 2166136261;
        foreach (byte b in Encoding.UTF8.GetBytes(text.ToString())) { h ^= b; h *= 16777619; }
        return h;
    }

    // ------------------------------------------------------------------ the driver's list

    /// <summary>
    /// The driver's <c>map list</c> lines (design §6.1): the folder, then every map with its state or its
    /// refusal and the exact cause. <paramref name="printWhy"/> is the fingerprint's failure (null: passed
    /// or not checked yet; <paramref name="printState"/> says which).
    /// </summary>
    internal static List<string> Lines(MapIndexResult r, string printState, string printWhy)
    {
        var lines = new List<string>();
        if (r == null) { lines.Add("not scanned yet"); return lines; }
        if (!r.FolderFound) { lines.Add($"no maps installed (no folder {r.Folder})"); return lines; }
        string pack = r.Pack != null ? $"format {r.Pack.Format}, pack {r.Pack.Version ?? "?"}, built with Unity {r.Pack.Unity ?? "?"} and HDRP {r.Pack.Hdrp ?? "?"}" : "no pack info";
        int ok = 0;
        foreach (var e in r.Entries) if (e.Ok) ok++;
        lines.Add($"folder {r.Folder}: {pack}; {r.Entries.Count} listed, {ok} pass the checks; fingerprint {printState}{(printWhy != null ? $": {printWhy}" : "")}" +
                  (r.Why != null ? $"; the index is refused: {r.Why} ({r.Detail})" : ""));
        foreach (var e in r.Entries) lines.Add(Line(e, printWhy));
        return lines;
    }

    /// <summary>One map's line: shown, or refused with the player's reason and the cause.</summary>
    internal static string Line(MapEntry e, string printWhy)
    {
        var d = e.Def;
        string head = d != null && d.HashText != null ? $"{e.Id} v{d.Version} {d.HashText} '{d.Name}' over {d.Base}" : e.Id;
        if (!e.Ok) return $"{head}: refused: {e.Why} ({e.Detail})";
        if (printWhy != null) return $"{head}: refused: {MapWords.NotChecked} ({printWhy})";
        switch (d.FilesState)
        {
            case MapFilesState.Bad: return $"{head}: refused: {MapWords.Damaged} ({d.FilesDetail})";
            case MapFilesState.Ok: return $"{head}: ok, files checked ({Size(d)})";
            case MapFilesState.Checking: return $"{head}: ok, files being checked ({Size(d)})";
            default: return $"{head}: ok, files not checked yet ({Size(d)})";
        }
    }

    private static string Size(MapDefinition d)
    {
        long bytes = 0;
        foreach (var f in d.Files) bytes += f.Bytes;
        return string.Format(CultureInfo.InvariantCulture, "{0} file(s), {1:F1} MB{2}{3}{4}", d.Files.Count, bytes / 1048576.0,
            d.ThumbPath != null ? ", thumbnail" : ", no thumbnail", ChairNote(d), MusicNote(d));
    }

    /// <summary>The map list's word on the music: the map's own, or why the game's plays instead.</summary>
    internal static string MusicNote(MapDefinition d) =>
        (d.Start != null ? $", start music {d.Start.Describe()}" : d.StartWhy != null ? $", the game's start music (entry dropped: {d.StartWhy})" : "") +
        (d.Music != null ? $", match music {d.Music.Describe()}" : d.MusicWhy != null ? $", the bar's music (entry dropped: {d.MusicWhy})" : "");

    /// <summary>The map list's word on the chair: its prefab, or why the game's chairs show instead.</summary>
    internal static string ChairNote(MapDefinition d) =>
        d.Chair != null ? $", chair {d.Chair.Prefab}" +
                          (d.Chair.Variants.Length > 0 ? $" and {d.Chair.Variants.Length} variant(s)" : "") +
                          (d.Chair.VariantsWhy != null ? $" ({d.Chair.VariantsWhy})" : "")
        : d.ChairWhy != null ? $", the game's chairs (chair entry dropped: {d.ChairWhy})"
        : "";

    // ------------------------------------------------------------------ JSON helpers (lenient on shape, strict on meaning)

    private static string Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static bool Int(JsonElement e, string name, out int value)
    {
        value = 0;
        return e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out value);
    }

    private static bool Long(JsonElement e, string name, out long value)
    {
        value = 0;
        return e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out value);
    }

    private static void Float(JsonElement e, string name, ref float value)
    {
        if (e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out double d) && !double.IsNaN(d) && !double.IsInfinity(d))
            value = (float)d;
    }

    private static void Bool(JsonElement e, string name, ref bool value)
    {
        if (e.TryGetProperty(name, out var v) && (v.ValueKind == JsonValueKind.True || v.ValueKind == JsonValueKind.False)) value = v.GetBoolean();
    }

    private static bool Floats(JsonElement e, string name, int count, out float[] values)
    {
        values = null;
        if (!e.TryGetProperty(name, out var v) || v.ValueKind != JsonValueKind.Array || v.GetArrayLength() != count) return false;
        values = new float[count];
        int i = 0;
        foreach (var x in v.EnumerateArray())
        {
            if (x.ValueKind != JsonValueKind.Number || !x.TryGetDouble(out double d) || double.IsNaN(d) || double.IsInfinity(d)) return false;
            values[i++] = (float)d;
        }
        return true;
    }

    private static string[] Strings(JsonElement e, string name)
    {
        if (!e.TryGetProperty(name, out var v) || v.ValueKind != JsonValueKind.Array) return Array.Empty<string>();
        var list = new List<string>();
        foreach (var x in v.EnumerateArray())
            if (x.ValueKind == JsonValueKind.String && !string.IsNullOrEmpty(x.GetString())) list.Add(x.GetString());
        return list.ToArray();
    }

    private static bool Contains(ICollection<string> set, string value)
    {
        if (set == null) return false;
        foreach (string s in set) if (string.Equals(s, value, StringComparison.Ordinal)) return true;
        return false;
    }

    private static bool PlainName(string name) =>
        name.Length <= 128 && name.IndexOfAny(new[] { '/', '\\', ':' }) < 0 && name != "." && name != ".." && name.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) < 0;

    private static bool IsHex(string s)
    {
        foreach (char ch in s)
            if (!(ch >= '0' && ch <= '9') && !(ch >= 'a' && ch <= 'f') && !(ch >= 'A' && ch <= 'F')) return false;
        return true;
    }

    private static bool Unsafe(string text) => text.IndexOf('<') >= 0 || text.IndexOf('>') >= 0;

    /// <summary>A value from the file, cut short for a log line.</summary>
    private static string Clip(string s) => s.Length <= 48 ? s : s.Substring(0, 48) + "...";
}
