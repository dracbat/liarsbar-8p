using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;

namespace LiarsBar8P.Maps;

/// <summary>
/// The player's own character, out of the picture while the opening's camera comes to its seat from outside.
///
/// On its own player's screen the game gives a character no head, for the camera sits in it. From the game's own
/// sign, across the table, that is hardly seen. A map's sign can hang behind the seat: the glide then ends through
/// the character's back, and for its last half second a hollow collar fills the picture.
///
/// So the character, its weapon and what it holds are not drawn until the camera is as good as in its seat, on this
/// screen alone (<see cref="MapOpening"/> says at which seats, and when). What stands there on its own stays: the chair,
/// the slot machine, the bottles beside the dice. They are not in the camera's way, and would only pop up at the end.
///
/// The parts go through forceRenderingOff, which the game never sets: whatever it switches on or off meanwhile keeps
/// its own value. Most characters' animators stop moving the bones when nothing of the character is drawn, and the
/// seat's camera hangs on the head: so the animator is told to run on meanwhile.
///
/// It always comes back. The engine itself ends it after <see cref="Longest"/>, even if this code never runs again.
/// </summary>
internal static class MapOpeningBody
{
    /// <summary>The engine ends it after this long, in the game's own seconds, which the two of the glide are as well.</summary>
    private const float Longest = 4f;

    private static bool _ready;                 // the engine knows the timer's class
    private static GameObject _timer;           // null: nothing is away. Destroyed: the engine has ended it
    private static CharController _me;
    private static Animator _rig;               // told to run on...
    private static AnimatorCullingMode _culled; // ...and what it goes back to
    private static int _size;                   // how many objects the character had at the last look
    private static readonly List<Renderer> _away = new();
    private static readonly HashSet<int> _seen = new();

    /// <summary>How many parts of the character are not drawn now.</summary>
    internal static int Away => _away.Count;

    /// <summary>Once a session, behind the loading picture: the first frame of the glide should not pay for it.</summary>
    internal static void Ready()
    {
        if (_ready) return;
        ClassInjector.RegisterTypeInIl2Cpp<MapOpeningTimer>();
        _ready = true;
    }

    /// <summary>
    /// Asked every frame: what the character has been given since goes away as well. False when the engine has ended
    /// it meanwhile.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool Hide(CharController me)
    {
        if (_timer is null)
        {
            // Before anything goes away, so that nothing is ever away without it.
            Ready();
            _timer = new GameObject("LB8P_OpeningBody");
            _timer.AddComponent<MapOpeningTimer>();
            UnityEngine.Object.Destroy(_timer, Longest);
        }
        else if (_timer == null) return false;

        if (_me != me)
        {
            GiveBack();
            _me = me;
            _size = 0;
            var rig = me.animator;
            if (rig != null && rig.cullingMode != AnimatorCullingMode.AlwaysAnimate)
            {
                _culled = rig.cullingMode;
                _rig = rig;
                rig.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
        }

        // Going over all of it, a hundred parts and more, costs garbage. In nearly every frame there is nothing new.
        var character = me.transform;
        int size = character.hierarchyCount;
        if (size == _size) return true;
        _size = size;
        foreach (var part in me.GetComponentsInChildren<Renderer>(true))
        {
            if (part == null || !_seen.Add(part.GetInstanceID())) continue;
            if (part.forceRenderingOff || Stands(part.transform, character)) continue;
            _away.Add(part);
            part.forceRenderingOff = true;
        }
        return true;
    }

    /// <summary>The camera is at the seat, or the glide is over for any other reason.</summary>
    internal static void Show()
    {
        GiveBack();
        var timer = _timer;
        _timer = null;
        if (timer != null) UnityEngine.Object.Destroy(timer);
    }

    /// <summary>Everything as it was. A part that is gone, or that fails, does not keep the others away.</summary>
    internal static void GiveBack()
    {
        foreach (var part in _away)
        {
            try { if (part != null) part.forceRenderingOff = false; }
            catch { }
        }
        _away.Clear();
        _seen.Clear();
        _me = null;

        var rig = _rig;
        _rig = null;
        try { if (rig != null) rig.cullingMode = _culled; }
        catch { }
    }

    /// <summary>
    /// Not of the character, though it hangs under it: its chair, a slot machine, and the bottles that wait beside the
    /// dice. The names are the same for all the game's characters. After an update that changes one, that thing goes
    /// and comes with the character.
    /// </summary>
    private static bool Stands(Transform part, Transform character)
    {
        for (var t = part; t != null && t != character; t = t.parent)
        {
            string name = t.name;
            if (name.StartsWith("SlotMachine", StringComparison.Ordinal) || name.StartsWith("noanim", StringComparison.Ordinal)) return true;
            if (MapChairs.IsChairName(name) && t.parent == character) return true;
        }
        return false;
    }
}

/// <summary>Goes with its object, which the engine takes away, by the clock or with the scene: then the character is back, whoever still runs.</summary>
internal sealed class MapOpeningTimer : MonoBehaviour
{
    public MapOpeningTimer(IntPtr ptr) : base(ptr) { }

    private void OnDestroy()
    {
        int away = MapOpeningBody.Away;
        if (away == 0) return;
        MapOpening.TimeIsUp();
        MapApi.Log($"opening: the player's own character ({away} parts) is drawn again, as its timer has gone");
    }
}
