using System;
using System.Collections.Generic;
using System.Globalization;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace LiarsBar8P.Maps;

/// <summary>
/// A map's own chairs where the players sit (design §1.14, maps:chairs; the evidence is in
/// tools/isil_out/ov/maps/maps-chairs.md).
///
/// <b>The game's chair.</b> Every seated character prefab (Deck, Chaos, Dice, Poker and Slots, the bots' too) carries
/// its chair as a direct child of its root, the object with <c>PlayerStats</c>: <c>Chair</c>, or <c>Chair (1)</c> on
/// some of them. It is one MeshRenderer (the shared 16,278-triangle mesh <c>Chair</c> on HDRP/Lit), a MeshFilter and a
/// non-convex MeshCollider, pivot 1.9 cm below the floor, set back behind the body by an amount each character and
/// mode has its own (z -0.03 to -0.465). Nothing in the game refers to it: no field, no name lookup, no animation
/// (the only Animator is on the rig beside it), so it only ever moves with the character's root, which the seat ring
/// places.
///
/// <b>The swap.</b> While a map with a <c>chair</c> entry is live, each character in the bar gets the map's chair
/// prefab as a child of its game chair, so it follows anything that moves that chair. It stands where the game's
/// chair stands, in the seat frame (x to the sitter's right, y up from the floor, z towards the table), and takes the
/// game chair's layer and, by default, its light and decal layers, so it is drawn and lit as the game's chair would
/// be. Then, and only then, the game chair's renderers are switched off. Its GameObject, its collider (the dice
/// mode's falling bottle lands on it) and everything else stay exactly as they were.
///
/// <b>Which chair.</b> A map may name variants of its chair: seat n shows model n modulo (1 + variants), the base prefab
/// being model 0 (<see cref="MapChairDef.ModelAt"/>). The number is <c>PlayerStats.Slot</c>, which the host gives out and
/// syncs, so it is the same chair on every screen whatever order the players arrived in. A copy can see a character
/// before its number has caught up, and a table that shrinks is renumbered as its players move up, so the number is read
/// again on every look and the chair changed with it. A variant that is missing or refused is shown as the base.
///
/// <b>Keeping up.</b> Four times a second it looks again: a player who joins, a bot who takes a seat or a character
/// the game spawns anew gets the chair; one who leaves takes theirs along (the whole character goes); a game chair
/// that something switched back on goes off again, and a chair of ours that vanished is put back.
///
/// <b>Putting back.</b> Exactly what was switched off goes back on, and every chair of ours is removed: when the map
/// unloads, when the match ends (the characters go with the scene), when Custom Maps goes off, and after any
/// failure. A failure here costs only the chairs: the game's chairs come back, one line is logged, and no map shows
/// its own chairs for the rest of the session. The map itself stays up.
/// </summary>
internal static class MapChairs
{
    /// <summary>What a chair of ours is called, under the game's chair.</summary>
    internal const string InstanceName = "LB8P_MapChair";

    /// <summary>
    /// The game chair's pivot sits this far below the floor (y -0.019 under the character's root on 54 of the 56
    /// seated prefabs of build 27567326; Bristle's Dice chair is at -0.061 and Toar's Slots chair at -0.013). The seat
    /// frame's floor is this far above the pivot, so a chair modelled with its feet at y 0 sits under each character
    /// exactly as high as the game's own chair does.
    /// </summary>
    internal const float FloorAbovePivot = 0.019f;

    // A safety net for a damaged or hand-made bundle. The map tools' validator is tighter on the shape (footprint
    // 0.64 x 0.74 m, seat top 0.47-0.51 m, at most 1.35 m tall); a map's budgets may go up to these same three counts.
    private const int MaxTriangles = 12000;
    private const int MaxRenderers = 8;
    private const int MaxMaterials = 4;
    private static readonly Vector3 EnvelopeMin = new(-0.40f, -0.10f, -0.60f);
    private static readonly Vector3 EnvelopeMax = new(0.40f, 1.60f, 0.45f);

