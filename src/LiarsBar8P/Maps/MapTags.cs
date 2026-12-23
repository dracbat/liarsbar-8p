using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace LiarsBar8P.Maps;

/// <summary>
/// The soft dark shade behind the game's name tags while a map is up, so that they read in front of anything.
///
/// <b>The game's tag.</b> Every character carries it over the head, under one object (<c>Top</c>, the parent of
/// <c>PlayerStats.NameText</c>): the rank's badge and the name, the counter with the revolver's cylinder beside it, the
/// sign for whose turn it is. Which of them there are goes by the mode and the character. The lines are TextMesh Pro's
/// 3D kind, the signs are sprites, and all are drawn at one brightness that suits the game's dark bars. In front of a
/// map's window, sun or lantern they vanish.
///
/// <b>The shade</b> is one soft black shape behind each line and each sign, a sorting step behind the tag, and each
/// reaches to the name's, so that the tag stands on one dark cloud. A dark wall swallows it. Where the letters are it is
/// black in full, and has to be: it is mixed with what is behind it before the picture's bloom and tone curve, where a
/// sun is forty times as bright as a letter, so a tenth of it would still outshine the name. The letters and signs
/// themselves stay the game's own, so no language, font, colour, length or mode makes a difference.
///
/// <b>Following.</b> The shade hangs on the tag, so it moves, goes off and comes on with it. Four times a second its size
/// catches up with the text, and once a second new players are looked for.
///
/// <b>What it changes of the game's</b> is one number, noted and put back: the sorting order of the few tags that have a
/// lower one than all the others, and of the table's own words in the air ("Deck Contains", "LIAR!"), which float
/// nearer than the tags and would lie under their shade. Nobody else sees any of this. A failure costs only the shade:
/// all of it goes, one line is logged, no map has it for the rest of the session, and the map stays.
/// </summary>
internal static class MapTags
{
    /// <summary>What every object of ours is called.</summary>
    internal const string ShadeName = "LB8P_TagShade";

    /// <summary>
    /// The sorting order the game gives its tags, above a room's glass, glows and smoke (0). Two characters have theirs
    /// at 0 in the dice modes: lifted to this while a map is up, or a glow behind them would be painted over the shade.
    /// </summary>
    private const int Front = 3;

    // The look, chosen on pictures of the real rooms with the game's bloom and tone curve worked in
    // (tools/isil_out/ov/maps/v402/prep/nametag). Lengths go by the size of the letters.

    /// <summary>How far every shade fades out beyond its full black, and how round the corners of that are: by the name's letters.</summary>
    private const float Fade = 1.6f, Round = 0.3f;

    /// <summary>How much of a line's height is black in full (its capitals and a little more), and how much of a sign.</summary>
    private const float Tall = 0.75f, Wide = 0.6f;

    /// <summary>The counter's letters are four fifths of the name's, and thin: its shade is made as large as the name's.</summary>
    private const float Counter = 1.25f;

    /// <summary>
    /// How far into the line the full black begins: behind the middle of the badge, behind the edge of the cylinder. Both
    /// are opaque, so the soft end lies behind them, and no dark patch stands out on the left.
    /// </summary>
    private const float Badge = 0.9f, Cylinder = 0.3f;

    /// <summary>
    /// How far from the name's full black another part's may be and still reach to it, by the name's letters. The signs
    /// stand up to two of them over it; one that is moved away for good is no part of the cloud.
    /// </summary>
    private const float Gap = 3f;

    /// <summary>
    /// The longest and the highest line that gets a shade, by its own letters. The longest names have about twenty, two
    /// lines of the tallest letters three. A name can hold codes for letters of any size: those read well as they are,
    /// and their shade would be a black wall across the table.
    /// </summary>
    private const float Longest = 30f, Highest = 4f;

    /// <summary>One character's tag.</summary>
    private sealed class Tag
    {
        internal int Id;
        internal Transform Top;
        /// <summary>The name first.</summary>
        internal readonly List<Part> Parts = new();
        /// <summary>What had a lower sorting order than the other tags have, and which.</summary>
        internal readonly List<(Renderer Of, int Order)> Lifted = new();
    }

