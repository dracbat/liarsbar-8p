using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using LB8P;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LiarsBar8P.Maps;

/// <summary>
/// Test only (<c>map music level</c>, through MapTest): how loud the music on the game's two sources really is, and what
/// its sliders add up to, over 3 seconds. The same on a stock bar and on a map, so both can be read in one session and
/// held against voice chat (SoundLevels).
///
/// The samples are the ones the engine plays (AudioSource.GetOutputData), weighted as an ear hears. Whether they
/// come with the source's volume and the distance in them, or before those, is nowhere written down: a probe with a known
/// tone, a known volume and a known distance is read beside the music and tells. It is 60 dB down, so nobody hears it.
/// </summary>
internal static class MapLevels
{
    private const float Seconds = 3f;
    /// <summary>A sixth of a second at 48 kHz. The engine keeps at most twice that.</summary>
    private const int Window = 8192;
    private const string MasterSlider = "MasterVolume", MusicSlider = "MusicVolume";
    private const float ProbeVolume = 0.01f, ProbeAway = 10f;   // 40 dB and 20 dB down

    /// <summary>What stands between the samples and the ear at one look, dB.</summary>
    private struct Way
    {
        internal double Volume, Distance, Music, Master, Group;
        internal float Metres, Level;
        internal double Sliders => Music + Master + Group;
        internal double Sum => Volume + Distance + Sliders;
    }

    /// <summary>One clip on one source.</summary>
    private sealed class Tap
    {
        internal string What, Clip, Group;
        internal bool Ours, Flat, Muted;
        internal readonly List<(double Lufs, Way Way)> Looks = new();
        internal int Unheard;
    }

    /// <summary>The game's own music as last measured on a stock bar or a map, to hold the map's against.</summary>
    private static readonly Dictionary<string, double> _games = new(StringComparer.Ordinal);

    internal static IEnumerator Measure(string label, Action<Action> undo)
    {
        var taps = new List<Tap>();
        var probe = Probe(out double tone);
        undo(() => Drop(probe));
        var probed = new List<double>();
        string trouble = null;
        yield return null;   // a quarter second, so the probe has been playing for a whole window

        float from = Time.realtimeSinceStartup;
        while (trouble == null && Time.realtimeSinceStartup - from < Seconds)
        {
            trouble = Look(taps, probe, probed);
            yield return null;
        }
        Drop(probe);
        string head = $"map music level {(label.Length > 0 ? label : MapLoader.Showing ? MapSync.Live ?? "map" : MapApi.StockId)}: ";
        if (trouble != null) { MapApi.Log(head + trouble); yield break; }
        if (taps.Count == 0) { MapApi.Log(head + "no music plays now; ask again while some does"); yield break; }

        double drop = probed.Count > 0 ? SoundLevels.Sum(probed, probed.Count) - tone : double.NaN;
        bool known = Reads(drop, out bool volume, out bool distance);
        MapApi.Log(head + (known
            ? FormattableString.Invariant($"the engine's samples are read {(volume ? "after" : "before")} the source's volume and {(distance ? "after" : "before")} the distance (probe {drop:0.0} dB)")
            : FormattableString.Invariant($"the probe says nothing clear ({drop:0.0} dB), so the level at the ear is not worked out")));
        foreach (var t in taps) MapApi.Log(head + Said(t, known, volume, distance));
    }

    /// <summary>One look at both sources and the probe. What went wrong, or null.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string Look(List<Tap> taps, AudioSource probe, List<double> probed)
    {
        var m = Manager.Instance;
        if (m == null) return "no table is up";
        var ear = Ear();
        if (ear == null) return "nothing listens in this scene";
        foreach (var (what, s) in new[] { ("start music", m.EnterSfx), ("match music", m.Music) })
        {
            if (s == null || !s.isPlaying || s.clip == null) continue;
            string clip = s.clip.name;
            var tap = taps.Find(t => t.What == what && t.Clip == clip);
            if (tap == null) taps.Add(tap = new Tap { What = what, Clip = clip });
            tap.Ours = MapMusic.Ours(s);
            tap.Flat = s.spatialBlend <= 0f;
            tap.Muted = s.mute;
            tap.Group = s.outputAudioMixerGroup != null ? s.outputAudioMixerGroup.name : "none";
            // Between a map's pieces the game's own clip runs silent.
            if (s.volume <= 0f || s.mute) { tap.Unheard++; continue; }
            tap.Looks.Add((Read(s, s.clip.channels), To(s, ear)));
        }
        if (probe != null && probe.isPlaying) probed.Add(Read(probe, 1));
        return null;
    }

    private static Transform Ear()
    {
        foreach (var l in Object.FindObjectsOfType<AudioListener>())
            if (l != null && l.isActiveAndEnabled) return l.transform;
        return null;
    }

