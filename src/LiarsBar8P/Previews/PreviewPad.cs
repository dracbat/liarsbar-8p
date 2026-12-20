using System;
using System.Runtime.CompilerServices;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace LiarsBar8P;

/// <summary>
/// A pad's buttons for the previews' own keys (the list's, a window's way out, a preview's own), read
/// by where each button is on the pad through the game's Input System, as the game's menu and the
/// developers' code inside the previews read them. Each is asked for by the number an Xbox pad gives
/// it in Unity's older input (0 A, 1 B, 2 X, 3 Y, 4 LB, 5 RB, 6 BACK, 7 START), which is how the
/// previews named them before.
///
/// Read by those numbers, a pad numbered otherwise mixed the two up: a PlayStation pad without
/// Steam's Xbox emulation numbers Square 0, Cross 1, Circle 2 and R2 7, so Cross, which the
/// developers' code takes for its pour and its throw (and the game's menu for its confirm), was also
/// the window's B, and its first press closed the preview. The Input System says which button is
/// the bottom one on any pad it knows.
///
/// With no pad the Input System knows, or its pad classes missing from the game, or a read that
/// throws (then for the rest of the session, said once in the log), the number is read as before.
/// The pad's classes are looked up by name before anything names them.
/// </summary>
internal static class PreviewPad
{
    private const string Image = "Unity.InputSystem.dll";

    private static bool? _ready;

    /// <summary>The Input System's pad can be read on this copy (asked once; false for the session after a failure).</summary>
    private static bool Ready => _ready ??= Check();

    /// <summary>This button (an Xbox pad's number, <c>KeyCode.JoystickButtonN</c>) went down this frame, at its place on whatever pad.</summary>
    internal static bool Down(KeyCode xbox) => Read(xbox, down: true);

    /// <summary>This button (an Xbox pad's number) is held, at its place on whatever pad.</summary>
    internal static bool Held(KeyCode xbox) => Read(xbox, down: false);

    /// <summary>
    /// The pad's arrows: up 1, down -1, else 0. The game's Vertical axis, which the lists read, has the
    /// left stick and not the arrows (they are an axis of their own there). Only on a pad the Input
    /// System knows.
    /// </summary>
    internal static int ArrowsY()
    {
        if (!Ready) return 0;
        try { return ArrowsByPlace(); }
        catch (Exception e)
        {
            Off(e);
            return 0;
        }
    }

    private static bool Read(KeyCode xbox, bool down)
    {
        if (Ready)
        {
            try
            {
                int state = ByPlace(xbox, down);
                if (state >= 0) return state > 0;
            }
            catch (Exception e) { Off(e); }
        }
        return down ? Input.GetKeyDown(xbox) : Input.GetKey(xbox);
    }

    private static bool Check()
    {
        foreach (var (space, name) in new[]
                 {
                     ("UnityEngine.InputSystem", "Gamepad"), ("UnityEngine.InputSystem.Controls", "ButtonControl"),
                     ("UnityEngine.InputSystem.Controls", "DpadControl"),
                 })
        {
            if (IL2CPP.GetIl2CppClass(Image, space, name) != IntPtr.Zero) continue;
            Plugin.Log.LogInfo($"[preview] the game's Input System has no {name}: the previews read a pad's buttons by their numbers");
            return false;
        }
        return true;
    }

    private static void Off(Exception e)
    {
        if (_ready == false) return;
        _ready = false;
        Plugin.Log.LogWarning($"[preview] a pad could not be read through the game's Input System, so the previews read its buttons by their numbers for this session: {e.Message}");
    }

    /// <summary>
    /// 1 held or pressed, 0 not, -1 for no pad the Input System knows (or no button there for that
    /// number). In a method of its own: it names the Input System's types, which load only once their
    /// classes are found.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int ByPlace(KeyCode xbox, bool down)
    {
        var pad = Gamepad.current;
        if (pad == null) return -1;
        ButtonControl button = xbox switch
        {
            KeyCode.JoystickButton0 => pad.buttonSouth,
            KeyCode.JoystickButton1 => pad.buttonEast,
            KeyCode.JoystickButton2 => pad.buttonWest,
            KeyCode.JoystickButton3 => pad.buttonNorth,
            KeyCode.JoystickButton4 => pad.leftShoulder,
            KeyCode.JoystickButton5 => pad.rightShoulder,
            KeyCode.JoystickButton6 => pad.selectButton,
            KeyCode.JoystickButton7 => pad.startButton,
            _ => null,
        };
        if (button == null) return -1;
        return (down ? button.wasPressedThisFrame : button.isPressed) ? 1 : 0;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int ArrowsByPlace()
    {
        var pad = Gamepad.current;
        var arrows = pad != null ? pad.dpad : null;
        if (arrows == null) return 0;
        bool up = arrows.up != null && arrows.up.isPressed;
        bool down = arrows.down != null && arrows.down.isPressed;
        return up == down ? 0 : up ? 1 : -1;
    }
}