    /// <summary>A line or a sign of the tag, and the shade behind it.</summary>
    private sealed class Part
    {
        internal Renderer Theirs;
        internal Transform At;          // its place
        internal TMP_Text Text;         // null: a sign
        internal bool IsName;
        internal SpriteRenderer Icon;   // the sign, or what stands beside the line (null: nothing)
        internal GameObject Ours;
        internal Mesh Shape;
        internal Vector4 Black;         // where the shape is black in full: left, bottom, right, top
    }

    private static readonly List<Tag> _tags = new();
    private static readonly List<(Renderer Of, int Order)> _words = new();   // the table's own words in the air, and their orders

    /// <summary>Seconds between two looks for characters that have no shade yet (the known ones are followed on every tick).</summary>
    private const float LookEvery = 1f;

    private static Scene _bar;
    private static Material _plain;   // Unity's own sprite material, which the game's signs are drawn with
    private static bool _live;
    private static bool _paused;
    private static float _nextLook;
    private static string _broken;   // a failure: no shade for the rest of the session

    /// <summary>How many tags have the shade now (the loader's state line).</summary>
    internal static int Count => _tags.Count;

    // ---------------------------------------------------------------- the loader's calls

    /// <summary>At the swap: the map is up over this bar. Shades every tag already there. Says what it did. Never throws.</summary>
    internal static string Start(Scene bar)
    {
        Stop();   // a previous map's shade is always gone by now; should any be left, it goes first
        if (_broken != null) return $"name tags: the game's (the shade is off this session: {_broken})";
        _bar = bar;
        _live = true;
        try { Begin(); }
        catch (Exception e)
        {
            Fail(e, "the first look");
            return $"name tags: the game's ({_broken})";
        }
        return $"name tags: a soft shade behind {_tags.Count} so far, the rest as they come; {_words.Count} of the table's own words and signs stay in front of it";
    }

    /// <summary>Four times a second while the map is live. Never throws.</summary>
    internal static void Tick()
    {
        if (!_live || _paused) return;
        int before = _tags.Count;
        try { Follow(); }
        catch (Exception e) { Fail(e, "keeping up with the tags"); return; }
        if (_tags.Count != before) MapApi.Log($"name tags: the shade is behind {_tags.Count} now");
    }

    /// <summary>
    /// The map is going, or the bar's scene went and the tags with it: whatever is left of the tags is as the game had
    /// it, and everything of ours goes. Says how many had the shade. Never throws.
    /// </summary>
    internal static int Stop()
    {
        int tags = _tags.Count;
        End();
        _bar = default;
        _plain = null;
        _live = false;
        _paused = false;
        _nextLook = 0f;
        return tags;
    }

    // ---------------------------------------------------------------- the work

    /// <summary>The table's words in front of all, then the first pass over the tags.</summary>
    private static void Begin()
    {
        foreach (var r in Words(_bar)) Lift(r, _words);
        _nextLook = 0f;
        Follow();
    }

    /// <summary>The game's own again, all of it. Never throws.</summary>
    private static void End()
    {
        foreach (var tag in _tags) PutBack(tag);
        _tags.Clear();
        Lower(_words);
    }

    /// <summary>
    /// The table's own words and signs in the air, whatever the mode, shown or not. Not the names at the seats and not
    /// the table: those lie flat, far below the tags.
    /// </summary>
    private static List<Renderer> Words(Scene bar)
    {
        var words = new List<Renderer>();
        var b = BaseBars.Find(bar.name);
        var settings = b != null ? MapScenes.Root(bar, b.SettingsRoot) : null;
        for (int i = 0; settings != null && i < settings.transform.childCount; i++)
        {
            var part = settings.transform.GetChild(i);
            if (part.name == "SpawnPoints" || part.name == b.TablePath) continue;
            foreach (var r in part.GetComponentsInChildren<Renderer>(true))
                if (r.TryCast<SpriteRenderer>() != null || r.GetComponent<TMP_Text>() != null || r.GetComponent<TMP_SubMesh>() != null) words.Add(r);
        }
        return words;
    }

