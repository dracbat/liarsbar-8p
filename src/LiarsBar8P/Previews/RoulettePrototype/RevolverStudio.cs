using System;
using System.Runtime.CompilerServices;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace LiarsBar8P;

/// <summary>
/// Where the old revolver table's characters are filmed: a camera and three lights of the mod's own,
/// far above the main menu's scene, and the picture they make, which the preview's window shows.
///
/// <b>Why a picture.</b> The window covers the menu with its dark backing (it is what keeps the
/// menu's buttons from being clicked underneath), so nothing the menu's own camera draws can be
/// seen. A camera of the preview's own draws into a texture instead, and the window shows that like
/// any other picture. It draws only while the preview is open, at the size it is shown.
///
/// <b>Why up there.</b> The menu's scene sits far from the origin (its own camera around 260 m up,
/// the wardrobe's around 820 m up), and the game's fog lies on the ground (up to 50 m). 2.5 km up,
/// the menu's cameras cannot see the characters (they look level or down), the characters' lights
/// reach nothing of the menu's, and no fog falls between the camera and them. The game's own look is
/// kept: the camera takes the menu's global volumes (its exposure, which adapts as the game's does,
/// its bloom and grading), like the wardrobe's camera, which also draws into a texture.
///
/// <b>The lights</b> are HDRP's own kind, made the way HDRP makes them (<c>AddHDLight</c>): a warm key
/// light from the front left with shadows, a cool fill from the right and a rim light from behind,
/// all riding with the camera as it turns, so the character is always lit from where it is seen.
/// Their strength is set for the light that should fall on the character (in lux), whatever the
/// character's size, and the exposure does the rest.
///
/// Everything HDRP is named here only, so a change there costs only this preview, which then says
/// why it cannot open.
/// </summary>
internal sealed class RevolverStudio
{
    /// <summary>The stage: well clear of the menu's scene, its cameras and its fog.</summary>
    internal static readonly Vector3 Place = new(0f, 2500f, 0f);

    private const float FieldOfView = 30f;
    private const float Margin = 1.18f;
    private const float MaxSide = 2048f;

    // Light on the character, in lux, and where each light stands, in the character's size from its middle
    // (x to its right as the camera sees it, y up, z towards the camera).
    private const float KeyLux = 45f, FillLux = 14f, RimLux = 35f;
    private static readonly Vector3 KeyAt = new(-1.6f, 1.7f, 2.0f);
    private static readonly Vector3 FillAt = new(2.0f, 0.6f, 1.8f);
    private static readonly Vector3 RimAt = new(0.8f, 2.0f, -2.2f);
    private static readonly Color KeyColour = new(1f, 0.87f, 0.72f, 1f);
    private static readonly Color FillColour = new(0.78f, 0.85f, 1f, 1f);
    private static readonly Color RimColour = new(1f, 0.8f, 0.62f, 1f);

    /// <summary>The camera's clear colour (HDR): a near black with the bar's warmth.</summary>
    private static readonly Color Backdrop = new(0.02f, 0.016f, 0.012f, 1f);

    private const string HdImage = "Unity.RenderPipelines.HighDefinition.Runtime.dll";
    private const string HdSpace = "UnityEngine.Rendering.HighDefinition";

    private readonly Transform _orbit;
    private readonly Camera _camera;
    private readonly (Transform Place, HDAdditionalLightData Light, float Lux, Vector3 At)[] _lights;
    private RenderTexture _texture;
    private float _lightScale = 1f;
    private float _radius = 1f;

    /// <summary>The picture, once it has a size, or null.</summary>
    internal RenderTexture Texture => _texture;

    /// <summary>How the picture is made, for the driver.</summary>
    internal string Describe() =>
        $"view {(_texture != null ? $"{_texture.width}x{_texture.height}" : "not yet")}, camera {(_camera != null && _camera.enabled ? "drawing" : "off")}, " +
        $"lights x{_lightScale:0.00}";

    private RevolverStudio(Transform orbit, Camera camera, (Transform, HDAdditionalLightData, float, Vector3)[] lights)
    {
        _orbit = orbit;
        _camera = camera;
        _lights = lights;
    }

