using System;
using System.Runtime.CompilerServices;
using Il2CppInterop.Runtime;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace LiarsBar8P;

/// <summary>
/// A pad, read for the bartender arcade preview (<see cref="BartenderRun"/>) the way the cabinet's
/// own host reads it, through the game's Input System: the pad's arrows or the left stick past
/// half way move, A or the right shoulder pours, X steps away (the cabinet's own words on its title:
/// POUR: HOLD SPACE OR (A), STEP AWAY: E OR (X)). B and START stay the window's: B leaves it.
///
/// The menu's own pad reader is switched off while a preview is open (<see cref="PreviewInput"/>),
/// so nothing behind the window hears the pad. The pad's classes are looked up by name first; one
/// missing, or a read that throws, only switches the pad off for the session, said once in the log,
/// and the keyboard plays on.
/// </summary>
internal static class BartenderPad
{
    private const string Image = "Unity.InputSystem.dll";

    internal struct State
    {
        internal bool Up, Down, Left, Right, Pour, StepAway;
    }

    private static bool? _ready;

    /// <summary>The pad can be read on this copy (asked once; false for the session after a failure).</summary>
    internal static bool Ready => _ready ??= Check();

    private static bool Check()
    {
        foreach (var (space, name) in new[]
                 {
                     ("UnityEngine.InputSystem", "Gamepad"), ("UnityEngine.InputSystem.Controls", "ButtonControl"),
                     ("UnityEngine.InputSystem.Controls", "DpadControl"), ("UnityEngine.InputSystem.Controls", "StickControl"),
                 })
        {
            if (IL2CPP.GetIl2CppClass(Image, space, name) != IntPtr.Zero) continue;
            Plugin.Log.LogInfo($"[preview] bartender: no pad: the game's Input System has no {name}; the keyboard plays");
            return false;
        }
        return true;
    }

    /// <summary>The pad this frame, or false when there is none (or it cannot be read).</summary>
    internal static bool Read(out State state)
    {
        state = default;
        if (!Ready) return false;
        try { return ReadPad(ref state); }
        catch (Exception e)
        {
            _ready = false;
            Plugin.Log.LogWarning($"[preview] bartender: the pad could not be read, so it is off for this session; the keyboard plays: {e.Message}");
            state = default;
            return false;
        }
    }

    /// <summary>In a method of its own: it names the Input System's types, which load only once their classes are found.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool ReadPad(ref State state)
    {
        var pad = Gamepad.current;
        if (pad == null) return false;
        var arrows = pad.dpad;
        var stick = pad.leftStick;
        state.Up = Held(arrows?.up) || Held(stick?.up);
        state.Down = Held(arrows?.down) || Held(stick?.down);
        state.Left = Held(arrows?.left) || Held(stick?.left);
        state.Right = Held(arrows?.right) || Held(stick?.right);
        state.Pour = Held(pad.buttonSouth) || Held(pad.rightShoulder);
        var away = pad.buttonWest;
        state.StepAway = away != null && away.wasPressedThisFrame;
        return true;
    }

    private static bool Held(ButtonControl button) => button != null && (button.isPressed || button.wasPressedThisFrame);
}