    /// <summary>The only components a chair may have: meshes, and LOD groups to switch them.</summary>
    private static readonly HashSet<string> Allowed = new(StringComparer.Ordinal)
    {
        "UnityEngine.Transform", "UnityEngine.MeshFilter", "UnityEngine.MeshRenderer", "UnityEngine.LODGroup",
    };

    private static readonly string[] GameShaders = { "HDRP/Lit", "HDRP/Unlit" };

    /// <summary>One chair prefab that passed its checks, with its figures for the log.</summary>
    private sealed class Model
    {
        internal string Name;
        internal GameObject Prefab;
        internal int Tris, Renderers, Materials;
        internal Vector3 Min, Max;
        internal string Figures() => string.Format(CultureInfo.InvariantCulture,
            "{0} triangles, {1} renderer(s), {2} material(s), seat-frame box {3} to {4}", Tris, Renderers, Materials, MapPlan.V(Min), MapPlan.V(Max));
    }

    /// <summary>One character whose chair is the map's.</summary>
    private sealed class Seat
    {
        internal int Id;
        internal Transform Root;
        internal PlayerStats Player;
        internal Transform GameChair;
        /// <summary>The game's renderers on its chair, each with whether it was on before the swap.</summary>
        internal readonly List<(Renderer Part, bool Was)> Hidden = new();
        internal GameObject Ours;
        /// <summary>The model <see cref="Ours"/> is a copy of.</summary>
        internal Model Shown;
        internal string Who;
        internal int Number;
        internal bool SaidBackOn;
    }

    private static readonly Dictionary<int, Seat> _seats = new();
    /// <summary>Characters seen without a chair to swap: why, and when they are looked at again (each logged once).</summary>
    private static readonly Dictionary<int, (string Why, float Again)> _skipped = new();

    /// <summary>A character without a chair is looked at again after this long (its chair may come on later).</summary>
    private const float SkipSeconds = 5f;

    private static MapChairDef _def;
    /// <summary>What each model number shows: the base at 0, then the variants, the base again where one cannot be used.
    /// Null: this map shows the game's chairs.</summary>
    private static Model[] _models;
    private static string _mapId;
    private static Scene _bar;
    private static bool _live;
    private static bool _paused;
    private static string _none;      // why this map shows the game's chairs (no entry, prefab missing, refused)
    private static string _broken;   // a failure: no map chairs for the rest of the session
    private static int _backOn, _remade, _changed;
    private static (List<PlayerStats> Who, float At) _seen;   // the characters the last pass found, and that frame's time

    /// <summary>How many seats show the map's chair now (the loader's state line).</summary>
    internal static int Count => _seats.Count;

    // ---------------------------------------------------------------- the loader's calls

    /// <summary>
    /// Before the map's scene loads (its materials are already on the game's shaders): find the chair prefab and its
    /// variants in the map's bundles and check them. Says what it found. Never throws.
    /// </summary>
    internal static string Prepare(IEnumerable<AssetBundle> bundles, string mapId, MapChairDef def)
    {
        // A previous map's chairs are always put back when it goes; should any still stand, they go back first.
        if (_seats.Count > 0) { try { PutBack(); } catch { } }
        Clear();
        _mapId = mapId;
        _def = def;
        if (def == null) { _none = "the map names no chair"; return "chairs: the game's (the map names none)"; }
        if (_broken != null) { _none = $"map chairs are off this session ({_broken})"; return $"chairs: the game's ({_none})"; }
        try
        {
            var prefabs = FindPrefabs(bundles, def);
            if (!prefabs.TryGetValue(def.Prefab, out var prefab))
            {
                _none = $"its chair prefab {def.Prefab} is not in its bundles";
                return $"chairs: the game's ({_none})";
            }
            string refused = CheckPrefab(prefab, def, out var first);
            if (refused != null)
            {
                _none = $"its chair {def.Prefab} is refused: {refused}";
                return $"chairs: the game's ({_none})";
            }
            _models = Variants(def, first, prefabs);
            return $"chairs: {def.Prefab} ready ({first.Figures()})" +
                   (_models.Length > 1 ? $"; by seat number, over and over: {ModelNames()}" : "");
        }
        catch (Exception e)
        {
            Fail(e, "finding the chair prefab");
            return $"chairs: the game's ({_none})";
        }
    }

