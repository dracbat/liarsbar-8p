using System;
using Il2CppInterop.Runtime;
using Town;
using UnityEngine;
using UnityEngine.SceneManagement;
using InputMouse = UnityEngine.InputSystem.Mouse;
using InputPad = UnityEngine.InputSystem.Gamepad;

namespace LiarsBar8P;

/// <summary>The walking part: the walker, its ticks, the view, the name card.</summary>
internal sealed partial class BarWalkRun
{
    // ------------------------------------------------------------------ made as the bar comes up

    /// <summary>
    /// The developers' movement settings at their defaults. Their settings are an asset of their own
    /// that the game does not ship, so a fresh one is made: Unity runs its constructor, which holds
    /// every default. Should it come up without them, the same defaults, as their constructor sets
    /// them in this build, are written in (and the log says so). Kept from the scene's clean-up, and
    /// destroyed as the walk closes.
    /// </summary>
    private void MakeSettings()
    {
        DropSettings();
        var made = ScriptableObject.CreateInstance(Il2CppType.Of<TownLocomotionSettings>());
        if (made == null) throw new InvalidOperationException("the movement settings could not be made");
        made.hideFlags = HideFlags.HideAndDontSave;
        var settings = made.Cast<TownLocomotionSettings>();

        if (settings.TickRate == 30 && Mathf.Approximately(settings.WalkSpeed, 1.8f) && Mathf.Approximately(settings.Gravity, -20f) &&
            Mathf.Approximately(settings.StepDown, 0.45f) && Mathf.Approximately(settings.AvatarScale, 1.08f))
        {
            _settingsFrom = "the developers' own defaults";
        }
        else
        {
            // Their constructor in build 27511429, value for value (decoded from its code).
            settings.TickRate = 30;
            settings.WalkSpeed = 1.8f;
            settings.AccelerationTime = 0.4f;
            settings.DecelerationTime = 0.25f;
            settings.DirectionSmoothing = 0.07f;
            settings.DirectionMaxSpeed = 720f;
            settings.FacingSmoothing = 0.16f;
            settings.FacingMaxSpeed = 360f;
            settings.TurnInPlaceAngle = 50f;
            settings.StandingSpeed = 0.35f;
            settings.TurnDuration90 = 0.66f;
            settings.PivotAngle = 150f;
            settings.Gravity = -20f;
            settings.StepDown = 0.45f;
            settings.SitRange = 1.7f;
            settings.SitRangeSlack = 0.5f;
            settings.SitApproachSpeed = 2.5f;
            settings.SitApproachTurnSpeed = 540f;
            settings.SitHipsBehindRoot = 0.15f;
            settings.SitDownSeconds = 2.25f;
            settings.StandUpSeconds = 2.25f;
            settings.AvatarScale = 1.08f;
            settings.BlendSmoothing = 0.08f;
            settings.CrossFade = 0.2f;
            settings.ClipWalkSpeed = 1.52f;
            settings.ProxyDelayTicks = 3;
            settings.CorrectionSmoothing = 0.1f;
            settings.CorrectionSnapDistance = 2f;
            _settingsFrom = "the developers' defaults, written in (a fresh asset came up without them)";
        }
        _settings = settings;
    }

    private void DropSettings()
    {
        var settings = _settings;
        _settings = null;
        try { if (settings != null) UnityEngine.Object.Destroy(settings); }
        catch { /* only an asset of the walk's own */ }
    }

