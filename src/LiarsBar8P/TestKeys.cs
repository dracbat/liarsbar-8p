using HarmonyLib;
using Mirror;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// Test copies only (<see cref="Loopback.Requested"/>): one key at a time held down by the test driver, as
/// the game's own code reads the keyboard. So a test can ask whether a player's keys work, on a copy whose
/// window is hidden and never has the real keyboard. Nobody's own game ever carries these hooks.
/// </summary>
[HarmonyPatch]
internal static class TestKeys
{
    private static KeyCode _key;
    private static int _down = -1, _up = -1;
    private static float _upAt;

    /// <summary>Goes down on the next frame and comes up after that many seconds.</summary>
    internal static void Press(KeyCode key, float hold = 0.15f)
    {
        _key = key;
        _down = Time.frameCount + 1;
        _up = -1;
        _upAt = Time.unscaledTime + hold;
    }

    private static bool Ours(KeyCode key)
    {
        if (_down < 0 || key != _key || !Fair.TestsAllowed) return false;
        int frame = Time.frameCount;
        if (_up < 0 && frame > _down && Time.unscaledTime >= _upAt) _up = frame;
        return frame >= _down && (_up < 0 || frame <= _up);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(Input), nameof(Input.GetKeyDown), typeof(KeyCode))]
    private static void Down(KeyCode key, ref bool __result)
    {
        if (Ours(key) && Time.frameCount == _down) __result = true;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(Input), nameof(Input.GetKey), typeof(KeyCode))]
    private static void Held(KeyCode key, ref bool __result)
    {
        if (Ours(key) && Time.frameCount != _up) __result = true;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(Input), nameof(Input.GetKeyUp), typeof(KeyCode))]
    private static void Up(KeyCode key, ref bool __result)
    {
        if (Ours(key) && Time.frameCount == _up) __result = true;
    }
}

/// <summary>
/// Test copies only, like the keys: what a guest's copy sends waits for some seconds and then goes out
/// at once and in order, as on a connection that hangs. What is sent to it arrives as ever, and its game
/// runs on. A copy that only freezes cannot show this: it hears of the host's move before it makes its own.
/// </summary>
[HarmonyPatch(typeof(NetworkConnection), nameof(NetworkConnection.Update))]
internal static class TestHold
{
    private static float _until;

    internal static void For(float seconds) => _until = Time.unscaledTime + seconds;

    [HarmonyPrefix]
    private static bool Before()
    {
        if (_until <= 0f || !Fair.TestsAllowed || NetworkServer.active) return true;
        if (Time.unscaledTime < _until) return false;
        _until = 0f;
        Plugin.Log.LogInfo("[matchmaking] drive: hold: everything this copy had to send goes out now");
        return true;
    }
}