    /// <summary>
    /// The base and its variants, by model number, each through the base's own checks. One that is missing, refused or
    /// cannot be read leaves the base in its place; one line in the log names them all.
    /// </summary>
    private static Model[] Variants(MapChairDef def, Model first, Dictionary<string, GameObject> prefabs)
    {
        var models = new Model[def.Models];
        models[0] = first;
        var done = new Dictionary<string, Model>(StringComparer.OrdinalIgnoreCase) { [def.Prefab] = first };
        var faults = new List<string>();
        if (def.VariantsWhy != null) faults.Add(def.VariantsWhy);
        for (int i = 1; i < models.Length; i++)
        {
            models[i] = first;
            string name = def.ModelName(i);
            if (name == null) continue;   // not a usable name: VariantsWhy has it
            if (done.TryGetValue(name, out var again)) { models[i] = again; continue; }
            string why;
            Model model = null;
            try { why = prefabs.TryGetValue(name, out var prefab) ? CheckPrefab(prefab, def, out model) : "not in the map's bundles"; }
            catch (Exception e) { why = $"unreadable ({e.GetType().Name}: {e.Message})"; }
            if (why != null) { faults.Add($"{name}: {why}"); model = first; }
            done[name] = models[i] = model;
        }
        if (faults.Count > 0) Plugin.Log.LogWarning($"{MapApi.Tag} chairs: variants of {def.Prefab} that cannot be used, so it stands in for them: {string.Join("; ", faults)}");
        return models;
    }

    private static string ModelNames() => string.Join(", ", Array.ConvertAll(_models, m => m.Name));

    private static Model ModelFor(int seat) => _models[_def.ModelAt(seat)];

    /// <summary>At the swap: the map is up over this bar. Swaps every chair already there. Says what it did. Never throws.</summary>
    internal static string Start(Scene bar)
    {
        _bar = bar;
        if (_models == null) return $"chairs: the game's{(_none != null ? $" ({_none})" : "")}";
        _live = true;
        try
        {
            int now = Apply(out string said);
            return $"chairs: {(_models.Length > 1 ? $"{_def.Prefab} and its variants" : _def.Prefab)} at {now} seat(s) so far, the rest as they sit down{(said != null ? $" ({said})" : "")}";
        }
        catch (Exception e)
        {
            Fail(e, "the first swap");
            return $"chairs: the game's ({_broken})";
        }
    }

    /// <summary>Four times a second while the map is live: joins, leaves, bots, anything switched back on. Never throws.</summary>
    internal static void Tick()
    {
        if (!_live || _paused || _broken != null || _models == null) return;
        try
        {
            Apply(out string said);
            if (said != null) MapApi.Log($"chairs: {said}");
        }
        catch (Exception e) { Fail(e, "keeping the chairs up"); }
    }

    /// <summary>The map is going and the bar stays: every game chair back exactly, every chair of ours removed. Says how it went.</summary>
    internal static string Restore()
    {
        string said = PutBack();
        Clear();
        return said;
    }

    /// <summary>The bar's scene went (the match ended): the characters went with it. Whatever survived is put back all the same.</summary>
    internal static void Forget()
    {
        try { PutBack(); } catch { }
        Clear();
    }

    // ---------------------------------------------------------------- the driver's lines

    /// <summary><c>map chairs off</c> / <c>on</c> (test harness only): the game's chairs back for this map, or the map's again.</summary>
    internal static string Pause(bool off)
    {
        try
        {
            if (off)
            {
                _paused = true;
                return $"the game's chairs are back ({PutBack()}); 'map chairs on' puts the map's back";
            }
            _paused = false;
            if (!_live || _models == null) return $"nothing to put back: {(_none ?? _broken ?? "no map is live")}";
            int n = Apply(out _);
            return $"the map's chairs are back at {n} seat(s)";
        }
        catch (Exception e)
        {
            Fail(e, off ? "putting the game's chairs back for a test" : "putting the map's chairs back for a test");
            return $"failed: {_broken}";
        }
    }