    /// <summary>
    /// A floor of the walk's own under each walk area, at the height the bar's furniture stands on,
    /// and one far under everything as a last net. The bars' own floors have colliders only in places
    /// (and Fengdu's lies under its visible floor), so these are what the walker stands on. Invisible,
    /// on the default layer, in the bar's scene: they go with it.
    /// </summary>
    private void MakeFloors(Scene scene)
    {
        var floors = new GameObject("LB8P_BarWalkFloors");
        SceneManager.MoveGameObjectToScene(floors, scene);
        _window.Own(floors);
        _floors = floors;

        float midX = 0f, midZ = 0f;
        foreach (var area in _bar.Areas)
        {
            Floor(floors.transform, (area.XMin + area.XMax) * 0.5f, area.FloorY, (area.ZMin + area.ZMax) * 0.5f,
                  area.XMax - area.XMin + 2f * FloorMargin, area.ZMax - area.ZMin + 2f * FloorMargin);
            midX += (area.XMin + area.XMax) * 0.5f;
            midZ += (area.ZMin + area.ZMax) * 0.5f;
        }
        midX /= _bar.Areas.Length;
        midZ /= _bar.Areas.Length;
        Floor(floors.transform, midX, _bar.LowestFloor - NetDepth, midZ, NetSize, NetSize);

        // A bar whose round table has no collider switched on gets a stand-in: an upright capsule as
        // wide as the table, its round part well under the floor and over the walker's head.
        if (_bar.TableRadius > 0f)
        {
            var table = new GameObject("table");
            table.transform.SetParent(floors.transform, false);
            table.transform.position = new Vector3(_bar.TableX, StartFloor(), _bar.TableZ);
            var round = table.AddComponent<CapsuleCollider>();
            round.direction = 1;
            round.radius = _bar.TableRadius;
            round.height = 6f;
            round.center = new Vector3(0f, 0.5f, 0f);
        }
    }

    /// <summary>Beyond an area's edge, so two areas meet with no seam: the walker's middle never goes past the edge.</summary>
    private const float FloorMargin = 0.05f;

    private const float NetDepth = 0.3f, NetSize = 200f;

    private static void Floor(Transform parent, float x, float top, float z, float width, float depth)
    {
        var part = new GameObject("floor");
        part.transform.SetParent(parent, false);
        part.transform.position = new Vector3(x, top - 0.5f, z);
        var box = part.AddComponent<BoxCollider>();
        box.size = new Vector3(width, 1f, depth);
    }

    /// <summary>The walker: a character controller at the developers' avatar scale, at the bar's start, facing its table.</summary>
    private void MakeWalker(Scene scene)
    {
        float scale = _settings.AvatarScale > 0f ? _settings.AvatarScale : 1f;
        var start = new Vector3(_bar.StartX, StartFloor() + 0.02f, _bar.StartZ);

        var body = new GameObject("LB8P_BarWalker");
        SceneManager.MoveGameObjectToScene(body, scene);
        _window.Own(body);
        body.transform.position = start;
        body.transform.rotation = Quaternion.Euler(0f, _bar.StartYaw, 0f);

        var controller = body.AddComponent<CharacterController>();
        controller.radius = Radius * scale;
        controller.height = Height * scale;
        controller.center = new Vector3(0f, Height * scale * 0.5f, 0f);
        controller.skinWidth = 0.03f;
        controller.minMoveDistance = 0f;
        try
        {
            controller.stepOffset = StepUp;
            _stepWas = StepUp;
        }
        catch (Exception e)
        {
            // Unity's own 0.3 then: every step in these bars is lower than that.
            if (!_saidStep) Plugin.Log.LogInfo($"[preview] barwalk: the walker's step stays at Unity's own ({Short(e)})");
            _saidStep = true;
        }

        _body = body;
        _bodyT = body.transform;
        _controller = controller;
        Physics.SyncTransforms();

        _state = TownAvatarState.At(start, _bar.StartYaw);
        _previous = _state;
        _accumulated = 0f;
        _tick = 0;
        _viewYaw = _bar.StartYaw;
        _pitch = 0f;
    }

    private float StartFloor()
    {
        foreach (var area in _bar.Areas)
            if (area.Holds(_bar.StartX, _bar.StartZ)) return area.FloorY;
        return _bar.Areas[0].FloorY;
    }

    // ------------------------------------------------------------------ every frame