    /// <summary>In front, and what it was is noted. What the game has further in front already stays there.</summary>
    private static void Lift(Renderer r, List<(Renderer Of, int Order)> noted)
    {
        if (r.sortingOrder >= Front) return;
        noted.Add((r, r.sortingOrder));
        r.sortingOrder = Front;
    }

    /// <summary>Everything noted as the game had it. Never throws: what went with its scene is passed over.</summary>
    private static void Lower(List<(Renderer Of, int Order)> noted)
    {
        for (int i = noted.Count - 1; i >= 0; i--)   // backwards: what hangs on a line before the line itself
        {
            var (of, order) = noted[i];
            try
            {
                if (of == null) continue;
                // With the letters of further fonts, which a line may have been given since: they took over its order.
                foreach (var r in of.GetComponentsInChildren<Renderer>(true))
                    if (r.sortingOrder == Front && (r.GetInstanceID() == of.GetInstanceID() || r.GetComponent<TMP_SubMesh>() != null)) r.sortingOrder = order;
            }
            catch { }
        }
        noted.Clear();
    }

    /// <summary>One pass: drops the tags whose character went, follows the others, and now and then looks for new ones.</summary>
    private static void Follow()
    {
        if (!_bar.IsValid() || !_bar.isLoaded) return;
        for (int i = _tags.Count - 1; i >= 0; i--)
        {
            var tag = _tags[i];
            if (tag.Top == null) { PutBack(tag); _tags.RemoveAt(i); }
            else if (tag.Top.gameObject.activeInHierarchy) Follow(tag);
        }

        float now = Time.unscaledTime;
        if (now < _nextLook) return;
        _nextLook = now + LookEvery;
        foreach (var p in MapChairs.CharactersNow(_bar))
        {
            if (p == null) continue;
            var name = p.NameText;
            var top = name != null ? name.transform.parent : null;
            // The game keeps a player's own tag off, and takes the winner's away: nothing to do until one shows.
            if (top == null || !top.gameObject.activeInHierarchy) continue;
            int id = p.GetInstanceID();
            if (!_tags.Exists(t => t.Id == id)) Follow(Read(id, top, name));
        }
    }

    /// <summary>A new tag: its lines and signs, whatever they are in this mode, all of them in front.</summary>
    private static Tag Read(int id, Transform top, TMP_Text name)
    {
        var tag = new Tag { Id = id, Top = top };
        _tags.Add(tag);   // before anything is changed, so a failure half way is put back too
        foreach (var r in top.GetComponentsInChildren<Renderer>(true))
        {
            Lift(r, tag.Lifted);
            var text = r.GetComponent<TMP_Text>();
            var icon = text == null ? r.TryCast<SpriteRenderer>() : null;
            if (text != null)
            {
                bool first = text == name;
                tag.Parts.Insert(first ? 0 : tag.Parts.Count, new Part { Theirs = r, At = r.transform, Text = text, IsName = first });
            }
            else if (icon != null)
            {
                if (_plain == null) _plain = icon.sharedMaterial;
                // The cylinder hangs under the counter, and the list names a parent before its children.
                var line = tag.Parts.Find(p => p.Text != null && p.At == r.transform.parent);
                if (line != null) line.Icon = icon;
                else tag.Parts.Add(new Part { Theirs = r, At = r.transform, Icon = icon });
            }
            // Neither: letters of a further font, which belong to their line.
        }
        return tag;
    }