    /// <summary>The driver's <c>map chairs</c> lines: the state, then one line per character in the bar.</summary>
    internal static List<string> Lines()
    {
        var lines = new List<string>();
        string state = _broken != null ? $"OFF for the session ({_broken})"
            : !_live ? $"not live{(_none != null ? $" ({_none})" : _def != null ? $" (map {_mapId} with chair {_def.Prefab} is not up)" : "")}"
            : _paused ? "paused by a test (the game's chairs show)"
            : "on";
        lines.Add($"state {state}; map {_mapId ?? "none"}, chair {(_def != null ? _def.Describe() : "none")}");
        if (_models != null)
        {
            foreach (var m in new HashSet<Model>(_models)) lines.Add($"prefab {m.Name}: {m.Figures()}");
            if (_models.Length > 1) lines.Add($"by seat number, over and over: {ModelNames()}");
        }
        lines.Add($"{_seats.Count} seat(s) swapped, {_skipped.Count} character(s) skipped, game chairs switched back on and hidden again {_backOn}, chairs of ours re-made {_remade}, changed with their seat's number {_changed}");

        // The bar the map is over; with none live, the scene in front (so the game's chairs can be read in any bar).
        var scene = _bar.IsValid() && _bar.isLoaded ? _bar : SceneManager.GetActiveScene();
        var seen = new HashSet<int>();
        foreach (var p in Characters(scene))
        {
            var root = p.transform;
            int id = root.GetInstanceID();
            seen.Add(id);
            if (_seats.TryGetValue(id, out var s)) lines.Add(SeatLine(s));
            else if (_skipped.TryGetValue(id, out var skip)) lines.Add($"seat {SlotOf(p)} {root.name}: skipped: {skip.Why}");
            else
            {
                var chair = GameChairOf(root, out string note);
                lines.Add($"seat {SlotOf(p)} {root.name}: not swapped (game chair {(chair != null ? ChairLine(chair) : $"none: {note}")})");
            }
        }
        foreach (var s in _seats.Values)
            if (!seen.Contains(s.Id)) lines.Add($"{SeatLine(s)} (its character is no longer in the bar's list)");
        return lines;
    }

    private static string SeatLine(Seat s)
    {
        try
        {
            if (s.Root == null) return $"seat {s.Number} {s.Who}: its character is gone";
            int off = 0, on = 0;
            foreach (var (r, _) in s.Hidden) { if (r == null) continue; if (r.enabled) on++; else off++; }
            string ours = "MISSING";
            if (s.Ours != null)
            {
                var t = s.Ours.transform;
                var seatFrame = s.Root.InverseTransformPoint(t.position);
                int rs = 0;
                uint mask = 0;
                foreach (var r in s.Ours.GetComponentsInChildren<Renderer>(true)) { rs++; mask = r.renderingLayerMask; }
                ours = $"{t.name} {(s.Ours.activeInHierarchy ? "showing" : "inactive")} at seat frame {MapPlan.V(seatFrame)} " +
                       $"(world {MapPlan.V(t.position)}, yaw {MapPlan.F(t.eulerAngles.y, "F1")}), {rs} renderer(s), layer {s.Ours.layer}, " +
                       $"light and decal layers {mask}, child of {MapScenes.PathOf(t.parent)}, model {s.Shown.Name}";
            }
            return $"seat {s.Number} {s.Who}: game chair {ChairLine(s.GameChair)}; its renderers off {off}, on {on}; ours {ours}";
        }
        catch (Exception e) { return $"seat {s.Number} {s.Who}: unreadable ({e.GetType().Name})"; }
    }