    /// <summary>
    /// The developers' client loop for the player's own avatar: unscaled time gathered, and one tick
    /// of their simulation per tick interval, at most eight a frame, each with the input sampled the
    /// way their code samples it and the camera's angles of the last view.
    /// </summary>
    private void WalkFrame()
    {
        if (_controller == null || _settings == null) return;   // set-up failed: on the way out

        Keys();
        Watch();

        float interval = _settings.TickInterval;
        if (interval <= 0f) interval = 1f / 30f;
        _accumulated += Time.unscaledDeltaTime;
        int ticks = 0;
        while (_accumulated >= interval && ticks < MaxTicksPerFrame)
        {
            _accumulated -= interval;
            ticks++;
            _previous = _state;

            var input = TownLocalInput.Sample(++_tick);
            input.CameraYaw = _viewYaw;
            input.CameraPitch = _pitch;
            if (Driven(out var move)) input.Move = move;
            Simulate(ref input, interval);
        }
        if (ticks == MaxTicksPerFrame && _accumulated > interval) _accumulated = interval;
        StatusFrame();
    }

    /// <summary>
    /// One tick, as their avatar's own: their step, the controller's move, their step-down rule (a
    /// walk off an edge no higher than StepDown stays on the ground), their grounding. The walk's own
    /// part is between: the walker's middle is kept inside the bar's walk areas.
    /// </summary>
    private void Simulate(ref TownInputFrame input, float dt)
    {
        // Their step works on the state in place through a raw pointer, which the interop takes
        // without pinning: so on a copy on the stack, which never moves, and the copy kept after.
        var state = _state;
        var motion = TownLocomotion.Step(ref state, ref input, _settings, dt);
        _state = state;
        bool wasGrounded = _state.Grounded;
        _controller.Move(motion);
        bool grounded = _controller.isGrounded;
        if (wasGrounded && !grounded && _state.VerticalSpeed <= 0f && _settings.StepDown > 0f)
        {
            var before = _bodyT.position;
            _controller.Move(Vector3.down * _settings.StepDown);
            if (_controller.isGrounded) grounded = true;
            else
            {
                _bodyT.position = before;
                Physics.SyncTransforms();
            }
        }

        if (KeepInside()) _clamped++;

        var at = _bodyT.position;
        if (at.y < _bar.LowestFloor - FallLimit)
        {
            Restart("the walker fell under the floor");
            return;
        }

        _state.Position = at;
        _state.Grounded = grounded;
        if (grounded && _state.VerticalSpeed < 0f) _state.VerticalSpeed = -1f;
        _bodyT.rotation = Quaternion.Euler(0f, _state.FacingYaw, 0f);
    }

    /// <summary>The walker's middle back inside the nearest walk area when a step took it out. True if it was.</summary>
    private bool KeepInside()
    {
        var at = _bodyT.position;
        foreach (var area in _bar.Areas)
            if (area.Holds(at.x, at.z)) return false;

        float best = float.MaxValue, x = at.x, z = at.z;
        foreach (var area in _bar.Areas)
        {
            float cx = Mathf.Clamp(at.x, area.XMin, area.XMax), cz = Mathf.Clamp(at.z, area.ZMin, area.ZMax);
            float d = (cx - at.x) * (cx - at.x) + (cz - at.z) * (cz - at.z);
            if (d < best) { best = d; x = cx; z = cz; }
        }
        _bodyT.position = new Vector3(x, at.y, z);
        Physics.SyncTransforms();
        return true;
    }

    /// <summary>Back to the start, as the walk began. Said once each time.</summary>
    private void Restart(string why)
    {
        _restarts++;
        Plugin.Log.LogWarning($"[preview] barwalk: {why} - back to the start ({_restarts} time(s))");
        var start = new Vector3(_bar.StartX, StartFloor() + 0.02f, _bar.StartZ);
        _bodyT.position = start;
        Physics.SyncTransforms();
        _state = TownAvatarState.At(start, _viewYaw);
        _previous = _state;
    }