    /// <summary>
    /// Every shade as large as its part is now. The name's comes first: its letters are the measure for the others, and
    /// they reach to its full black. Two shades that only touch with their soft ends let a sun through in between.
    /// </summary>
    private static void Follow(Tag tag)
    {
        var name = tag.Parts[0];
        if (name.Theirs == null) return;
        float em = name.Text.fontSize * 0.1f;
        Vector4? full = null;   // the name's black, if it has any
        foreach (var part in tag.Parts)
        {
            if (part.Theirs == null) continue;
            Vector4 black;
            bool any = part.Text != null ? Line(part, out black) : Sign(part, out black);
            // What hangs on a line or a sign goes on and off with it. The name's shade stands beside the name.
            bool on = any && part.Theirs.enabled && (!part.IsName || part.Theirs.gameObject.activeSelf);
            if (on)
            {
                float unit = em;
                if (part.IsName) full = black;
                else
                {
                    // The name's heights as this part measures them. A tag's parts lie in one plane and are turned alike.
                    float zero = part.At.InverseTransformPoint(name.At.TransformPoint(Vector3.zero)).y;
                    unit = part.At.InverseTransformPoint(name.At.TransformPoint(new Vector3(0f, em, 0f))).y - zero;
                    if (full is { } its) Reach(ref black, zero + its.y * unit / em, zero + its.w * unit / em, unit);
                }
                if (unit > 0f) Shade(part, black, unit);
            }
            if (part.Ours != null && part.Ours.activeSelf != on) part.Ours.SetActive(on);
        }
    }

    /// <summary>
    /// A part's full black on to the name's, which ends at these heights: up to it from below, or down to it from above.
    /// It goes a corner's round further than that, so that no notch is left where the two meet.
    /// </summary>
    private static void Reach(ref Vector4 black, float bottom, float top, float unit)
    {
        if (black.w < bottom && bottom - black.w < Gap * unit) black.w = bottom + Round * unit;
        else if (black.y > top && black.y - top < Gap * unit) black.y = top - Round * unit;
    }

    /// <summary>Where a line needs full black: as long as it is drawn, with what stands beside it. False: it gets none.</summary>
    private static bool Line(Part part, out Vector4 black)
    {
        var drawn = part.Text.textBounds;
        float em = part.Text.fontSize * 0.1f, left = drawn.min.x, right = drawn.max.x, up = drawn.extents.y;
        black = default;
        // An empty text gives a size that makes no sense.
        if (right <= left || right - left > Longest * em || 2f * up > Highest * em) return false;
        if (part.IsName) left += Badge * em;
        else up *= Counter;
        var beside = part.Icon != null ? part.Icon.sprite : null;
        if (beside != null)
        {
            var at = part.Icon.transform;
            left = Mathf.Min(left, at.localPosition.x - beside.bounds.extents.x * at.localScale.x + Cylinder * em);
        }
        black = new Vector4(left, drawn.center.y - up * Tall, right, drawn.center.y + up * Tall);
        return true;
    }

    /// <summary>The same for a sign. False: it shows nothing.</summary>
    private static bool Sign(Part part, out Vector4 black)
    {
        var sprite = part.Icon.sprite;
        black = default;
        if (sprite == null) return false;
        Vector3 c = sprite.bounds.center, e = sprite.bounds.extents;
        black = new Vector4(c.x - e.x * Wide, c.y - e.y * Wide, c.x + e.x * Wide, c.y + e.y * Wide);
        return true;
    }

    /// <summary>The soft shape behind a part: made at first, and again should anybody remove it; reshaped when the part has another size.</summary>
    private static void Shade(Part part, Vector4 black, float unit)
    {
        if (_plain == null) return;
        bool made = part.Ours != null && part.Shape != null;
        if (made && (black - part.Black).sqrMagnitude < 0.0004f * unit * unit) return;   // within a fiftieth of a letter
        if (!made)
        {
            Remove(part);
            part.Shape = new Mesh { name = ShadeName, hideFlags = HideFlags.HideAndDontSave };
        }
        part.Black = black;
        part.Shape.vertices = Points(black, Round * unit, Fade * unit);
        if (!made)
        {
            part.Shape.colors32 = Shades;
            part.Shape.triangles = Faces;
        }
        part.Shape.RecalculateBounds();
        if (!made) part.Ours = Behind(part);
    }

