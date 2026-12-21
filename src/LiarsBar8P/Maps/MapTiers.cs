using System;
using System.Collections.Generic;
using UnityEngine;

namespace LiarsBar8P.Maps;

/// <summary>
/// The map's quality tiers (design §1.11; the spike's ApplyTier on a real map):
/// - LOW (Potato, or MAP EFFECTS Low): the static set only. Tier_MediumUp and Tier_HighOnly off, the
///   map's realtime lights off, LODGroups forced down, one-shots at half rate.
/// - MEDIUM (Performant): + Tier_MediumUp, realtime lights on without shadows.
/// - HIGH (Balanced, High Fidelity, or MAP EFFECTS Full): + Tier_HighOnly and the lights' own shadows.
/// Re-applied at the swap, after the game's settings apply, when the quality level changes and when the
/// MAP EFFECTS row changes. Nothing here outlives the map's scene except the forced tier for tests.
/// </summary>
internal static class MapTiers
{
    internal enum Tier { Low = 0, Medium = 1, High = 2 }

    /// <summary>A test's forced tier (<c>map tier</c>), or null to follow the setting.</summary>
    internal static Tier? Forced;

    /// <summary>The tier the map shows now, for the state line and the effects.</summary>
    internal static Tier Current { get; private set; } = Tier.High;

    private static readonly Dictionary<IntPtr, LightShadows> _shadows = new();
    private static int _quality = -1;
    private static MapEffects _effects;
    private static Tier? _forcedSeen;

    /// <summary>What the tier would be now: the test's, the row's, or the game's quality.</summary>
    internal static Tier Wanted()
    {
        if (Forced.HasValue) return Forced.Value;
        switch (MapApi.Effects)
        {
            case MapEffects.Low: return Tier.Low;
            case MapEffects.Full: return Tier.High;
        }
        int q = QualitySettings.GetQualityLevel();
        return q <= 0 ? Tier.Low : q == 1 ? Tier.Medium : Tier.High;
    }

    /// <summary>Puts the tier on the map. Says what it did.</summary>
    internal static string Apply(GameObject root, MapPlan plan)
    {
        _quality = QualitySettings.GetQualityLevel();
        _effects = MapApi.Effects;
        _forcedSeen = Forced;
        var tier = Wanted();
        Current = tier;
        int groups = 0, lights = 0, lods = 0;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t == null) continue;
            if (t.name == plan.TierMedium) { t.gameObject.SetActive(tier >= Tier.Medium); groups++; }
            else if (t.name == plan.TierHigh) { t.gameObject.SetActive(tier >= Tier.High); groups++; }
        }
        foreach (var l in root.GetComponentsInChildren<Light>(true))
        {
            if (l == null) continue;
            // Baked lights cost nothing at run time and are already in the lightmaps.
            if (IsBaked(l)) continue;
            if (!_shadows.ContainsKey(l.Pointer)) _shadows[l.Pointer] = l.shadows;
            l.enabled = tier >= Tier.Medium;
            l.shadows = tier >= Tier.High ? _shadows[l.Pointer] : LightShadows.None;
            lights++;
        }
        foreach (var g in root.GetComponentsInChildren<LODGroup>(true))
        {
            if (g == null) continue;
            g.ForceLOD(tier == Tier.Low ? Math.Min(Math.Max(0, plan.LowForceLod), Math.Max(0, g.lodCount - 1)) : -1);
            lods++;
        }
        string why = Forced.HasValue ? "forced by a test" : MapApi.Effects != MapEffects.Auto ? $"Map Effects {MapApi.Effects}" : $"Auto at quality {_quality}";
        return $"tier {tier} ({why}): {groups} tier group(s), {lights} realtime light(s) " +
               $"{(tier >= Tier.Medium ? tier >= Tier.High ? "on with their shadows" : "on without shadows" : "off")}, " +
               $"{lods} LOD group(s) {(tier == Tier.Low ? "forced down" : "free")}";
    }

    private static bool IsBaked(Light l)
    {
        try { return l.bakingOutput.lightmapBakeType == LightmapBakeType.Baked; }
        catch { return false; } // unreadable: treat it as realtime, the safe side for the tier
    }

    /// <summary>Whether the quality level, the row or a test's force changed since the last apply.</summary>
    internal static bool Stale() =>
        QualitySettings.GetQualityLevel() != _quality || MapApi.Effects != _effects || Forced != _forcedSeen;

    /// <summary>The map is gone.</summary>
    internal static void Forget()
    {
        _shadows.Clear();
        _quality = -1;
    }
}
