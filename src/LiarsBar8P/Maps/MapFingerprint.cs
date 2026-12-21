using System;
using System.Collections.Generic;
using System.Globalization;

namespace LiarsBar8P.Maps;

// The game's fingerprint (design §1.4): the maps are built against one game (Unity 2022.3.27f1, its four
// HDRP assets, and the HDRP/Lit the game compiled), because route B re-points every map material to the
// game's OWN shaders and may only ask for keyword sets the game compiled (strict variant matching draws
// magenta otherwise). If a game update changes any of that, no map is trusted: they all switch off with
// one log line and the table plays on the stock bar.
//
// This half is the comparison only, plain .NET, so the offline checks can feed it any facts. Reading the
// facts from the running game is MapRegistry.ReadFacts (engine calls, each guarded).

internal static class MapFingerprint
{
    /// <summary>What maps.json's "pack" and "game" blocks say the maps were built against.</summary>
    internal sealed class Expected
    {
        internal string Unity;
        /// <summary>The pipeline asset of quality level 0, 1, 2, 3: "HDRP Very Low 2", "HDRP Performant", "HDRP Balanced", "HDRP High Fidelity".</summary>
        internal string[] QualityAssets = Array.Empty<string>();
        /// <summary>The probe system per quality level (q0 and q3 ProbeVolumes, q1 and q2 LegacyLightProbes in the spike); null: not compared.</summary>
        internal string[] QualityProbes;
        /// <summary>HDRP/Lit's keyword count (87 in the spike); 0: not recorded, not compared.</summary>
        internal int LitKeywords;
        /// <summary>HDRP/Unlit's keyword count (17 in the spike); 0: not compared.</summary>
        internal int UnlitKeywords;
        /// <summary>
        /// The Lit keyword sets the base bar's materials use (28 in the spike). Compared as "at least": a
        /// game with fewer has dropped variants a map may ask for; more is harmless. 0: not compared.
        /// </summary>
        internal int LitSets;
        /// <summary>The graphics APIs the maps' route-B variants exist for; the game ships Direct3D 11.</summary>
        internal string[] Graphics = { "Direct3D11" };
    }

    /// <summary>What the running game says. Anything not read (yet) is null or -1.</summary>
    internal sealed class Facts
    {
        internal string Unity;
        /// <summary>All levels' assets, or null when the per-level call is not available.</summary>
        internal string[] QualityAssets;
        internal string[] QualityProbes;
        /// <summary>The current level and its asset, the fallback when the per-level call fails.</summary>
        internal int Level = -1;
        internal string LevelAsset;
        internal string LevelProbes;
        internal int LitKeywords = -1;
        internal int UnlitKeywords = -1;
        internal int LitSets = -1;
        internal string Graphics;

        internal string Describe()
        {
            string assets = QualityAssets != null ? string.Join(", ", QualityAssets) : $"q{Level} {LevelAsset ?? "?"} only";
            string probes = QualityProbes != null ? string.Join(", ", QualityProbes) : LevelProbes ?? "?";
            return $"Unity {Unity ?? "?"}, quality assets [{assets}], probes [{probes}], Lit keywords {N(LitKeywords)}, " +
                   $"Unlit keywords {N(UnlitKeywords)}, Lit sets {N(LitSets)}, graphics {Graphics ?? "?"}";
        }

        private static string N(int n) => n < 0 ? "?" : n.ToString(CultureInfo.InvariantCulture);
    }

    internal enum Verdict
    {
        /// <summary>Everything compared matches.</summary>
        Match,
        /// <summary>Nothing compared differs, but a part the index recorded could not be read yet (it is read again later).</summary>
        Pending,
        /// <summary>A part differs: no map is trusted on this game.</summary>
        Mismatch,
    }

    /// <summary>The comparison. <paramref name="why"/> names the first difference (Mismatch) or what is still unread (Pending).</summary>
    internal static Verdict Compare(Expected want, Facts have, out string why)
    {
        why = null;
        if (want == null) { why = "the index has no fingerprint"; return Verdict.Mismatch; }
        if (have == null) { why = "the game's facts were not read"; return Verdict.Pending; }
        var unread = new List<string>();

        if (have.Unity == null) unread.Add("the Unity version");
        else if (!string.Equals(want.Unity, have.Unity, StringComparison.Ordinal))
        {
            why = $"the game runs Unity {have.Unity}; the maps were built with {want.Unity}";
            return Verdict.Mismatch;
        }

        if (have.Graphics == null) unread.Add("the graphics API");
        else if (want.Graphics != null && want.Graphics.Length > 0 && Array.IndexOf(want.Graphics, have.Graphics) < 0)
        {
            why = $"the game draws with {have.Graphics}; the maps' shaders are for {string.Join(" or ", want.Graphics)}";
            return Verdict.Mismatch;
        }

        // The quality levels: all four when the engine lets us read them, else the one that is running.
        string diff = Levels("quality asset", want.QualityAssets, have.QualityAssets, have.Level, have.LevelAsset, unread);
        if (diff != null) { why = diff; return Verdict.Mismatch; }
        if (want.QualityProbes != null)
        {
            diff = Levels("probe system", want.QualityProbes, have.QualityProbes, have.Level, have.LevelProbes, unread);
            if (diff != null) { why = diff; return Verdict.Mismatch; }
        }

        if (want.LitKeywords > 0)
        {
            if (have.LitKeywords < 0) unread.Add("HDRP/Lit's keywords");
            else if (have.LitKeywords != want.LitKeywords)
            {
                why = $"the game's HDRP/Lit has {have.LitKeywords} keywords; the maps were built against {want.LitKeywords}";
                return Verdict.Mismatch;
            }
        }
        if (want.UnlitKeywords > 0)
        {
            if (have.UnlitKeywords < 0) unread.Add("HDRP/Unlit's keywords");
            else if (have.UnlitKeywords != want.UnlitKeywords)
            {
                why = $"the game's HDRP/Unlit has {have.UnlitKeywords} keywords; the maps were built against {want.UnlitKeywords}";
                return Verdict.Mismatch;
            }
        }
        if (want.LitSets > 0)
        {
            if (have.LitSets < 0) unread.Add("the base bar's Lit keyword sets");
            else if (have.LitSets < want.LitSets)
            {
                why = $"the base bar's materials use {have.LitSets} HDRP/Lit keyword sets; the maps were built against {want.LitSets}";
                return Verdict.Mismatch;
            }
        }

        if (unread.Count > 0)
        {
            why = $"not read yet: {string.Join(", ", unread)}";
            return Verdict.Pending;
        }
        return Verdict.Match;
    }

    private static string Levels(string what, string[] want, string[] have, int level, string levelHave, List<string> unread)
    {
        if (want == null || want.Length == 0) return null;
        if (have != null)
        {
            if (have.Length != want.Length)
                return $"the game has {have.Length} quality levels; the maps were built for {want.Length}";
            for (int i = 0; i < want.Length; i++)
                if (!string.Equals(want[i], have[i], StringComparison.Ordinal))
                    return $"quality level {i}'s {what} is '{have[i]}'; the maps were built for '{want[i]}'";
            return null;
        }
        if (level < 0 || levelHave == null) { unread.Add($"the {what}s"); return null; }
        if (level >= want.Length) return $"the game runs quality level {level}; the maps were built for {want.Length} levels";
        if (!string.Equals(want[level], levelHave, StringComparison.Ordinal))
            return $"quality level {level}'s {what} is '{levelHave}'; the maps were built for '{want[level]}'";
        return null;
    }
}
