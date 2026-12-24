using System;
using System.Runtime.CompilerServices;
using Cinemachine;
using UnityEngine;
using UnityEngine.Events;

namespace LiarsBar8P.Maps;

/// <summary>
/// The way of the opening's camera, from the map's sign to the seat.
///
/// The game's camera brain blends from the one to the other in two seconds, on a straight line, and turns the shortest way
/// round. At a full table that does not do:
///
/// <b>The turn.</b> Which way is the shortest is asked anew in every frame, and the seat's camera hangs on a head that
/// moves. From a seat that looks almost straight back at the sign the answer changed on the way, and the view swung by a
/// hundred degrees from one frame to the next. Here it is answered once, as the camera leaves. The shortest way also
/// leans, by as much as 15 degrees in the middle. Here the view turns, nods and leans each for itself, so the floor
/// stays level.
///
/// <b>The own head.</b> The seat's camera hangs on it, and it can be somewhere else from one frame to the next. In a game
/// that ran slowly, to be filmed, three of the eleven characters' heads jumped on the way, by as much as 32 cm and 30
/// degrees. At the game's own pace none did, in nineteen flights with all eleven, but a slow PC runs slowly too. What goes
/// faster than <see cref="HeadMoves"/> is spread over the rest of the way.
///
/// <b>The heads.</b> The straight line runs through those who sit on the way, or a hand's breadth past them. Here the
/// camera rises a little, crosses the table above everybody's hat and comes down into its seat (<see cref="Over"/>). On
/// the way it is never nearer to anybody's eyes than the player sits.
///
/// <b>The name tags.</b> They stood before the lens as wide as the table, and in mirror writing where the camera comes
/// from behind them. The tags, the signs beside them and the shade the mod lays behind both (<see cref="MapTags"/>) are
/// all there is in a room on the game's interface layer. The picture's camera leaves that layer out until it has landed,
/// so a tag made on the way is not seen either.
///
/// The blend itself stays the engine's: its pace, its lens and both its ends, one of them on a moving head. In every
/// frame, when it has placed the camera, the brain says so, and only then, before anything is drawn, the camera is moved
/// from there to where it should be. At the sign and at the seat that is the same place and the same look: there is no
/// jerk at either, and the player's own view at the end is exactly that.
///
/// It is the brain that ends it too, whatever has become of the opening, the match or the mod's own frames meanwhile: the
/// blend is over, or it goes somewhere else. A fault here costs only this. The tags are back, and the camera goes to the
/// seat as the engine has it, for the rest of the session.
/// </summary>
internal static class MapOpeningFlight
{
    /// <summary>The game's interface layer: the name tags, and nothing else that stands in a room.</summary>
    private const int Tags = 1 << 5;
    /// <summary>Should the brain stop in the middle, the way is over after this long, in the game's own seconds. The blend takes two.</summary>
    private const float Longest = 4f;
    /// <summary>What the own head does faster than this, in metres and in degrees a second, is taken for a jump.</summary>
    private const float HeadMoves = 1f, HeadTurns = 90f;

    private static bool _off;                           // it has failed: the engine's own way for the rest of the session
    private static UnityAction<CinemachineBrain> _told; // what the brain calls; null: it has not been asked to yet
    private static bool _on;
    private static float _since;
    private static Vector3 _from;                       // where the sign's camera stood...
    private static Vector3 _look;                       // ...and how it looked, in degrees: down, round the room, to the side
    private static Transform _seat;                     // the camera on the player's head
    private static float _done;                         // how much of the way was done in the frame before. No number before the first
    private static Vector3 _at;                         // where the seat's camera was in that frame
    private static Vector3 _turn;                       // and from the sign's look to the seat's
    private static Vector3 _late, _lateTurn;            // how far the way's end still is behind a head that has jumped
    private static Camera _cam;                         // the picture's, while it leaves the tags out

    /// <summary>The camera is on its way.</summary>
    internal static bool On => _on;

    /// <summary>Test only (<c>map cover on</c>): as before a fault.</summary>
    internal static void ForTest() => _off = false;

