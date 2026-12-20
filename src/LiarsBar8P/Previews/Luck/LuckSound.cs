using System;
using Town.Slots;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// The slot machine's lever sounds, as the developers' own code makes them up when their machine
/// has no recording for them: a short metal tick for each notch of the ratchet on the way down, and a
/// clunk as the lever, let go, hits its top stop. Their code synthesises each once and keeps it for
/// the session, so they are theirs and are left to them as the preview closes.
///
/// The machine's other sounds (the spin, the reels stopping, the wins, the revolver) are recordings
/// that do not ship, and are not made up: the reels' stops and the cylinder borrow the same tick, and
/// a bang the clunk, pitched down. Never a sound of anything else of the game's.
///
/// Played through the game's own sound effects group, so the player's volume holds; with no such
/// group, or no sounds, the preview is silent rather than loud (<see cref="PreviewSound"/>).
/// </summary>
internal sealed class LuckSound
{
    // The developers' levels for these (their machine's defaults): the whole machine, the ratchet, the return.
    internal const float Volume = 0.9f;
    internal const float RatchetVolume = 0.35f;
    internal const float ReturnVolume = 0.7f;

    private readonly AudioClip _tick, _clunk;
    private readonly AudioSource _lever, _reels;
    private readonly System.Random _random = new();
    private bool _off;

    private LuckSound(AudioClip tick, AudioClip clunk, AudioSource lever, AudioSource reels)
    {
        _tick = tick;
        _clunk = clunk;
        _lever = lever;
        _reels = reels;
    }

    /// <summary>The sounds on <paramref name="host"/> (an object of the window's, so its sources go with it), or null and why.</summary>
    internal static LuckSound Make(GameObject host, out string why)
    {
        why = LuckProbe.Missing("TownSlots", ("BuiltInTick", 0), ("BuiltInClunk", 0));
        if (why != null) return null;

        var lever = PreviewSound.Source(host, "SFX") ?? PreviewSound.Source(host, "Interface");
        if (lever == null) { why = "the game's sound groups were not found"; return null; }
        var reels = host.AddComponent<AudioSource>();
        reels.playOnAwake = false;
        reels.loop = false;
        reels.spatialBlend = 0f;
        reels.outputAudioMixerGroup = lever.outputAudioMixerGroup;

        // Their code makes these the first time they are asked for, then keeps them.
        var tick = TownSlots.BuiltInTick();
        var clunk = TownSlots.BuiltInClunk();
        if (tick == null || clunk == null) { why = "the game's code made no lever sounds"; return null; }
        return new LuckSound(tick, clunk, lever, reels);
    }

    /// <summary>
    /// A notch of the ratchet: notch <paramref name="notch"/> of <paramref name="notches"/>, a little
    /// higher each notch down, never twice quite the same, as their machine plays it.
    /// </summary>
    internal void Ratchet(int notch, int notches)
    {
        float pitch = 0.92f + 0.16f * notch / Mathf.Max(1, notches) + Jitter(0.03f);
        Play(_lever, _tick, RatchetVolume, pitch);
    }

    /// <summary>The lever back at its top stop, louder the further down it was let go from.</summary>
    internal void Return(float strength) => Play(_lever, _clunk, ReturnVolume * Mathf.Clamp(strength, 0.25f, 1f), 1f + Jitter(0.02f));

    /// <summary>A reel at its stop (a stand-in: the machine's own stop sound does not ship).</summary>
    internal void ReelStop(int reel) => Play(_reels, _tick, 0.55f, 0.72f - 0.04f * reel + Jitter(0.02f));

    /// <summary>A chamber of the cylinder going past the hammer (a stand-in).</summary>
    internal void Chamber() => Play(_reels, _tick, 0.3f, 1.25f + Jitter(0.05f));

    /// <summary>The hammer on an empty chamber (a stand-in).</summary>
    internal void Click() => Play(_reels, _tick, 0.8f, 0.6f);

    /// <summary>The hammer on a loaded one (a stand-in).</summary>
    internal void Bang() => Play(_reels, _clunk, 1f, 0.55f);

    private float Jitter(float most) => (float)(_random.NextDouble() * 2.0 - 1.0) * most;

    /// <summary>A sound that cannot be played silences the preview, said once; the play goes on without it.</summary>
    private void Play(AudioSource source, AudioClip clip, float gain, float pitch)
    {
        if (_off || source == null || clip == null) return;
        try
        {
            source.pitch = pitch;
            source.PlayOneShot(clip, gain * Volume);
        }
        catch (Exception e)
        {
            _off = true;
            Plugin.Log.LogWarning($"[preview] luck: the lever's sounds stopped working and are left out: {e.GetType().Name}: {e.Message}");
        }
    }

    internal string Describe()
    {
        if (_off) return "off (they stopped working)";
        if (_lever == null) return "gone";
        var group = _lever.outputAudioMixerGroup;
        return $"on, through the game's {(group != null ? group.name : "?")} group";
    }
}
