using System;
using UnityEngine;

namespace LiarsBar8P.Maps;

/// <summary>
/// One base bar a map can sit on (design §1.2): where its table is, what of it a map hides and what it
/// must never touch. Written down in code from the bar survey and the spike, like the bar walk's
/// BarWalkBars, because these are facts about the game's scenes, not about any one map.
/// </summary>
internal sealed class BaseBar
{
    /// <summary>The game's scene name, as a map's <c>base</c> names it.</summary>
    internal string Scene;
    /// <summary>The lobby's CurrentMap index that plays this scene.</summary>
    internal int CurrentMap;
    /// <summary>For logs.</summary>
    internal string Name;

    /// <summary>The root that holds the table and every gameplay anchor. Never hidden, except the table's own renderer.</summary>
    internal string SettingsRoot;
    /// <summary>The table, under <see cref="SettingsRoot"/>: its pose is the map's origin, its own renderer the visible table.</summary>
    internal string TablePath;
    /// <summary>Where the spike measured the table (world), for the log line that says how far a map was authored from it.</summary>
    internal Vector3 TablePos;
    internal float TableYaw;

    /// <summary>Scene roots whose renderers, lights, fog, reflection probes and reverb are switched off, and whose sound is muted.</summary>
    internal string[] HideRoots = Array.Empty<string>();
    /// <summary>
    /// The bar's animated actors, Mirror scene objects: every renderer under them goes (the skinned body AND the
    /// props parented to its bones: the bear's pipe on Bunyamin_RigHead and the thing in its right palm, the horse's
    /// kitchen knives), and their sound. Never their GameObjects or transforms: every peer keeps them, and an
    /// achievement finds the bear's head bone by name. Only skinned renderers went before, which left the bear's pipe
    /// floating by a north pillar in a map (maps:hk-lightfix).
    /// </summary>
    internal string[] ActorRoots = Array.Empty<string>();
    /// <summary>Lights the game switches itself (the key light, also the god-save light, and the devil light): never hidden.</summary>
    internal string[] KeepLights = Array.Empty<string>();
    /// <summary>A root whose AudioSources named with one of <see cref="MutePrefixes"/> are muted (the bar's ambience beds).</summary>
    internal string SoundRoot;
    internal string[] MutePrefixes = Array.Empty<string>();
    /// <summary>The AudioSource whose mixer group every map sound is put on, so the game's volume sliders apply.</summary>
    internal string MixerFrom;

    /// <summary>The waiting view's camera, found by name anywhere in the bar.</summary>
    internal string WaitingCamera;
    /// <summary>The root of the spectators' cameras; only those farther than <see cref="FarCamera"/> from the table are ever moved.</summary>
    internal string SpecCamsRoot;
    /// <summary>About three times the ring's radius: nearer cameras are the mod's own (DiceTable.SpectatorCams).</summary>
    internal float FarCamera = 4f;
}

/// <summary>The base bars the loader knows. v1 implements and tests the Underground only (spike §7.5).</summary>
internal static class BaseBars
{
    /// <summary>
    /// The Underground (scene <c>Game</c>, CurrentMap 0). The spike found the table's world yaw is 0, not
    /// the 180 the first survey said, at (0.363, 0.309, -8.459), and that hiding by components with these
    /// lists is exact (921 of 921 restored, none back after the game's own settings apply).
    /// </summary>
    internal static readonly BaseBar Underground = new()
    {
        Scene = "Game",
        CurrentMap = 0,
        Name = "the Underground",
        SettingsRoot = "GameSettings (1)",
        TablePath = "RoundTable (1)",
        TablePos = new Vector3(0.363f, 0.309f, -8.459f),
        TableYaw = 0f,
        HideRoots = new[]
        {
            "Sahne2", "Point Light (1)", "Point Light (2)", "Point Light (3)", "Point Light (4)", "Point Light (5)",
            "Point Light (6)", "Point Light (7)", "Point Light (8)", "Point Light (9)", "Plane", "Fan", "tavuk_yeni",
            "maymun_unity", "Audio Reverb Zone",
            // The seasonal roots are off in the file (trailing space kept), but the game may turn one on.
            "Christmass ", "Hallowen",
        },
        // The bear and the horse are Mirror scene objects (and an achievement finds the bear by name).
        ActorRoots = new[] { "bear_yurume", "at" },
        KeepLights = new[] { "Main Spot Light", "Main Spot Light (1)" },
        SoundRoot = "SFX",
        // EnvSFX (1) and (3) are the bar's ambience; Music and WinnerMusic are the Manager's and stay.
        MutePrefixes = new[] { "EnvSFX" },
        MixerFrom = "SFX/EnvSFX (1)",
        WaitingCamera = "WaitingCamera",
        SpecCamsRoot = "SpecCams",
    };

    private static readonly BaseBar[] All = { Underground };

    /// <summary>The base bar a map names (its scene name), or null: a map on an unknown base shows the stock bar.</summary>
    internal static BaseBar Find(string scene)
    {
        if (string.IsNullOrEmpty(scene)) return null;
        foreach (var b in All)
            if (string.Equals(b.Scene, scene, StringComparison.Ordinal)) return b;
        return null;
    }
}