    /// <summary>What is left of a part's shade goes.</summary>
    private static void Remove(Part part)
    {
        if (part.Ours != null)
        {
            part.Ours.SetActive(false);   // now; the object itself goes at the end of the frame
            Object.Destroy(part.Ours);
        }
        if (part.Shape != null) Object.Destroy(part.Shape);
        part.Ours = null;
        part.Shape = null;
    }

    /// <summary>
    /// An object of ours right behind a part of the tag: same place, same layer, one sorting step lower. It hangs under
    /// that part, except under the name: there the slots mode goes through the children by number, so it stands beside it.
    /// </summary>
    private static GameObject Behind(Part part)
    {
        var theirs = part.At;
        var go = new GameObject(ShadeName) { layer = part.Theirs.gameObject.layer };
        var t = go.transform;
        t.SetParent(part.IsName ? theirs.parent : theirs, false);
        if (part.IsName)
        {
            t.localPosition = theirs.localPosition;
            t.localRotation = theirs.localRotation;
            t.localScale = theirs.localScale;
        }
        go.AddComponent<MeshFilter>().sharedMesh = part.Shape;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = _plain;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.sortingLayerID = part.Theirs.sortingLayerID;
        r.sortingOrder = Front - 1;
        return go;
    }

    /// <summary>One tag as the game had it, and all of ours on it removed. Never throws: what went with its character is passed over.</summary>
    private static void PutBack(Tag tag)
    {
        foreach (var part in tag.Parts)
        {
            try { Remove(part); }
            catch { }
        }
        Lower(tag.Lifted);
    }

    /// <summary>
    /// Something threw: the shade goes, one line says so, and no map has it for the rest of the session. The map itself
    /// stays up.
    /// </summary>
    private static void Fail(Exception e, string where)
    {
        _broken = $"{where} failed: {e.GetType().Name}: {e.Message}";
        int tags = Stop();
        Plugin.Log.LogWarning($"{MapApi.Tag} name tags: {_broken}; the shade is gone from {tags} of them, no map has it for the rest of the session, the map stays");
    }

    // ---------------------------------------------------------------- the soft shape

    // A box with round corners, black in full, and rings round it that fade out: 140 points, no picture needed.
    private const int Rings = 6, Steps = 4, Around = 4 * (Steps + 1);

    /// <summary>The points, ring by ring from the inside: <paramref name="box"/> is left, bottom, right, top of the full black.</summary>
    internal static Vector3[] Points(Vector4 box, float round, float fade)
    {
        float x = (box.x + box.z) / 2f, y = (box.y + box.w) / 2f, w = MathF.Max(box.z - box.x, 0f) / 2f, h = MathF.Max(box.w - box.y, 0f) / 2f;
        round = MathF.Min(round, MathF.Min(w, h));
        var points = new Vector3[Around * (Rings + 1)];
        for (int i = 0; i < points.Length; i++)
        {
            int corner = i % Around / (Steps + 1), step = i % Around % (Steps + 1);
            float reach = round + fade * (i / Around) / Rings, angle = (corner + step / (float)Steps) * MathF.PI / 2f;
            points[i] = new Vector3(x + (corner == 0 || corner == 3 ? w - round : round - w) + reach * MathF.Cos(angle),
                                    y + (corner < 2 ? h - round : round - h) + reach * MathF.Sin(angle), 0f);
        }
        return points;
    }

    /// <summary>
    /// The same points' black: full on the inner ring, none on the last. What is let through grows slowly at first and then
    /// ever faster, because the picture's tone curve lifts the dark: this way the edge looks even, and soft.
    /// </summary>
    internal static readonly Color32[] Shades = MakeShades();

    private static Color32[] MakeShades()
    {
        var shades = new Color32[Around * (Rings + 1)];
        for (int i = 0; i < shades.Length; i++)
        {
            float away = i / Around / (float)Rings, smooth = away * away * (3f - 2f * away);
            shades[i] = new Color32(0, 0, 0, (byte)MathF.Round(255f * (1f - MathF.Pow(smooth, 1.5f))));
        }
        return shades;
    }