    /// <summary>
    /// HDRP's camera and light classes are the game's, found by name before any type of the interop's
    /// for them is touched. Throws, or says why not, when they are not.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static string Probe()
    {
        foreach (string name in new[] { "HDAdditionalCameraData", "HDAdditionalLightData", "GameObjectExtension" })
            if (IL2CPP.GetIl2CppClass(HdImage, HdSpace, name) == IntPtr.Zero) return $"the game's HDRP has no {name}";
        if (Il2CppType.Of<HDAdditionalCameraData>() == null || Il2CppType.Of<HDAdditionalLightData>() == null)
            return "the interop's HDRP camera and light types are not the game's";
        return null;
    }

    /// <summary>
    /// The camera and the lights, under <paramref name="stage"/>, which must be switched off while
    /// they are made. The camera draws nothing until <see cref="Fit"/> gives it its picture.
    /// </summary>
    internal static RevolverStudio Make(Transform stage, out string why)
    {
        why = null;
        var orbit = new GameObject("orbit").transform;
        orbit.SetParent(stage, false);

        var eye = new GameObject("camera");
        eye.transform.SetParent(orbit, false);
        var camera = eye.AddComponent<Camera>();
        camera.enabled = false;   // nothing on the screen: it draws only into its picture, once it has one
        camera.fieldOfView = FieldOfView;
        camera.nearClipPlane = 0.05f;
        camera.farClipPlane = 60f;
        camera.depth = -50f;
        camera.useOcclusionCulling = false;   // the menu's baked culling knows nothing of up here
        camera.allowMSAA = false;

        try
        {
            var hd = eye.AddComponent<HDAdditionalCameraData>();
            hd.clearColorMode = HDAdditionalCameraData.ClearColorMode.Color;
            hd.backgroundColorHDR = Backdrop;
            hd.antialiasing = HDAdditionalCameraData.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        }
        catch (Exception e)
        {
            // HDRP draws it with its defaults then: the same picture on the sky's backdrop, without the smoothing.
            Plugin.Log.LogWarning($"[preview] rouletteproto: the camera keeps HDRP's own settings: {e.GetType().Name}: {e.Message}");
        }

        var key = Light("key light", orbit, HDLightTypeAndShape.ConeSpot, KeyColour, shadows: true, out string keyWhy);
        if (key.Light == null)
        {
            why = $"its light could not be made ({keyWhy})";
            return null;
        }
        var fill = Light("fill light", orbit, HDLightTypeAndShape.Point, FillColour, shadows: false, out _);
        var rim = Light("rim light", orbit, HDLightTypeAndShape.Point, RimColour, shadows: false, out _);

        var lights = new (Transform, HDAdditionalLightData, float, Vector3)[]
        {
            (key.Place, key.Light, KeyLux, KeyAt),
            (fill.Place, fill.Light, FillLux, FillAt),
            (rim.Place, rim.Light, RimLux, RimAt),
        };
        return new RevolverStudio(orbit, camera, lights);
    }

    private static (Transform Place, HDAdditionalLightData Light) Light(string name, Transform orbit, HDLightTypeAndShape kind,
                                                                     Color colour, bool shadows, out string why)
    {
        why = null;
        var go = new GameObject(name);
        go.transform.SetParent(orbit, false);
        try
        {
            var light = GameObjectExtension.AddHDLight(go, kind);
            light.EnableColorTemperature(false);
            light.SetColor(colour, -1f);
            if (kind == HDLightTypeAndShape.ConeSpot) light.SetSpotAngle(70f, 55f);
            light.EnableShadows(shadows);
            return (go.transform, light);
        }
        catch (Exception e)
        {
            why = $"{e.GetType().Name}: {e.Message}";
            Plugin.Log.LogWarning($"[preview] rouletteproto: its {name} could not be made: {why}");
            UnityEngine.Object.Destroy(go);
            return (null, null);
        }
    }

