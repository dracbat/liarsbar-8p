using System;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// A test copy that makes no sound. With <c>LIARSBAR8P_MUTE=1</c> in its environment, which the
/// test kit sets on every copy it starts, the game's whole audio output is held at zero every
/// frame: music, sounds and the voice chat alike. Nothing is saved, so the player's own volume
/// settings are never touched, and a copy started without the variable (every player's) is not
/// affected at all. The kit also mutes each copy's Windows audio session as a backstop.
/// </summary>
internal static class TestMute
{
    private const string Variable = "LIARSBAR8P_MUTE";

    private static bool? _on;
    private static bool _said;

    internal static bool On => _on ??= Environment.GetEnvironmentVariable(Variable) == "1";

    /// <summary>Every frame, from every kind of <see cref="ModTicker"/>: full, bare and switched off.</summary>
    internal static void Frame()
    {
        if (!On) return;

        try
        {
            // Every frame, because a game that sets its own master volume (a settings screen, a
            // new scene) would otherwise bring the sound back.
            if (AudioListener.volume != 0f) AudioListener.volume = 0f;
        }
        catch (Exception e)
        {
            // Once, not every frame: the kit's Windows-side mute still covers the copy.
            _on = false;
            Plugin.Log.LogWarning($"[mute] could not hold the sound at zero, leaving it to the kit: {e.Message}");
            return;
        }

        if (_said) return;
        _said = true;
        Plugin.Log.LogInfo($"[mute] {Variable} is set: this test copy's sound is held at zero");
    }
}
