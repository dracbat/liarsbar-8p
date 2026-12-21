using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;

namespace LiarsBar8P.Maps;

/// <summary>
/// The map's light on the characters and the post look (design §1.8, decided by spike P6-P8, P10):
/// - Probes: REPLACE. The Underground has no legacy probes (it uses APV), so the map's own baked set
///   becomes <c>LightmapSettings.lightProbes</c>. It only matters at quality 1 and 2, the levels that
///   run legacy probes; 0 and 3 run the bar's APV.
/// - APV: KEEP ON. Switching it off gains nothing at quality 0 and leaves white streaks at 3. So this
///   never touches the bar's ProbeVolume parts, and the game's settings may switch them as they like.
/// - Volume: the map's own global Volume wins by priority. If it was authored at or under one of the
///   bar's, it is raised above them, so nothing of the bar's sky, fog or exposure leaks in.
/// - Occlusion: nothing to do (the Main Camera does not cull by occlusion).
/// - Lightmaps: arrive with the scene and are appended by Unity; the lightmaps getter throws in this
///   game's interop, so it is never read.
/// </summary>
internal static class MapLighting
{
    private static LightProbes _before;
    private static bool _replaced;

    /// <summary>The map's probe asset from its bundles, by name (or the only one there is).</summary>
    internal static LightProbes FindProbes(IEnumerable<AssetBundle> bundles, string name)
    {
        LightProbes found = null;
        foreach (var ab in bundles)
        {
            if (ab == null || ab.isStreamedSceneAssetBundle) continue;
            var all = ab.LoadAllAssets(Il2CppType.Of<LightProbes>());
            if (all == null) continue;
            foreach (var o in all)
            {
                var lp = o != null ? o.TryCast<LightProbes>() : null;
                if (lp != null && (found == null || lp.name == name)) found = lp;
            }
        }
        return found;
    }

    /// <summary>At the swap: our probes in, the volume checked. Says what it did.</summary>
    internal static string Apply(LightProbes ours, GameObject root, Scene bar, int priority)
    {
        string probes;
        _replaced = false;
        if (ours != null)
        {
            _before = LightmapSettings.lightProbes;
            LightmapSettings.lightProbes = ours;
            _replaced = true;
            probes = $"probes replaced by {ours.name} ({ours.count} probes)";
        }
        else
        {
            // No probe asset: let Unity merge the scene's own baked probes, as the game does when it
            // loads its town bars.
            LightProbes.TetrahedralizeAsync();
            probes = "no probe asset: the scene's probes merged";
        }
        return $"{probes}; {Volumes(root, bar, priority)}; {ExposureSaid(root)}";
    }

    /// <summary>
    /// What the map's top global volume does with exposure, for the log (maps:hk-lightfix). A map's Volume must OWN
    /// exposure: overriding only the mode let the bar's Automatic limits (2.08-4.50 EV) and metering win, and a hall
    /// lit for EV 8 blew out. The tools' validator refuses such a map; this line shows it in game. Never throws.
    /// </summary>
    private static string ExposureSaid(GameObject root)
    {
        try
        {
            Volume top = null;
            foreach (var v in root.GetComponentsInChildren<Volume>(true))
                if (v != null && v.isGlobal && (top == null || v.priority > top.priority)) top = v;
            var p = top != null ? top.sharedProfile : null;
            if (p == null) return "exposure: the map has no global volume profile, so the bar's applies";
            string said = "exposure: the map's volume sets none, so the bar's applies";
            string players = "";
            for (int i = 0; i < p.components.Count; i++)
            {
                var c = p.components[i];
                if (c == null) continue;
                var e = c.TryCast<UnityEngine.Rendering.HighDefinition.Exposure>();
                if (e != null)
                {
                    bool owned = e.mode.overrideState && e.fixedExposure.overrideState && e.compensation.overrideState &&
                                 e.limitMin.overrideState && e.limitMax.overrideState && e.meteringMode.overrideState &&
                                 e.adaptationMode.overrideState && e.histogramPercentages.overrideState;
                    string how = e.mode.value == ExposureMode.Fixed
                        ? $"Fixed {e.fixedExposure.value:F2} EV, compensation {e.compensation.value:F2}"
                        : $"{e.mode.value}, limits {e.limitMin.value:F2}..{e.limitMax.value:F2}, metering {e.meteringMode.value}";
                    said = $"exposure {how}, " + (owned ? "owned by the map (the bar's limits do not apply)" : "NOT owned: the bar's limits and metering leak in");
                    continue;
                }
                var il = c.TryCast<IndirectLightingController>();
                if (il != null && il.indirectDiffuseLightingMultiplier.overrideState)
                    players = $"; indirect diffuse x{il.indirectDiffuseLightingMultiplier.value:0.###} on light layers {il.indirectDiffuseLightingLayers.value}";
            }
            return said + players;
        }
        catch (Exception e) { return $"exposure: unreadable ({e.Message})"; }
    }

    /// <summary>The map's global volumes above every one of the bar's (design: priority 100, the bar's are 0).</summary>
    private static string Volumes(GameObject root, Scene bar, int wanted)
    {
        float barTop = float.MinValue;
        if (bar.IsValid() && bar.isLoaded)
            foreach (var go in bar.GetRootGameObjects())
            {
                if (go == null) continue;
                foreach (var v in go.GetComponentsInChildren<Volume>(true))
                    if (v != null && v.isGlobal) barTop = Math.Max(barTop, v.priority);
            }
        int ours = 0, raised = 0;
        foreach (var v in root.GetComponentsInChildren<Volume>(true))
        {
            if (v == null || !v.isGlobal) continue;
            ours++;
            float need = Math.Max(wanted, barTop + 1f);
            if (v.priority < need) { v.priority = need; raised++; }
        }
        return ours == 0
            ? "the map has no global volume: the bar's look stays"
            : $"{ours} global volume(s){(raised > 0 ? $", {raised} raised above the bar's" : "")}";
    }

    /// <summary>Put the bar's probes back (a mid-match unload or a failure; the scene is still there). Never throws.</summary>
    internal static void Restore()
    {
        try
        {
            if (_replaced) LightmapSettings.lightProbes = _before;
        }
        catch (Exception e) { MapApi.Log($"the bar's probes could not be put back: {e.Message}"); }
        _replaced = false;
        _before = null;
    }

    /// <summary>The bar's scene is gone: nothing to put back.</summary>
    internal static void Forget()
    {
        _replaced = false;
        _before = null;
    }
}
