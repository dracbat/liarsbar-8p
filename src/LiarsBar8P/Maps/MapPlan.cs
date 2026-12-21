using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using UnityEngine;

namespace LiarsBar8P.Maps;

/// <summary>
/// What the loader needs to know about one map, read from its entry in <c>maps.json</c> (design §1.3).
/// The registry decides whether a map may be picked at all (format, ID, files, hashes, fingerprint);
/// the loader reads the same entry again for the parts only it uses (bundles, scene, root, origin,
/// lighting, tiers, audio, effects, cameras, materials). Reading it here keeps the loader independent of
/// how the registry stores its definition, and the file is small.
///
/// Read leniently, as the spike read spike.json: a missing field falls back to the design's value or the
/// base bar's, and only the fields a load cannot do without (the scene bundle, the scene, the root) make
/// it refuse.
/// </summary>
internal sealed class MapPlan
{
    internal string Id;
    internal string Folder;
    /// <summary>The bundles to open, in order: the shared bundle first (when there is one), then the map's own.</summary>
    internal readonly List<(string File, long Bytes)> Files = new();
    internal string Scene;
    internal string Root;

    // Placement (§1.6). Static-batched content cannot move, so these are checked, never applied.
    internal Vector3 Origin;
    internal float Yaw;
    internal float PosTol = 0.01f;
    internal float YawTol = 0.5f;
    internal bool HideGameTable = true;

    // Lighting (§1.8).
    internal string Probes;
    internal int VolumePriority = 100;
    /// <summary>
    /// The players' rig (the tools' MapLook): realtime, shadowless lights on the players' light layer only. Never a
    /// tier effect: on at every tier, never with shadows. Its <c>ApvOnly</c> child is on only where the quality level
    /// lights dynamic objects with probe volumes (0 and 3 here), where the map's light probes cannot reach the players.
    /// </summary>
    internal string PlayersRig = "Lights/Players";

    // Tiers (§1.11).
    internal string TierMedium = "Tier_MediumUp";
    internal string TierHigh = "Tier_HighOnly";
    internal int LowForceLod = 1;

    // Audio and effects (§1.12, §1.3 fx).
    internal string MixerFrom;
    internal readonly List<Fx> Effects = new();

    // Cameras (§1.13).
    internal string CamWaiting;
    internal readonly List<string> CamSpectators = new();

    /// <summary>Route B's table (§1.9): material name to the game's shader, keywords and queue.</summary>
    internal readonly Dictionary<string, (string Shader, string[] Keywords, int Queue)> Materials = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>One entry of <c>fx</c> or <c>audio.oneShots</c>: flicker, lightning or oneShot.</summary>
    internal sealed class Fx
    {
        internal string Kind;
        internal string Lights;
        internal string Renderers;
        internal float Amount = 0.25f;
        internal float Speed = 8f;
        internal float Strength = 4f;
        internal Vector2 Every = new(40f, 120f);
        internal Vector2 Delay = new(0.3f, 2f);
        internal float Volume = 0.5f;
        internal string At;
        internal string[] Clips = Array.Empty<string>();
    }

    /// <summary>The maps folder: the registry's (beside the DLL), so the loader opens exactly what the registry checked.</summary>
    internal static string MapsFolder => MapRegistry.Folder;