    private static string ChairLine(Transform chair)
    {
        if (chair == null) return "gone";
        var mf = chair.GetComponent<MeshFilter>();
        var mesh = mf != null ? mf.sharedMesh : null;
        var col = chair.GetComponent<Collider>();
        return $"{chair.name} at {MapPlan.V(chair.localPosition)} under the root, active {chair.gameObject.activeSelf}, " +
               $"mesh {(mesh != null ? $"{mesh.name} ({Triangles(mesh)} triangles)" : "none")}, collider {(col != null ? col.enabled ? "on" : "off" : "none")}";
    }

    // ---------------------------------------------------------------- the work

    /// <summary>
    /// One pass: forget the characters that went, keep the game chairs hidden and ours in place, and swap every
    /// character that has not had its chair yet. Returns how many seats show the map's chair; <paramref name="said"/>
    /// is a log line when anything changed, else null.
    /// </summary>
    private static int Apply(out string said)
    {
        said = null;
        if (!_live || _paused || _models == null) return _seats.Count;
        if (!_bar.IsValid() || !_bar.isLoaded) return _seats.Count;

        var changes = new List<string>();

        // Characters that went: a player who left, a seat a bot took over, the match's end. Their chairs, ours
        // included, went with them; a game chair that somehow outlived its character is put back.
        var gone = new List<int>();
        foreach (var kv in _seats)
        {
            var s = kv.Value;
            if (s.Root != null && s.GameChair != null) continue;
            gone.Add(kv.Key);
            int put = 0, lost = 0, removed = 0;
            PutBack(s, ref put, ref lost, ref removed);
            changes.Add($"seat {s.Number} {s.Who} left the table");
        }
        foreach (int id in gone) _seats.Remove(id);

        // Still seated: the game chair stays off, ours stays there.
        foreach (var s in _seats.Values)
        {
            foreach (var (r, _) in s.Hidden)
            {
                if (r == null || !r.enabled) continue;
                r.enabled = false;
                _backOn++;
                if (!s.SaidBackOn) { s.SaidBackOn = true; changes.Add($"seat {s.Number} {s.Who}: something switched the game chair back on; hidden again"); }
            }
            // The seat's number caught up, or the table was renumbered: the chair goes by the number.
            int number = s.Player != null ? SlotOf(s.Player) : -1;
            if (number >= 0 && number != s.Number)
            {
                int before = s.Number;
                s.Number = number;
                var want = ModelFor(number);
                if (want != s.Shown && s.Ours != null)
                {
                    var old = s.Ours;
                    s.Ours = Make(s.Root, s.GameChair, want);   // first: if it throws, the old one is still on record
                    old.SetActive(false);
                    Object.Destroy(old);
                    _changed++;
                    changes.Add($"seat {before} {s.Who} is seat {number} now: {want.Name} in place of {s.Shown.Name}");
                }
                s.Shown = want;
            }
            if (s.Ours == null)
            {
                // Removed by something else: rebuild it in place (the record keeps what was hidden).
                s.Ours = Make(s.Root, s.GameChair, s.Shown);
                _remade++;
                changes.Add($"seat {s.Number} {s.Who}: the map's chair was gone; made again");
            }
        }

        // New characters: every player and bot at this table, on this copy.
        float now = Time.unscaledTime;
        _seen = (Characters(_bar), now);
        foreach (var p in _seen.Who)
        {
            var root = p.transform;
            int id = root.GetInstanceID();
            if (_seats.ContainsKey(id)) continue;
            bool seenBefore = _skipped.TryGetValue(id, out var skip);
            if (seenBefore && now < skip.Again) continue;
            var chair = GameChairOf(root, out string note);
            if (chair == null)
            {
                _skipped[id] = (note, now + SkipSeconds);
                if (!seenBefore) changes.Add($"seat {SlotOf(p)} {root.name}: keeps the game's look ({note})");
                continue;
            }
            _skipped.Remove(id);
            var s = Swap(p, root, chair);
            _seats[id] = s;
            changes.Add($"seat {s.Number} {s.Who}: {s.Hidden.Count} game chair renderer(s) off, {s.Shown.Name} in their place");
        }
        if (_skipped.Count > 32) _skipped.Clear();   // a long match of comings and goings: forget the old ones

        if (changes.Count > 0) said = $"{string.Join("; ", changes)} ({_seats.Count} seat(s) with the map's chair)";
        return _seats.Count;
    }