    /// <summary>Once a session, behind the loading picture: the first frame of the flight should not pay for it.</summary>
    internal static void Ready()
    {
        if (_off || _told != null) return;
        try { Ask(); }
        catch (Exception e) { Fail(e); }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Ask()
    {
        UnityAction<CinemachineBrain> told = new Action<CinemachineBrain>(Placed);
        CinemachineCore.CameraUpdatedEvent.AddListener(told);
        _told = told;
    }

    /// <summary>The sign's camera is about to step aside for the seat's.</summary>
    internal static void Begin(Transform sign)
    {
        Ready();
        if (_off) return;
        try { Leave(sign); }
        catch (Exception e) { Fail(e); }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Leave(Transform sign)
    {
        End();
        _from = sign.position;
        _look = sign.eulerAngles;
        _turn = _late = _lateTurn = Vector3.zero;
        _done = float.NaN;
        _since = Time.time;
        _on = true;
        MapOpening.Trip("tags");
        var cam = Camera.main;
        if (cam == null || (cam.cullingMask & Tags) == 0) return;
        _cam = cam;
        cam.cullingMask &= ~Tags;
    }

    /// <summary>The brain has placed the picture's camera, in every frame of the game: nothing to do here except on the way.</summary>
    private static void Placed(CinemachineBrain brain)
    {
        if (!_on) return;
        try { if (!Steer(brain)) End(); }
        catch (Exception e) { Fail(e); }
    }

    /// <summary>False: the camera has landed, or this is not the way to the seat any more.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool Steer(CinemachineBrain brain)
    {
        MapOpening.Trip("steer");
        var blend = brain.ActiveBlend;
        var to = blend?.CamB?.VirtualCameraGameObject;
        if (to == null || Time.time - _since > Longest) return false;
        var seat = to.transform;
        if (_seat is not null && _seat != seat) return false;
        _seat = seat;

        // How much of the way is done, 0 to 1: slowly at first, and slowly at last.
        float done = blend.BlendWeight;
        var at = seat.position;
        // The way round: the shorter one in the first frame, and from then on only what the head has turned since.
        var turn = Turn(_look + _turn, seat.eulerAngles);
        _turn += turn;
        if (!float.IsNaN(_done))
        {
            // Never more than one, whatever the last digits do when the way is as good as over.
            float rest = done < 1f ? Math.Min(1f, (1f - done) / (1f - _done)) : 0f, time = Time.deltaTime;
            _late = (_late + Beyond(at - _at, HeadMoves * time)) * rest;
            _lateTurn = (_lateTurn + Beyond(turn, HeadTurns * time)) * rest;
        }
        _at = at;
        _done = done;
        var eye = brain.transform;
        eye.SetPositionAndRotation(eye.position - _late * done + Over(at - _late - _from, done), Quaternion.Euler(_look + (_turn - _lateTurn) * done));
        return true;
    }

    /// <summary>From one look to another in degrees, down, round the room and to the side, each the shorter way.</summary>
    internal static Vector3 Turn(Vector3 from, Vector3 to) =>
        new(Mathf.DeltaAngle(from.x, to.x), Mathf.DeltaAngle(from.y, to.y), Mathf.DeltaAngle(from.z, to.z));

    private static Vector3 Beyond(Vector3 step, float most) => step - Vector3.ClampMagnitude(step, most);

    /// <summary>
    /// How far from the engine's straight line the camera is, <paramref name="done"/> of the blend: ahead of it on the
    /// level, and higher, by 0.9 m at most, just after the middle. So it is over the seat while the line is still on its
    /// way there, and comes down in the last half second. Reckoned for every seat of the eight rooms, at tables of two to
    /// eight, with every character's head, hat and horns: nobody's eyes nearer than a neighbour's always are (0.94 m), no
    /// hat nearer than 0.3 m, no lamp or beam nearer than 0.55 m, and no higher than 2.9 m above the floor.
    /// </summary>
    internal static Vector3 Over(Vector3 way, float done)
    {
        float part = done * (1f - done);
        return new Vector3(way.x * part, (2f + 3f * done) * part, way.z * part);
    }

    /// <summary>Asked in every frame of the way, should the brain not say it: the blend is over, or it hangs.</summary>
    internal static void Check(bool flying)
    {
        if (_on && (!flying || Time.time - _since > Longest)) End();
    }

    /// <summary>At the seat, or over for any other reason: the tags are in the picture again.</summary>
    private static void End()
    {
        _on = false;
        _seat = null;
        var cam = _cam;
        _cam = null;
        if (cam != null) cam.cullingMask |= Tags;
    }

    private static void Fail(Exception e)
    {
        _off = true;
        Plugin.Log.LogWarning($"{MapApi.Tag} opening: the camera goes to the seat as the engine has it for this session ({e.GetType().Name}: {e.Message})");
        try { End(); } catch { }
    }
}