    /// <summary>The map's entry, or null and why (a log reason, not a player's word).</summary>
    internal static MapPlan Read(string id, BaseBar bar, out string why)
    {
        why = null;
        string folder = MapsFolder;
        string index = Path.Combine(folder, MapApi.IndexName);
        if (!File.Exists(index)) { why = $"no {MapApi.IndexName} in {folder}"; return null; }

        using var doc = JsonDocument.Parse(File.ReadAllText(index));
        var top = doc.RootElement;
        JsonElement entry = default;
        bool found = false;
        if (Prop(top, out var maps, "maps") && maps.ValueKind == JsonValueKind.Array)
            foreach (var m in maps.EnumerateArray())
                if (string.Equals(Str(m, "id"), id, StringComparison.Ordinal)) { entry = m; found = true; break; }
        if (!found) { why = $"{id} is not in {MapApi.IndexName}"; return null; }

        var plan = new MapPlan
        {
            Id = id,
            Folder = folder,
            Origin = bar.TablePos,
            Yaw = bar.TableYaw,
            MixerFrom = bar.MixerFrom,
            Root = "MAP_" + id,
        };

        // The shared bundle first: the map's own bundles depend on it, and Unity needs a dependency open
        // before an asset that uses it loads.
        if (Prop(top, out var shared, "shared") && shared.ValueKind == JsonValueKind.Object)
        {
            string file = Str(shared, "file");
            if (!string.IsNullOrEmpty(file)) plan.Files.Add((file, Long(shared, "bytes")));
        }
        if (Prop(entry, out var files, "files") && files.ValueKind == JsonValueKind.Array)
            foreach (var f in files.EnumerateArray())
            {
                string file = f.ValueKind == JsonValueKind.String ? f.GetString() : Str(f, "file", "name");
                if (string.IsNullOrEmpty(file) || !IsBundle(file)) continue;
                // A map that lists the shared bundle again must not open it twice (Unity refuses that).
                if (plan.Files.Any(x => string.Equals(x.File, file, StringComparison.OrdinalIgnoreCase))) continue;
                plan.Files.Add((file, f.ValueKind == JsonValueKind.Object ? Long(f, "bytes") : -1));
            }

        plan.Scene = Str(entry, "scene");
        plan.Root = Str(entry, "root") ?? plan.Root;

        if (Prop(entry, out var origin, "origin") && origin.ValueKind == JsonValueKind.Object)
        {
            if (Prop(origin, out var pos, "pos", "position")) plan.Origin = Vec(pos, plan.Origin);
            else plan.Origin = Vec(origin, plan.Origin);
            plan.Yaw = Num(origin, plan.Yaw, "yaw");
            plan.PosTol = Num(origin, plan.PosTol, "posTol");
            plan.YawTol = Num(origin, plan.YawTol, "yawTol");
        }
        if (Prop(entry, out var table, "table") && Prop(table, out var hide, "hideGameTable") &&
            (hide.ValueKind == JsonValueKind.True || hide.ValueKind == JsonValueKind.False))
            plan.HideGameTable = hide.GetBoolean();

        if (Prop(entry, out var light, "lighting"))
        {
            plan.Probes = Str(light, "probes");
            plan.VolumePriority = (int)Num(light, plan.VolumePriority, "volumePriority");
            plan.PlayersRig = Str(light, "players") ?? plan.PlayersRig;
        }
        plan.Probes ??= "LP_" + id;

        if (Prop(entry, out var tiers, "tiers"))
        {
            plan.TierMedium = Str(tiers, "medium") ?? plan.TierMedium;
            plan.TierHigh = Str(tiers, "high") ?? plan.TierHigh;
            plan.LowForceLod = (int)Num(tiers, plan.LowForceLod, "lowForceLod");
        }

        if (Prop(entry, out var audio, "audio"))
        {
            plan.MixerFrom = Str(audio, "mixerFrom") ?? plan.MixerFrom;
            if (Prop(audio, out var shots, "oneShots") && shots.ValueKind == JsonValueKind.Array)
                foreach (var s in shots.EnumerateArray()) plan.Effects.Add(ReadFx(s, "oneShot"));
        }
        if (Prop(entry, out var fx, "fx") && fx.ValueKind == JsonValueKind.Array)
            foreach (var e in fx.EnumerateArray())
            {
                var one = ReadFx(e, null);
                if (one.Kind != null) plan.Effects.Add(one);
            }

        if (Prop(entry, out var cams, "cameras"))
        {
            plan.CamWaiting = Str(cams, "waiting");
            if (Prop(cams, out var spec, "spectators") && spec.ValueKind == JsonValueKind.Array)
                foreach (var s in spec.EnumerateArray())
                    if (s.ValueKind == JsonValueKind.String && !string.IsNullOrEmpty(s.GetString())) plan.CamSpectators.Add(s.GetString());
        }

        if (Prop(entry, out var mats, "materials") && mats.ValueKind == JsonValueKind.Array)
            foreach (var m in mats.EnumerateArray())
            {
                string name = Str(m, "name", "material");
                if (name == null) continue;
                string[] kw = Prop(m, out var k, "keywords") && k.ValueKind == JsonValueKind.Array
                    ? k.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()).ToArray()
                    : null;
                int queue = Prop(m, out var q, "queue", "renderQueue") && q.TryGetInt32(out int qq) ? qq : int.MinValue;
                plan.Materials[name] = (Str(m, "shader"), kw, queue);
            }