    /// <summary>
    /// The picture at <paramref name="width"/> x <paramref name="height"/> screen pixels (kept within
    /// a sensible size), made again only when that changes. True when the camera draws into it.
    /// </summary>
    internal bool Fit(int width, int height)
    {
        if (_camera == null || width < 16 || height < 16) return false;
        float shrink = Mathf.Min(1f, MaxSide / Mathf.Max(width, height));
        width = Mathf.Max(16, Mathf.RoundToInt(width * shrink));
        height = Mathf.Max(16, Mathf.RoundToInt(height * shrink));
        if (_texture != null && _texture.width == width && _texture.height == height) return _camera.enabled;

        var old = _texture;
        // As the game's own wardrobe makes its picture: colour and a 24-bit depth buffer.
        var texture = new RenderTexture(width, height, 24)
        {
            name = "LB8P_RevolverView",
            hideFlags = HideFlags.HideAndDontSave,
        };
        texture.Create();
        _camera.targetTexture = texture;
        _texture = texture;
        if (old != null) Drop(old);
        _camera.enabled = true;
        return true;
    }

    /// <summary>
    /// The camera on the character: turned <paramref name="yaw"/> degrees round it, taking in a box
    /// <paramref name="extents"/> about <paramref name="centre"/>, <paramref name="zoom"/> times as far.
    /// The lights go round with it.
    /// </summary>
    internal void Aim(Vector3 centre, Vector3 extents, float yaw, float zoom)
    {
        if (_orbit == null || _camera == null) return;
        float aspect = _texture != null && _texture.height > 0 ? (float)_texture.width / _texture.height : 1.5f;
        float high = Mathf.Max(0.2f, extents.y) * Margin;
        float wide = Mathf.Max(0.2f, Mathf.Max(extents.x, extents.z)) * Margin;
        float tanV = Mathf.Tan(FieldOfView * 0.5f * Mathf.Deg2Rad);
        float tanH = tanV * Mathf.Max(0.2f, aspect);
        float distance = (Mathf.Max(high / tanV, wide / tanH) + wide) * Mathf.Clamp(zoom, 0.4f, 2.5f);

        _orbit.position = centre;
        _orbit.rotation = Quaternion.Euler(0f, yaw, 0f);
        var eye = _camera.transform;
        eye.localPosition = new Vector3(0f, high * 0.12f, distance);
        eye.LookAt(centre);
        _camera.farClipPlane = distance + wide * 4f + 10f;

        // The lights ride on the orbit, so they turn with it; they are placed again only for a character of another size.
        float radius = Mathf.Max(high, wide);
        if (!_placed || Mathf.Abs(radius - _radius) > 0.001f)
        {
            _radius = radius;
            _placed = true;
            PlaceLights(centre);
        }
    }

    private bool _placed;

    private void PlaceLights(Vector3 centre)
    {
        foreach (var (place, light, lux, at) in _lights)
        {
            if (place == null || light == null) continue;
            var local = at * _radius;
            place.localPosition = local;
            place.LookAt(centre);
            float distance = local.magnitude;
            try
            {
                // Candela for this much light at this distance: lux is candela over the distance squared.
                light.SetIntensity(lux * _lightScale * distance * distance, LightUnit.Candela);
                light.SetRange(distance * 3f);
            }
            catch (Exception e) { Plugin.Log.LogWarning($"[preview] rouletteproto: a light could not be set: {e.Message}"); }
        }
    }

    /// <summary>All three lights <paramref name="scale"/> times their usual strength (the driver's, for tuning).</summary>
    internal void Brightness(float scale, Vector3 centre)
    {
        _lightScale = Mathf.Clamp(scale, 0.05f, 20f);
        PlaceLights(centre);
    }

    internal float LightScale => _lightScale;

    /// <summary>The picture released; the camera and lights go with the stage.</summary>
    internal void Dispose()
    {
        try
        {
            if (_camera != null)
            {
                _camera.enabled = false;
                _camera.targetTexture = null;
            }
        }
        catch { /* gone with its scene */ }
        var texture = _texture;
        _texture = null;
        if (texture != null) Drop(texture);
    }

    private static void Drop(RenderTexture texture)
    {
        try
        {
            texture.Release();
            UnityEngine.Object.Destroy(texture);
        }
        catch (Exception e) { Plugin.Log.LogWarning($"[preview] rouletteproto: its picture could not be put away: {e.Message}"); }
    }
}
