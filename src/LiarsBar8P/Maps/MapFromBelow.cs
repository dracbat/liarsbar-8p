using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace LiarsBar8P.Maps;

/// <summary>
/// One weak lamp low under the table, at the lowest quality level only. The lamps of a map's players' rig all hang
/// above the table. Where the game reckons bounced light (quality 1 to 3) that is enough; at quality 0 nothing comes
/// back from the table and the floor, so muzzles, chins and throats sank into black (the fox in four maps: forehead 183
/// to 206 of 255, chin 12 to 27). The lamp gives a chin <see cref="Share"/> of what the rig gives a face, in the colour
/// of the map's own fill, so it suits a dim map and a bright one alike. On the players' layer only, without shadows,
/// like the lamp it is copied from. A map that brings its own lamp from below (<c>ApvOnly/Bounce</c>, the Twin-Sun
/// Cantina) keeps that instead. Goes with the map's scene.
/// </summary>
internal static class MapFromBelow
{
    /// <summary>What the lamp gives a chin, as a share of what the rig gives a face.</summary>
    internal const float Share = 0.14f;

    private const string Own = "Bounce", Mine = "FromBelow";
    private const float HalfRoot = 0.70710678f;
    private const int Seats = 8;

    /// <summary>In map space: over the middle of the floor; a face at a seat looks at the table, a chin looks down and forward.</summary>
    private static readonly Vector3 Lamp = new(0f, 0.3f, 0f);
    private static Vector3 At(int seat, float r, float y) => new(r * MathF.Sin(MathF.PI / 4f * seat), y, r * MathF.Cos(MathF.PI / 4f * seat));

    /// <summary>Puts the lamp there, or out. Says what it did, or nothing where there is nothing to say.</summary>
    internal static string Apply(Transform root, Transform rig, Transform fill, bool wanted)
    {
        try
        {
            if (fill == null) return "";
            if (fill.Find(Own) != null) return wanted ? ", its own lamp from below" : "";
            var mine = fill.Find(Mine);
            if (!wanted)
            {
                if (mine != null) mine.gameObject.SetActive(false);
                return "";
            }
            if (mine == null)
            {
                var like = fill.Find("Ambient");
                if (like == null) return ", no lamp from below (no Ambient to copy)";
                var made = UnityEngine.Object.Instantiate(like.gameObject, fill);
                made.name = Mine;
                mine = made.transform;
            }
            mine.position = root.TransformPoint(Lamp);
            var light = mine.GetComponent<Light>();
            var hd = mine.GetComponent<HDAdditionalLightData>();
            if (light == null || hd == null) return ", no lamp from below (the copy has no light)";
            float face = Face(root, rig), candela = Candela(face, light.range, Bright(light.color));
            hd.SetIntensity(candela, LightUnit.Candela);
            light.enabled = true;
            mine.gameObject.SetActive(true);
            return $", a lamp from below {candela:F0} cd for faces at {face:F0} lux";
        }
        catch (Exception e)
        {
            return $", no lamp from below ({e.GetType().Name}: {e.Message})";
        }
    }

    /// <summary>What the rig gives a face, the mean of the eight seats.</summary>
    private static float Face(Transform root, Transform rig)
    {
        float sum = 0f;
        foreach (var l in rig.GetComponentsInChildren<Light>(true)) // the map is not active yet when its tier is first set
        {
            if (l == null || !l.enabled || !l.gameObject.activeSelf || l.name == Mine) continue;
            bool sun = l.type == LightType.Directional;
            var at = root.InverseTransformPoint(l.transform.position);
            var way = root.InverseTransformDirection(l.transform.forward);
            float lux = 0f;
            for (int s = 0; s < Seats; s++)
            {
                var out_ = At(s, 1f, 0f);
                lux += Lux(sun, l.intensity, l.range, at, way, At(s, 1.4f, 1.46f), new Vector3(-out_.x, 0f, -out_.z));
            }
            sum += lux / Seats * Bright(l.color);
        }
        return sum;
    }

    /// <summary>How strong the lamp must be for that.</summary>
    internal static float Candela(float face, float range, float bright)
    {
        float one = Lux(false, 1f, range, Lamp, default, At(0, 1.3f, 1.36f), new Vector3(0f, -HalfRoot, -HalfRoot)) * bright;
        return one > 1e-5f ? Share * face / one : 0f;
    }

    /// <summary>What one lamp gives a spot that looks along <paramref name="n"/>. HDRP keeps candela in Light.intensity for points
    /// and spots, lux for directionals, and lets a lamp run out softly at its range.</summary>
    internal static float Lux(bool sun, float intensity, float range, Vector3 at, Vector3 way, Vector3 p, Vector3 n)
    {
        if (sun) return intensity * MathF.Max(0f, -(way.x * n.x + way.y * n.y + way.z * n.z));
        float x = at.x - p.x, y = at.y - p.y, z = at.z - p.z, far2 = x * x + y * y + z * z, far = MathF.Sqrt(far2);
        if (far < 1e-3f || range <= 0f || far >= range) return 0f;
        float q = far2 / (range * range), soft = 1f - q * q;
        return intensity / MathF.Max(far2, 0.0625f) * soft * soft * MathF.Max(0f, (x * n.x + y * n.y + z * n.z) / far);
    }

    /// <summary>A light's colour as brightness (its colour is kept as the screen shows it, the light is reckoned linear).</summary>
    internal static float Bright(Color c) => 0.2126f * Linear(c.r) + 0.7152f * Linear(c.g) + 0.0722f * Linear(c.b);
    private static float Linear(float v) => v <= 0.04045f ? v / 12.92f : MathF.Pow((v + 0.055f) / 1.055f, 2.4f);
}
