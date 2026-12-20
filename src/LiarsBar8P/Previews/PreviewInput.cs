using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace LiarsBar8P;

/// <summary>
/// The main menu, deaf underneath while the previews' list or a preview is up, and itself again the
/// moment they go (<see cref="PreviewHub"/>).
///
/// The menu hears the keyboard and a pad five ways, and each is held its own way:
///
///   1. The event system's navigation: Enter, Space and a pad's A press the selected button (ENTER
///      THE BAR, say), the arrows and the stick move the selection. Its sendNavigationEvents goes
///      off; the mouse is the preview's anyway, behind its full-screen backing.
///   2. The menu canvas's UIInputManager, which has its own Submit, Navigate and Cancel actions on
///      the same keys and pad: it ticks a selected toggle, moves a selected slider and goes back a
///      page. It is switched off, which switches its actions off; switched on again, they come back.
///   3. The menu's GamepadManager, which reads the pad itself with no event system at all: the
///      triggers skip the radio's song, Y opens the rank panel, the shoulders change the wardrobe's
///      skin (which saves the game's PlayerPrefs). Switched off, it reads nothing.
///   4. The mod's own update window and changelog, which answer Enter, Y and A: they wait
///      (<see cref="PreviewHub.Holding"/>).
///   5. The main menu's settings script (ChangeSettings), whose only frame resets every setting of
///      the game on F7 while the main menu is up, and saves them. Switched off, it hears nothing; it
///      has nothing of its own to do on being switched off or on. Only the main menu's own: a bar's
///      is the bar walk's to quiet before it ever starts.
///
/// The selection itself is left where it is, never cleared. The menu canvas's UIAlwaysSelect
/// selects the last selection again on every frame the selection is empty, so clearing it starts a
/// fight every frame, and UIInputManager's callbacks read the selection without a check. The mod's
/// own buttons take no part in navigation, so a click on one never takes the selection either. (A
/// mouse click anywhere empties it for a frame, as it does on the menu itself, and UIAlwaysSelect
/// puts it back; with UIInputManager switched off nothing reads it in between.)
///
/// The event system and both managers belong to the scene: a scene change destroys them, and
/// another scene brings its own. So whatever is found is looked for again once a second while held,
/// and only what is still there is given back.
/// </summary>
internal static class PreviewInput
{
    private const float LookEvery = 1f;
    private const string MenuScene = "SteamTest";

    private static bool _on;
    private static float _nextLook;
    private static readonly List<(EventSystem Events, bool Navigation)> _events = new();
    private static readonly List<Behaviour> _off = new();

    /// <summary>The menu's input is held.</summary>
    internal static bool On => _on;

    /// <summary>Hold the menu's input. Nothing if it is held already.</summary>
    internal static void Hold()
    {
        if (_on) return;
        _on = true;
        _nextLook = 0f;
        Keep();
        Plugin.Log.LogInfo($"[preview] the main menu's input is held: {Describe()}");
    }

    /// <summary>Every frame while held: a new scene's event system and managers are held as well.</summary>
    internal static void Keep()
    {
        if (!_on) return;

        var events = EventSystem.current;
        if (events != null)
        {
            bool known = false;
            foreach (var (held, _) in _events)
                if (held != null && held.Pointer == events.Pointer) { known = true; break; }
            if (!known) _events.Add((events, events.sendNavigationEvents));
            if (events.sendNavigationEvents) events.sendNavigationEvents = false;
        }

        float now = Time.unscaledTime;
        if (now < _nextLook) return;
        _nextLook = now + LookEvery;

        foreach (var manager in UnityEngine.Object.FindObjectsOfType<UIInputManager>())
            Silence(manager);
        foreach (var pad in UnityEngine.Object.FindObjectsOfType<GamepadManager>())
            Silence(pad);
        if (SceneManager.GetActiveScene().name == MenuScene)
            foreach (var settings in UnityEngine.Object.FindObjectsOfType<ChangeSettings>())
                if (settings != null && settings.gameObject.scene.name == MenuScene) Silence(settings);
    }

    private static void Silence(Behaviour part)
    {
        if (part == null || !part.enabled) return;
        part.enabled = false;
        _off.Add(part);
    }

    /// <summary>Give the menu its input back: only what is still there, as it was.</summary>
    internal static void Release()
    {
        if (!_on) return;
        _on = false;

        int events = 0, parts = 0;
        foreach (var (held, navigation) in _events)
        {
            try
            {
                if (held == null) continue;
                held.sendNavigationEvents = navigation;
                events++;
            }
            catch (Exception e) { Plugin.Log.LogWarning($"[preview] an event system's navigation could not be given back: {e.Message}"); }
        }
        foreach (var part in _off)
        {
            try
            {
                if (part == null) continue;
                part.enabled = true;
                parts++;
            }
            catch (Exception e) { Plugin.Log.LogWarning($"[preview] a menu input part could not be switched back on: {e.Message}"); }
        }
        _events.Clear();
        _off.Clear();
        Plugin.Log.LogInfo($"[preview] the main menu's input is back ({events} event system(s), {parts} input part(s))");
    }

    /// <summary>For the log and the test driver: what is held.</summary>
    internal static string Describe()
    {
        if (!_on) return "not held";
        int alive = 0, navOff = 0;
        foreach (var (held, _) in _events)
        {
            if (held == null) continue;
            alive++;
            if (!held.sendNavigationEvents) navOff++;
        }
        int inputs = 0, pads = 0, settings = 0;
        foreach (var part in _off)
        {
            if (part == null) continue;
            if (part.TryCast<UIInputManager>() != null) inputs++;
            else if (part.TryCast<ChangeSettings>() != null) settings++;
            else pads++;
        }
        return $"{alive} event system(s), navigation off on {navOff}; {inputs} menu input manager(s), {pads} pad manager(s) " +
               $"and {settings} settings script(s) switched off";
    }
}