        if (plan.Files.Count == 0) { why = $"{id} lists no bundles"; return null; }
        if (string.IsNullOrEmpty(plan.Scene)) { why = $"{id} names no scene"; return null; }
        return plan;
    }

    private static Fx ReadFx(JsonElement e, string kind)
    {
        var fx = new Fx { Kind = kind ?? Str(e, "kind") };
        if (fx.Kind != null && fx.Kind != "flicker" && fx.Kind != "lightning" && fx.Kind != "oneShot")
        {
            MapApi.Log($"effect '{fx.Kind}' is not one this mod knows; skipped");
            fx.Kind = null;
            return fx;
        }
        fx.Lights = Str(e, "lights");
        fx.Renderers = Str(e, "renderers", "emissives");
        fx.Amount = Num(e, fx.Amount, "amount");
        fx.Speed = Num(e, fx.Speed, "speed");
        fx.Strength = Num(e, fx.Strength, "strength", "intensity");
        fx.Volume = Num(e, fx.Volume, "volume");
        fx.At = Str(e, "at");
        fx.Every = Range(e, fx.Every, "every");
        fx.Delay = Range(e, fx.Delay, "delay");
        if (Prop(e, out var clips, "clips") && clips.ValueKind == JsonValueKind.Array)
            fx.Clips = clips.EnumerateArray().Where(c => c.ValueKind == JsonValueKind.String).Select(c => c.GetString()).ToArray();
        // A range of zero or less would fire every frame.
        if (fx.Every.x < 1f) fx.Every.x = 1f;
        if (fx.Every.y < fx.Every.x) fx.Every.y = fx.Every.x;
        return fx;
    }

    // Unity's own manifests and the never-shipped HDRP shader bundle are not ours to open.
    private static bool IsBundle(string n)
    {
        string ext = Path.GetExtension(n).ToLowerInvariant();
        return ext != ".json" && ext != ".manifest" && ext != ".txt" && ext != ".jpg" && !n.Contains("hdrp_excluded");
    }

    // ---------------------------------------------------------------- lenient JSON

    internal static bool Prop(JsonElement e, out JsonElement value, params string[] names)
    {
        value = default;
        if (e.ValueKind != JsonValueKind.Object) return false;
        foreach (var p in e.EnumerateObject())
            foreach (string n in names)
                if (string.Equals(p.Name, n, StringComparison.OrdinalIgnoreCase)) { value = p.Value; return true; }
        return false;
    }

    internal static string Str(JsonElement e, params string[] names) =>
        Prop(e, out var v, names) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static float Num(JsonElement e, float fallback, params string[] names) =>
        Prop(e, out var v, names) && v.ValueKind == JsonValueKind.Number ? (float)v.GetDouble() : fallback;

    private static long Long(JsonElement e, string name) =>
        Prop(e, out var v, name) && v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out long l) ? l : -1;

    private static Vector2 Range(JsonElement e, Vector2 fallback, string name)
    {
        if (!Prop(e, out var v, name)) return fallback;
        if (v.ValueKind == JsonValueKind.Number) { float f = (float)v.GetDouble(); return new Vector2(f, f); }
        if (v.ValueKind == JsonValueKind.Array && v.GetArrayLength() >= 2 &&
            v[0].ValueKind == JsonValueKind.Number && v[1].ValueKind == JsonValueKind.Number)
            return new Vector2((float)v[0].GetDouble(), (float)v[1].GetDouble());
        return fallback;
    }

    private static Vector3 Vec(JsonElement e, Vector3 fallback)
    {
        if (e.ValueKind == JsonValueKind.Array && e.GetArrayLength() >= 3)
            return new Vector3((float)e[0].GetDouble(), (float)e[1].GetDouble(), (float)e[2].GetDouble());
        if (e.ValueKind == JsonValueKind.Object && Prop(e, out var x, "x") && Prop(e, out var y, "y") && Prop(e, out var z, "z"))
            return new Vector3((float)x.GetDouble(), (float)y.GetDouble(), (float)z.GetDouble());
        return fallback;
    }

    internal static string V(Vector3 v) => string.Format(CultureInfo.InvariantCulture, "({0:F3}, {1:F3}, {2:F3})", v.x, v.y, v.z);
    internal static string F(float f, string fmt = "F2") => f.ToString(fmt, CultureInfo.InvariantCulture);
}