    /// <summary>The last sixth of a second of a source, in LUFS.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static double Read(AudioSource s, int channels)
    {
        var samples = new Il2CppStructArray<float>(Window);
        double power = 0;
        for (int c = 0; c < Math.Min(channels, 2); c++)
        {
            s.GetOutputData(samples, c);
            power += Loudness.Power(samples, AudioSettings.outputSampleRate);
        }
        return Loudness.Lufs(power);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Way To(AudioSource s, Transform ear)
    {
        var way = new Way { Level = s.volume, Volume = SoundLevels.Db(s.volume), Metres = Vector3.Distance(s.transform.position, ear.position) };
        way.Distance = SoundLevels.Db(SoundLevels.Fall(s.rolloffMode == AudioRolloffMode.Linear, way.Metres, s.minDistance, s.maxDistance, s.spatialBlend));
        var group = s.outputAudioMixerGroup;
        if (group == null) return way;
        // Stingers hangs under Music, so the Music slider holds for both; its own gain is the mixer's.
        if (group.name == "Stingers") way.Group = SoundLevels.StingersGroup - SoundLevels.MusicGroup;
        var mixer = group.audioMixer;
        if (mixer != null && mixer.GetFloat(MusicSlider, out float music)) way.Music = music;
        if (mixer != null && mixer.GetFloat(MasterSlider, out float master)) way.Master = master;
        return way;
    }

    /// <summary>What the probe's loss says about the engine's samples. False: nothing that fits.</summary>
    internal static bool Reads(double drop, out bool volume, out bool distance)
    {
        volume = drop < -30;
        distance = volume ? drop < -50 : drop < -10;
        double fits = (volume ? SoundLevels.Db(ProbeVolume) : 0) + (distance ? SoundLevels.Db(1 / ProbeAway) : 0);
        return Math.Abs(drop - fits) < 8;
    }

    private static string Said(Tap t, bool known, bool volume, bool distance)
    {
        string who = $"{(t.Ours ? "the map's" : "the game's")} {t.What} '{t.Clip}'";
        if (t.Looks.Count == 0) return $"{who}: runs unheard ({(t.Muted ? "muted" : "volume 0")})";
        var last = t.Looks[^1].Way;
        double Mean(Func<(double Lufs, Way Way), double> of) => SoundLevels.Sum(t.Looks.Select(of), t.Looks.Count);
        double read = Mean(x => x.Lufs);
        float low = t.Looks.Min(x => x.Way.Level), high = t.Looks.Max(x => x.Way.Level);
        string s = FormattableString.Invariant($"{who}: reads {read:0.0} LUFS ({t.Looks.Count} looks in {Seconds:0} s); ") +
                   FormattableString.Invariant($"volume {last.Level:0.###} ({last.Volume:0.0} dB), {(t.Flat ? "flat" : FormattableString.Invariant($"a point {last.Metres:0.0} m away"))} ({last.Distance:0.0}), ") +
                   FormattableString.Invariant($"Music slider {last.Music:0.0}, Master slider {last.Master:0.0}, group {t.Group} {last.Group:0.0}: together {last.Sum:0.0} dB");
        if (high > low * 1.1f) s += FormattableString.Invariant($"; its volume moved from {t.Looks[0].Way.Level:0.###} meanwhile");
        // The mod's test copies are held silent there, and a player's own is at 1.
        if (AudioListener.volume < 1f) s += FormattableString.Invariant($"; this copy's whole sound is at {AudioListener.volume:0.##}, not counted");
        if (!known) return s;

        double Ear((double Lufs, Way Way) x) => x.Lufs + (volume ? 0 : x.Way.Volume) + (distance ? 0 : x.Way.Distance) + x.Way.Sliders;
        double ear = Mean(Ear), most = t.What == "match music" ? SoundLevels.MatchMost : SoundLevels.StartMost;
        s += FormattableString.Invariant($"; AT THE EAR {ear:0.0} dB, {SoundLevels.Voice - ear:0} under a voice at {SoundLevels.Voice:0}");
        if (!t.Ours) { _games[t.What] = ear; return s; }
        s += FormattableString.Invariant($" (a map's is never above {most:0}{(ear > most + SoundLevels.Play ? ": TOO LOUD" : "")})");
        return _games.TryGetValue(t.What, out double game) ? s + FormattableString.Invariant($"; {Math.Abs(ear - game):0.0} dB {(ear > game ? "over" : "under")} the game's own, measured before") : s;
    }

    // ---------------------------------------------------------------- the probe

    /// <summary>A looped tone on the music's mixer group, 10 m over the ear. Null when there is no table, or nobody to listen.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static AudioSource Probe(out double loud)
    {
        const int rate = 22050;
        var data = new float[rate];
        for (int i = 0; i < rate; i++) data[i] = (float)(0.14 * Math.Sin(2 * Math.PI * 440 * i / rate));
        loud = Loudness.Lufs(Loudness.Power(data, rate));
        var ear = Ear();
        var music = Manager.Instance != null ? Manager.Instance.Music : null;
        if (ear == null || music == null) return null;
        var clip = AudioClip.Create("LB8P_Probe", rate, 1, rate, false);
        if (clip == null || !clip.SetData(data, 0)) return null;
        var go = new GameObject("LB8P_Probe");
        go.transform.position = ear.position + Vector3.up * ProbeAway;
        var s = go.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.outputAudioMixerGroup = music.outputAudioMixerGroup;
        s.clip = clip;
        s.loop = true;
        s.volume = ProbeVolume;
        s.spatialBlend = 1f;
        s.rolloffMode = AudioRolloffMode.Logarithmic;
        s.minDistance = 1f;
        s.maxDistance = 500f;
        s.Play();
        return s;
    }

    private static void Drop(AudioSource probe)
    {
        if (probe == null) return;
        var clip = probe.clip;
        probe.Stop();
        Object.Destroy(probe.gameObject);
        if (clip != null) Object.Destroy(clip);
    }
}