    /// <summary>Once a second: still this walk's own bar (the hub's guard asks after the connection, ranked and the rest every frame).</summary>
    private void Watch()
    {
        float now = Time.unscaledTime;
        if (now < _nextWatch) return;
        _nextWatch = now + 1f;
        if (SceneManager.GetActiveScene().handle != _sceneHandle) BarWalkSession.AskLeave("the bar is no longer the scene");
    }

    private float _nextWatch;

    // ------------------------------------------------------------------ every late frame: the view

    /// <summary>
    /// The view, after the game's own Update: the look read as their camera reads it (mouse counts
    /// and the right stick, their numbers), then the eyes put where the walker is between its last two
    /// ticks, as their client shows its own avatar.
    /// </summary>
    private void WalkLate()
    {
        if (_controller == null || _settings == null || _camera == null) return;
        Look();
        float interval = _settings.TickInterval;
        PlaceCamera(interval > 0f ? Mathf.Clamp01(_accumulated / interval) : 1f);
    }

    private void Look()
    {
        float yaw = 0f, pitch = 0f;
        if (Application.isFocused)
        {
            var mouse = InputMouse.current;
            if (mouse != null)
            {
                var delta = mouse.delta.ReadValue();
                yaw += delta.x * MouseDegrees;
                pitch += delta.y * MouseDegrees;
            }
            var pad = InputPad.current;
            if (pad != null)
            {
                var stick = pad.rightStick.ReadValue();
                if (stick.magnitude > StickDeadZone)
                {
                    float step = StickDegrees * Time.unscaledDeltaTime;
                    yaw += stick.x * step;
                    pitch += stick.y * step;
                }
            }
        }
        _viewYaw = Mathf.Repeat(_viewYaw + yaw, 360f);
        _pitch = Mathf.Clamp(_pitch - pitch, MinPitch, MaxPitch);
    }

    /// <summary>The eyes over the walker's feet, a little in front of its face, looking where the player looks.</summary>
    private void PlaceCamera(float alpha)
    {
        if (_cameraT == null || _settings == null) return;
        var from = _previous;   // on the stack, as in Simulate: the interop passes them as raw pointers
        var to = _state;
        var shown = TownAvatarState.Lerp(ref from, ref to, alpha);
        float scale = _settings.AvatarScale > 0f ? _settings.AvatarScale : 1f;
        var face = Quaternion.Euler(0f, shown.FacingYaw, 0f) * Vector3.forward;
        var eyes = shown.Position + Vector3.up * (EyeHeight * scale) + face * (EyesForward * scale);
        _cameraT.SetPositionAndRotation(eyes, Quaternion.Euler(_pitch, _viewYaw, 0f));
    }

    /// <summary>
    /// The developers' arrival card: their short black flash and the place's name, which fades. Their
    /// own code builds it; it goes with the bar. The name is the bar's as the lobby shows it.
    /// </summary>
    private void ShowCard()
    {
        try
        {
            TownScreenFade.Flash();
            TownScreenFade.ShowName(_bar.Name);
            _cards++;

            // Their card is made in the scene that is active, which is the bar's by now: should it not
            // be, it is moved there, so it goes with the bar and never outlives the walk.
            var card = TownScreenFade.instance;
            if (card != null && _body != null && card.gameObject.scene.handle != _sceneHandle)
                SceneManager.MoveGameObjectToScene(card.gameObject, _body.scene);
        }
        catch (Exception e)
        {
            if (!_saidCard) Plugin.Log.LogWarning($"[preview] barwalk: the arrival card could not be shown: {Short(e)}");
            _saidCard = true;
        }
    }

    // ------------------------------------------------------------------ the driver's walking

    private Vector2 _drivenMove;
    private float _drivenUntil = -1f;

    /// <summary>The test driver holding a direction, as a held key would (a kit's copy is never focused, so the keys never reach it).</summary>
    private bool Driven(out Vector2 move)
    {
        move = _drivenMove;
        return Time.unscaledTime < _drivenUntil;
    }
}