    /// <summary>The map's chair under one character's game chair, then the game chair's renderers off.</summary>
    private static Seat Swap(PlayerStats p, Transform root, Transform chair)
    {
        var s = new Seat { Id = root.GetInstanceID(), Root = root, Player = p, GameChair = chair, Who = root.name, Number = SlotOf(p) };
        s.Shown = ModelFor(s.Number);
        // The game's renderers first, before anything of ours is under the chair.
        foreach (var r in chair.GetComponentsInChildren<Renderer>(true))
            if (r != null && !IsOurs(r.transform)) s.Hidden.Add((r, r.enabled));
        s.Ours = Make(root, chair, s.Shown);
        // Last: if anything above threw, the game's chair is still showing.
        foreach (var (r, _) in s.Hidden) r.enabled = false;
        return s;
    }

    /// <summary>
    /// One chair of ours: placed in the character's frame where the game's chair stands, then made a child of the
    /// game chair (keeping that pose), so it follows whatever moves the game's chair. Drawn and lit like it.
    /// </summary>
    private static GameObject Make(Transform root, Transform chair, Model model)
    {
        GameObject go = null;
        try
        {
            go = Object.Instantiate(model.Prefab, root, false);
            go.name = InstanceName;
            if (!go.activeSelf) go.SetActive(true);   // a prefab saved switched off would otherwise never show
            var t = go.transform;
            // The game chair is a child of the root, so its local position is in the root's (the seat's) frame.
            var at = chair.localPosition;
            t.localPosition = new Vector3(at.x + _def.OffsetX, at.y + FloorAbovePivot + _def.OffsetY, at.z + _def.OffsetZ);
            t.localRotation = Quaternion.Euler(_def.RotX, _def.RotY, _def.RotZ);
            t.localScale = new Vector3(_def.ScaleX, _def.ScaleY, _def.ScaleZ);
            t.SetParent(chair, true);

            int layer = chair.gameObject.layer;
            foreach (var x in go.GetComponentsInChildren<Transform>(true)) x.gameObject.layer = layer;
            if (_def.Layers == MapChairDef.LayersPlayers)
            {
                var theirs = chair.GetComponent<Renderer>();
                if (theirs != null)
                {
                    uint mask = theirs.renderingLayerMask;
                    foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.renderingLayerMask = mask;
                }
            }
            return go;
        }
        catch
        {
            // Half made: never leave it standing beside the game's chair (no record holds it yet).
            try { if (go != null) { go.SetActive(false); Object.Destroy(go); } } catch { }
            throw;
        }
    }

    /// <summary>Every character with a PlayerStats in the bar's scene, players and bots, host and client alike.</summary>
    internal static List<PlayerStats> Characters(Scene scene)
    {
        var list = new List<PlayerStats>();
        if (!scene.IsValid() || !scene.isLoaded) return list;
        int bar = scene.handle;
        foreach (var p in Object.FindObjectsOfType<PlayerStats>())
        {
            if (p == null) continue;
            var go = p.gameObject;
            if (go == null || go.scene.handle != bar) continue;
            list.Add(p);
        }
        return list;
    }

    /// <summary>
    /// The same for the bar the map is over, without searching all the game's objects a second time in the frame in which
    /// the pass over the chairs just has (the name tags' look comes right after it).
    /// </summary>
    internal static List<PlayerStats> CharactersNow(Scene bar) =>
        _seen.Who != null && _seen.At == Time.unscaledTime && bar.handle == _bar.handle ? _seen.Who : Characters(bar);