    /// <summary>The triangles: a fan over the inner ring, then a strip from each ring to the next.</summary>
    internal static readonly int[] Faces = MakeFaces();

    private static int[] MakeFaces()
    {
        var faces = new List<int>();
        for (int i = 1; i < Around - 1; i++) faces.AddRange(new[] { 0, i, i + 1 });
        for (int ring = 0; ring < Rings; ring++)
            for (int i = 0; i < Around; i++)
            {
                int a = ring * Around + i, b = ring * Around + (i + 1) % Around;
                faces.AddRange(new[] { a, a + Around, b, b, a + Around, b + Around });
            }
        return faces.ToArray();
    }

    // ---------------------------------------------------------------- the driver's lines

    /// <summary><c>map tags off</c> / <c>on</c> (test harness only): the game's bare tags for this map, or the shade again.</summary>
    internal static string Pause(bool off)
    {
        if (!_live) return $"nothing to shade: {_broken ?? "no map is live"}";
        try
        {
            End();
            _paused = off;
            if (off) return "the game's bare tags; 'map tags on' brings the shade back";
            Begin();
            return $"the shade is behind {_tags.Count} name tag(s) again";
        }
        catch (Exception e)
        {
            Fail(e, "a test's switch");
            return $"failed: {_broken}";
        }
    }

    /// <summary>
    /// What it costs besides the drawing, in milliseconds (<c>map tags cost</c>, test harness only): one of the four
    /// passes a second, and the search for new players, which the chairs' pass saves it on a map with chairs.
    /// </summary>
    internal static (double Pass, double Search) Timed()
    {
        const int passes = 200;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        MapChairs.Characters(_bar);
        double search = watch.Elapsed.TotalMilliseconds;
        _nextLook = Time.unscaledTime + LookEvery;
        watch.Restart();
        for (int i = 0; i < passes; i++) Tick();
        return (watch.Elapsed.TotalMilliseconds / passes, search);
    }

    /// <summary>
    /// The driver's <c>map tags</c> lines: the state, the table's words by their sorting orders, then every character's
    /// tag as it is now, all read from the scene and not from our notes, so that they also show whether anything of ours
    /// is left on a bar without a map.
    /// </summary>
    internal static List<string> Lines()
    {
        var lines = new List<string> { $"state {(_broken != null ? $"OFF for the session ({_broken})" : !_live ? "not live" : _paused ? "paused by a test" : "on")}, {_tags.Count} tag(s) shaded" };
        var bar = _bar.IsValid() && _bar.isLoaded ? _bar : SceneManager.GetActiveScene();
        var orders = new SortedDictionary<int, int>();
        foreach (var r in Words(bar)) orders[r.sortingOrder] = orders.TryGetValue(r.sortingOrder, out int n) ? n + 1 : 1;
        var words = new List<string>();
        foreach (var (order, n) in orders) words.Add($"{n} of order {order}");
        lines.Add($"the table's words and signs: {(words.Count > 0 ? string.Join(", ", words) : "none")}");
        foreach (var p in MapChairs.Characters(bar))
        {
            var top = p.NameText != null ? p.NameText.transform.parent : null;
            if (top == null) { lines.Add($"{p.transform.name}: no tag"); continue; }
            int ours = 0;
            var parts = new List<string>();
            foreach (var r in top.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name == ShadeName) ours++;
                var text = r.GetComponent<TMP_Text>();
                var b = text != null ? text.textBounds : default;
                parts.Add($"{r.name} order {r.sortingOrder}{(r.enabled && r.gameObject.activeInHierarchy ? "" : " off")}" +
                          (text != null ? $" size {text.fontSize:0.#} x {b.min.x:0.00} to {b.max.x:0.00} y {b.min.y:0.00} to {b.max.y:0.00}" : ""));
            }
            lines.Add($"{p.transform.name}: tag {(top.gameObject.activeInHierarchy ? "showing" : "off")}, {ours} shade(s) of ours; {string.Join(", ", parts)}");
        }
        return lines;
    }
}