    /// <summary>
    /// The character's own chair: an active direct child of its root named <c>Chair</c> or <c>Chair (n)</c> with a
    /// MeshRenderer. Null and why when there is none (a prefab without one, or a game update that renamed it).
    /// </summary>
    private static Transform GameChairOf(Transform root, out string why)
    {
        why = null;
        for (int i = 0; i < root.childCount; i++)
        {
            var c = root.GetChild(i);
            if (c == null || !IsChairName(c.name) || c.GetComponent<MeshRenderer>() == null) continue;
            if (!c.gameObject.activeSelf) continue;   // the Arena prefabs keep an inactive one; nothing to replace
            return c;                                 // one per prefab in every build read so far
        }
        why = "no active Chair with a MeshRenderer directly under the character";
        return null;
    }

    internal static bool IsChairName(string n) =>
        n == "Chair" || (n.StartsWith("Chair (", StringComparison.Ordinal) && n.EndsWith(")", StringComparison.Ordinal));

    private static bool IsOurs(Transform t)
    {
        for (var p = t; p != null; p = p.parent) if (p.name == InstanceName) return true;
        return false;
    }

    private static int SlotOf(PlayerStats p)
    {
        try { return p.Slot; } catch { return -1; }
    }

    // ---------------------------------------------------------------- the prefab

    /// <summary>The definition's chairs that are in the map's bundles, the base and the variants, by name in any case.</summary>
    private static Dictionary<string, GameObject> FindPrefabs(IEnumerable<AssetBundle> bundles, MapChairDef def)
    {
        var wanted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < def.Models; i++) if (def.ModelName(i) != null) wanted.Add(def.ModelName(i));
        var found = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
        foreach (var ab in bundles)
        {
            if (ab == null || ab.isStreamedSceneAssetBundle) continue;
            var all = ab.LoadAllAssets(Il2CppType.Of<GameObject>());
            if (all == null) continue;
            foreach (var o in all)
            {
                var go = o != null ? o.TryCast<GameObject>() : null;
                if (go != null && wanted.Contains(go.name)) found.TryAdd(go.name, go);
            }
            if (found.Count == wanted.Count) break;
        }
        return found;
    }

    /// <summary>
    /// The prefab against what a chair may be: meshes only, on the game's own shaders, within a few thousand
    /// triangles and the seat's box. Null when it passes, else why not. The base and every variant go through this.
    /// </summary>
    private static string CheckPrefab(GameObject prefab, MapChairDef def, out Model model)
    {
        model = null;
        var root = prefab.transform;
        foreach (var c in prefab.GetComponentsInChildren<Component>(true))
        {
            if (c == null) return "a missing script";
            string type = c.GetIl2CppType().FullName;
            if (!Allowed.Contains(type))
                return $"it has a {type} at {Relative(root, c.transform)}: a chair is meshes only (no colliders, lights, sound, animation, particles or scripts)";
        }

        int renderers = 0;
        var materials = new HashSet<int>();
        foreach (var r in prefab.GetComponentsInChildren<Renderer>(true))
        {
            renderers++;
            foreach (var m in r.sharedMaterials)
            {
                if (m == null) return $"an empty material slot on {Relative(root, r.transform)}";
                var sh = m.shader;
                string sn = sh != null ? sh.name : "none";
                if (Array.IndexOf(GameShaders, sn) < 0 || !sh.isSupported)
                    return $"its material {m.name} is on {sn}{(sh != null && !sh.isSupported ? " (unsupported)" : "")}, not the game's HDRP/Lit or HDRP/Unlit";
                materials.Add(m.GetInstanceID());
            }
        }
        if (renderers == 0) return "it has no renderer";
        if (renderers > MaxRenderers) return $"{renderers} renderers (at most {MaxRenderers})";
        if (materials.Count > MaxMaterials) return $"{materials.Count} materials (at most {MaxMaterials})";

        // Triangles and the box, in the seat frame after the definition's fine-tune.
        long tris = 0;
        var min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        var max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
        var turn = Quaternion.Euler(def.RotX, def.RotY, def.RotZ);
        var scale = new Vector3(def.ScaleX, def.ScaleY, def.ScaleZ);
        var shift = new Vector3(def.OffsetX, def.OffsetY, def.OffsetZ);
        bool any = false;
        foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>(true))
        {
            var mesh = mf.sharedMesh;
            if (mesh == null) continue;
            tris += Triangles(mesh);
            var b = mesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var inPrefab = root.InverseTransformPoint(mf.transform.TransformPoint(corner));
                var inSeat = shift + turn * Vector3.Scale(scale, inPrefab);
                min = Vector3.Min(min, inSeat);
                max = Vector3.Max(max, inSeat);
                any = true;
            }
        }
        if (!any) return "it has no mesh";
        if (tris > MaxTriangles) return $"{tris} triangles (at most {MaxTriangles}, LODs included)";
        if (min.x < EnvelopeMin.x || min.y < EnvelopeMin.y || min.z < EnvelopeMin.z || max.x > EnvelopeMax.x || max.y > EnvelopeMax.y || max.z > EnvelopeMax.z)
            return $"it reaches {MapPlan.V(min)} to {MapPlan.V(max)} in the seat frame, outside {MapPlan.V(EnvelopeMin)} to {MapPlan.V(EnvelopeMax)}";
        model = new Model { Name = prefab.name, Prefab = prefab, Tris = (int)tris, Renderers = renderers, Materials = materials.Count, Min = min, Max = max };
        return null;
    }

    private static long Triangles(Mesh mesh)
    {
        long n = 0;
        try { for (int i = 0; i < mesh.subMeshCount; i++) n += mesh.GetIndexCount(i) / 3; }
        catch { }
        return n;
    }

    private static string Relative(Transform root, Transform t)
    {
        if (t == null || t == root) return root != null ? root.name : "?";
        var parts = new List<string>();
        for (var p = t; p != null && p != root; p = p.parent) parts.Add(p.name);
        parts.Reverse();
        return string.Join("/", parts);
    }

    // ---------------------------------------------------------------- putting back

    /// <summary>Every seat: ours removed, the game's renderers back as they were. Says how it went. Never throws.</summary>
    private static string PutBack()
    {
        int seats = _seats.Count, put = 0, lost = 0, removed = 0;
        foreach (var s in _seats.Values) PutBack(s, ref put, ref lost, ref removed);
        _seats.Clear();
        _skipped.Clear();
        if (seats == 0) return "no chair was swapped";
        return $"{seats} seat(s): {put} game chair renderer(s) back as they were{(lost > 0 ? $", {lost} gone with their character" : "")}, {removed} chair(s) of ours removed";
    }

    private static void PutBack(Seat s, ref int put, ref int lost, ref int removed)
    {
        try
        {
            if (s.Ours != null)
            {
                // Off now, gone at the end of the frame: the game's chair never shows through ours, nor ours over it.
                s.Ours.SetActive(false);
                Object.Destroy(s.Ours);
                removed++;
            }
        }
        catch { }
        s.Ours = null;
        foreach (var (r, was) in s.Hidden)
        {
            try
            {
                if (r == null) { lost++; continue; }
                r.enabled = was;
                put++;
            }
            catch { lost++; }
        }
    }

    private static void Clear()
    {
        _seats.Clear();
        _skipped.Clear();
        _models = null;
        _def = null;
        _mapId = null;
        _bar = default;
        _seen = default;
        _live = false;
        _paused = false;
        _none = null;
        _backOn = _remade = _changed = 0;
    }

    /// <summary>
    /// Something threw: the game's chairs back, one line, and no map chairs for the rest of the session (as a
    /// FeatureHealth withdrawal does for a whole feature). The map itself stays up.
    /// </summary>
    private static void Fail(Exception e, string where)
    {
        string why = $"{where} failed: {e.GetType().Name}: {e.Message}";
        string back;
        try { back = PutBack(); }
        catch (Exception inner) { back = $"putting them back failed too ({inner.GetType().Name})"; }
        _broken = why;
        _live = false;
        _models = null;
        _none = $"map chairs are off this session ({why})";
        Plugin.Log.LogWarning($"{MapApi.Tag} chairs: {why}; the game's chairs are back ({back}); no map shows its own chairs for the rest of the session, the map stays");
    }
}
