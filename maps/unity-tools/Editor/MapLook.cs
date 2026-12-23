// MapLook: the parts of a map's look that every map shares and the game needs (design 1.8, 1.13; maps:hk-lightfix).
//
// 1. EXPOSURE. The map's global Volume owns exposure completely. OwnVolume() writes a Fixed exposure and turns on
//    the override flag of EVERY Exposure parameter, so nothing of the bar's own (Automatic, centre-weighted, limits
//    2.08-4.50 EV) leaks in through a parameter the map left alone. The same goes for the types the bar's volume
//    turns on that change a baked map: the indirect-light multipliers (set neutral), screen-space reflections and
//    screen-space GI (off: they sparkle on wet, normal-mapped stone, and the brief asks for static reflections).
// 2. LIGHT LAYERS. The players, their cards and guns and the props the game spawns render on HDRP's default light
//    layer (the characters' renderingLayerMask is 257 or 265: default, plus layer 3 for the bar's CharLights).
//    ApplyLayers() moves every map renderer to the map's own layer (7) and keeps the default decal layer, so:
//    - lights under Lights/Players touch the players only, never the map's baked surfaces;
//    - the map's other realtime lights touch both (brazier flicker on the players too);
//    - the game's kept key and event lights (default layer) light the players, not the map.
//    Reflection probes get both layers. The lightmapper ignores light layers, so the bake does not change.
// 3. THE PLAYERS' RIG. Lights/Players holds a few realtime, shadowless lights on the players' layer that carry the
//    map's own light to them (a warm key from above the table, fire from the sides, a cold rim from the sky). The
//    players need it: at quality 0 and 3 the game lights dynamic objects with the bar's probe volumes (APV), which a
//    map cannot replace, so the map's light probes reach them only at quality 1 and 2; and at a map's exposure the
//    bar's own light on them is black. The rig is made to dominate, so the two probe systems look alike. The loader
//    keeps this group on at every tier and never gives it shadows.
// 4. THE WAITING VIEW. Anchors/Cam_Waiting: a marker the loader moves the bar's WaitingCamera to (cameras.waiting in
//    the definition). That vcam has no follow or look-at target, so the marker's position AND rotation are the view.
// 5. LIGHTMAPS. Directional (CombinedDirectional) only: the bar's lightmaps are directional, so the game renders every
//    lightmapped renderer with DIRLIGHTMAP_COMBINED and ships no non-directional variant. A non-directional bake is
//    decoded with no direction map: floors go black and surfaces facing -X, -Y and -Z glow (bright rims on every
//    flagstone). The validator refuses it.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace LB8P
{
    public static class MapLook
    {
        /// <summary>The players' light layer: the game's characters, cards, guns and spawned props.</summary>
        public const LightLayerEnum PlayersLayer = LightLayerEnum.LightLayerDefault;
        /// <summary>The map's own light layer: every map renderer is on it (and only it, of the light layers).</summary>
        public const LightLayerEnum MapLayer = LightLayerEnum.LightLayer7;
        /// <summary>renderingLayerMask bits 0-7 are light layers, 8-15 decal layers (bit 8: the default decal layer).</summary>
        public const uint LightBits = 0xFFu, DecalDefault = 1u << 8;
        public const uint MapRenderingMask = (uint)MapLayer | DecalDefault;
        /// <summary>What the game's characters carry (decal default + light default, some also light layer 3).</summary>
        public const uint PlayerRenderingMask = (uint)PlayersLayer | DecalDefault;

        public const string PlayersGroup = "Lights/Players";
        /// <summary>Under the rig: on only where the game lights dynamic objects with probe volumes (quality 0 and 3), to
        /// stand in for the map's light probes, which reach the players only on the legacy-probe levels (1 and 2).
        /// Saved active; the loader switches it with the quality level.</summary>
        public const string ApvOnlyGroup = PlayersGroup + "/ApvOnly";
        public const string WaitingAnchor = "Anchors/Cam_Waiting";
        /// <summary>The template's exposure. Each map sets its own in its recipe (OwnVolume).</summary>
        public const float DefaultEV = 8f;

        // =========================================================================================== 1. exposure
        /// <summary>The map's Volume owns exposure (Fixed, every parameter overridden), sets the indirect multipliers
        /// and turns SSR and SSGI off, each with every parameter overridden. <paramref name="playersIndirect"/> scales the
        /// baked light (the map's probes at quality 1 and 2, the bar's probe volumes at 0 and 3) on the players' layer
        /// only, so a map whose probes are hot at the seats keeps its players readable; the map's own renderers (layer 7)
        /// are never scaled. Returns a one-line summary.</summary>
        public static string OwnVolume(VolumeProfile prof, float ev, float compensation = 0f, float playersIndirect = 1f)
        {
            if (!prof) throw new ArgumentNullException(nameof(prof));
            var ex = Comp<Exposure>(prof);
            ex.mode.value = ExposureMode.Fixed;
            ex.fixedExposure.value = ev;
            ex.compensation.value = compensation;
            // Unused in Fixed mode, but owned too, so switching the mode never brings the bar's back.
            ex.meteringMode.value = MeteringMode.CenterWeighted;
            ex.luminanceSource.value = LuminanceSource.ColorBuffer;
            ex.limitMin.value = ev - 1f;
            ex.limitMax.value = ev + 1f;
            ex.adaptationMode.value = AdaptationMode.Progressive;
            ex.adaptationSpeedDarkToLight.value = 3f;
            ex.adaptationSpeedLightToDark.value = 1f;
            ex.histogramPercentages.value = new Vector2(40f, 90f);
            ex.histogramUseCurveRemapping.value = false;
            OverrideAll(ex);

            var il = Comp<IndirectLightingController>(prof);
            bool scaled = Mathf.Abs(playersIndirect - 1f) > 1e-4f;
            il.indirectDiffuseLightingMultiplier.value = scaled ? playersIndirect : 1f;
            il.indirectDiffuseLightingLayers.value = scaled ? PlayersLayer : LightLayerEnum.Everything;
            il.reflectionLightingMultiplier.value = 1f;
            il.reflectionLightingLayers.value = LightLayerEnum.Everything;
            il.reflectionProbeIntensityMultiplier.value = 1f;
            OverrideAll(il);

            var ssr = Comp<ScreenSpaceReflection>(prof);
            ssr.enabled.value = false;
            ssr.enabledTransparent.value = false;
            OverrideAll(ssr);

            var gi = Comp<GlobalIllumination>(prof);
            gi.enable.value = false;
            OverrideAll(gi);

            EditorUtility.SetDirty(prof);
            return $"volume {prof.name}: exposure Fixed {ev.ToString("0.00", CultureInfo.InvariantCulture)} EV (compensation {compensation:0.00}), " +
                   $"every exposure parameter overridden; indirect diffuse {(scaled ? $"x{playersIndirect:0.###} on the players' layer only" : "x1")}; SSR off; SSGI off";
        }

        /// <summary>The players' indirect multiplier a profile sets (1 when it does not scale the players' layer).</summary>
        public static float PlayersIndirect(VolumeProfile prof) =>
            prof && prof.TryGet<IndirectLightingController>(out var il) && il.active && il.indirectDiffuseLightingMultiplier.overrideState &&
            (!il.indirectDiffuseLightingLayers.overrideState || (il.indirectDiffuseLightingLayers.value & PlayersLayer) != 0)
                ? il.indirectDiffuseLightingMultiplier.value : 1f;

        /// <summary>Whether a profile owns exposure: an active Exposure with every parameter overridden. Null when it
        /// does; otherwise what is missing.</summary>
        public static string ExposureGap(VolumeProfile prof)
        {
            if (!prof) return "the Volume has no profile";
            if (!prof.TryGet<Exposure>(out var ex) || !ex.active) return "the profile has no active Exposure override";
            var missing = ex.parameters.Where(p => !p.overrideState).Select(p => FieldName(ex, p)).ToList();
            return missing.Count == 0 ? null : $"Exposure leaves {missing.Count} parameter(s) to the bar: {string.Join(", ", missing.Take(8))}";
        }

        /// <summary>The Fixed EV a profile sets, or NaN when it is not Fixed.</summary>
        public static float FixedEV(VolumeProfile prof) =>
            prof && prof.TryGet<Exposure>(out var ex) && ex.mode.overrideState && ex.mode.value == ExposureMode.Fixed
                ? ex.fixedExposure.value - (ex.compensation.overrideState ? ex.compensation.value : 0f) : float.NaN;

        static void OverrideAll(VolumeComponent c)
        {
            c.active = true;
            foreach (var p in c.parameters) p.overrideState = true;
        }

        static string FieldName(VolumeComponent c, VolumeParameter p)
        {
            foreach (var f in c.GetType().GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
                if (ReferenceEquals(f.GetValue(c), p)) return f.Name;
            return "?";
        }

        public static T Comp<T>(VolumeProfile p) where T : VolumeComponent
        {
            if (p.TryGet<T>(out var c)) return c;
            c = p.Add<T>(false);
            c.name = typeof(T).Name;
            if (AssetDatabase.Contains(p)) AssetDatabase.AddObjectToAsset(c, p);
            return c;
        }

        /// <summary>The map's global Volume with the highest priority (the one that wins over the bar's).</summary>
        public static Volume MainVolume(Transform root) =>
            root.GetComponentsInChildren<Volume>(true).Where(v => v.isGlobal && !IsEditorOnly(v.transform))
                .OrderByDescending(v => v.priority).FirstOrDefault();

        // =========================================================================================== 2. light layers
        /// <summary>Map renderers to the map's layer (default decal layer kept), map lights to both layers, player
        /// lights to the players' layer without shadows, reflection probes to both. Says what changed.</summary>
        public static string ApplyLayers(Transform root)
        {
            int rn = 0, rAll = 0, ln = 0, pn = 0, probes = 0;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (IsEditorOnly(r.transform)) continue;
                rAll++;
                uint want = (r.renderingLayerMask & ~LightBits & ~DecalDefault) | MapRenderingMask;
                if (r.renderingLayerMask != want) { r.renderingLayerMask = want; EditorUtility.SetDirty(r); rn++; }
            }
            foreach (var hd in root.GetComponentsInChildren<HDAdditionalLightData>(true))
            {
                if (IsEditorOnly(hd.transform)) continue;
                bool player = IsPlayerLight(hd.transform, root);
                var want = player ? PlayersLayer : PlayersLayer | MapLayer;
                if (hd.lightlayersMask != want) { hd.lightlayersMask = want; EditorUtility.SetDirty(hd); }
                if (player)
                {
                    var l = hd.GetComponent<Light>();
                    l.lightmapBakeType = LightmapBakeType.Realtime;
                    l.shadows = LightShadows.None;
                    hd.EnableShadows(false);
                    hd.affectsVolumetric = false;
                    EditorUtility.SetDirty(l);
                    pn++;
                }
                else ln++;
            }
            foreach (var p in root.GetComponentsInChildren<HDAdditionalReflectionData>(true))
            {
                if (IsEditorOnly(p.transform)) continue;
                var want = PlayersLayer | MapLayer;
                if (p.lightLayers != want) { p.lightLayers = want; EditorUtility.SetDirty(p); }
                probes++;
            }
            return $"layers: {rAll} renderer(s) on the map's layer 7 ({rn} changed), {ln} map light(s) on layers default+7, " +
                   $"{pn} player light(s) on the players' layer only (no shadows), {probes} reflection probe(s) on default+7";
        }

        public static bool IsPlayerLight(Transform t, Transform root)
        {
            var g = root.Find(PlayersGroup);
            return g && (t == g || t.IsChildOf(g));
        }

        // =========================================================================================== 3. the players' rig
        /// <summary>A light of the players' rig, created or updated under Lights/Players: realtime, no shadows, on the
        /// players' layer only. Position in map space; for spots and directionals, the light looks at
        /// <paramref name="aim"/> (map space). Intensity: lumens for points and spots, lux for directionals.</summary>
        public static Light PlayerLight(Transform root, string name, LightType type, Vector3 pos, Vector3 aim, Color color,
            float intensity, float range = 6f, float spotAngle = 120f)
        {
            // name may be a path under the rig ("ApvOnly/Ambient"); missing groups are made
            var t = Path(root, PlayersGroup + "/" + name);
            t.localPosition = pos;
            if (type != LightType.Point && (aim - pos).sqrMagnitude > 1e-6f) t.localRotation = Quaternion.LookRotation(aim - pos);
            var l = t.GetComponent<Light>();
            if (!l) l = t.gameObject.AddComponent<Light>();
            var hd = t.GetComponent<HDAdditionalLightData>();
            if (!hd) { hd = t.gameObject.AddComponent<HDAdditionalLightData>(); HDAdditionalLightData.InitDefaultHDAdditionalLightData(hd); }
            l.type = type;
            l.lightmapBakeType = LightmapBakeType.Realtime;
            l.useColorTemperature = false;
            l.color = color;
            if (type != LightType.Directional) l.range = range;
            if (type == LightType.Spot) hd.SetSpotAngle(spotAngle, 60f);
            hd.SetIntensity(intensity, type == LightType.Directional ? LightUnit.Lux : LightUnit.Lumen);
            hd.shapeRadius = type == LightType.Directional ? 0f : 0.25f;
            if (type == LightType.Directional) hd.angularDiameter = 2f;
            l.shadows = LightShadows.None;
            hd.EnableShadows(false);
            hd.affectsVolumetric = false;
            hd.lightlayersMask = PlayersLayer;
            hd.lightDimmer = 1f;
            EditorUtility.SetDirty(l); EditorUtility.SetDirty(hd);
            return l;
        }

        /// <summary>The template's rig, a starting point every map retunes in its recipe: a warm key over the table,
        /// two warm side fills at table height, a cool rim from above, and the APV-only ambient (ApvFill sets it from the
        /// map's own probes after a bake). Values from the Hollow Keep at EV 8.</summary>
        public static void DefaultRig(Transform root)
        {
            var warm = new Color(1f, 0.78f, 0.56f);
            PlayerLight(root, "Key", LightType.Point, new Vector3(0, 3.3f, 0), Vector3.zero, warm, 30000f, 6f);
            PlayerLight(root, "Fill_N", LightType.Point, new Vector3(0, 1.5f, 3.6f), Vector3.zero, warm, 15000f, 8f);
            PlayerLight(root, "Fill_S", LightType.Point, new Vector3(0, 1.5f, -3.6f), Vector3.zero, warm, 15000f, 8f);
            PlayerLight(root, "Rim", LightType.Directional, new Vector3(0, 6f, 0), new Vector3(3f, 2f, 0f), new Color(0.6f, 0.72f, 1f), 250f);
            PlayerLight(root, "ApvOnly/Ambient", LightType.Point, ApvFillPos, Vector3.zero, warm, 8000f, 6f);
            PlayerLight(root, "ApvOnly/Sky", LightType.Directional, new Vector3(0, 6f, 0), new Vector3(0, 0, 0.001f), warm, 300f);
        }

        public static readonly Vector3 ApvFillPos = new Vector3(0, 2.6f, 0);

        /// <summary>What ApvFill sets, reckoned from the probes and not yet written to the lights.</summary>
        public struct Fill
        {
            /// <summary>E/pi the probes give the faces and the tops of the heads, linear, before the players' multiplier.</summary>
            public Color Face, Top;
            /// <summary>The probes' tint, linear, its largest channel 1; and the same as Light.color wants it (gamma).</summary>
            public Color Tint, Field;
            /// <summary>Ambient in lumens, Sky in lux.</summary>
            public float Lumen, Lux;
            /// <summary>The players' multiplier of the Volume, and how bright the fill makes the faces and the tops against what the
            /// probes give them at that multiplier.</summary>
            public float Share, OnFace, OnTop;
        }

        /// <summary>The first maps' fill reckoned the point light's angle to the top of a head and not to the face, so it lit
        /// the faces 1.23 times as bright as meant. Their lamps were set by eye with that, so it stays, by name.</summary>
        const float FaceGain = 1.4f / (2.6f - 1.46f);

        /// <summary>How bright the fill is against the probes it stands in for. Light.color is a gamma field: the first maps
        /// wrote the linear tint into it, which squared the tint (orange players) and dimmed the light with it. Every map's
        /// lamps were set by eye beside that dimmer fill, so its brightness is kept and only the tint is put right: 1 for a
        /// white light, 0.8 to 0.95 for the usual lamplight, 0.6 for a deep orange. Kept against the old formula, that is: a
        /// recipe that raised or lowered the two lights by hand afterwards gets another brightness than it had, and should
        /// set the players' share in its Volume instead (OwnVolume).</summary>
        public static float FillLevel(Color tint) => Lum(tint.linear) / Lum(tint);

        /// <summary>The fill for a map's probes (<paramref name="probe"/>: the light at a point of the world), or null and why.</summary>
        public static Fill? Reckon(Transform root, Func<Vector3, SphericalHarmonicsL2> probe, float share, out string why)
        {
            var dirs = new Vector3[1]; var res = new Color[1];
            Color face = Color.black, avg = Color.black, up = Color.black; float k = 0f;
            var src = root.TransformPoint(ApvFillPos);
            for (int i = 0; i < 8; i++)
            {
                var head = root.TransformPoint(Quaternion.Euler(0, i * 45f, 0) * new Vector3(0, 1.46f, 1.4f));
                var sh = probe(head);
                dirs[0] = (root.TransformPoint(new Vector3(0, 1.46f, 0)) - head).normalized;   // the face, towards the table
                sh.Evaluate(dirs, res);
                face += res[0];
                k += FromFill(head, dirs[0], src);
                dirs[0] = root.up;                                                              // heads, shoulders, the table's props
                sh.Evaluate(dirs, res);
                up += res[0];
                avg += new Color(sh[0, 0], sh[1, 0], sh[2, 0]);                                 // L0: the mean over the sphere
            }
            face /= 8f; avg /= 8f; up /= 8f; k /= 8f;
            avg = new Color(Mathf.Max(0f, avg.r), Mathf.Max(0f, avg.g), Mathf.Max(0f, avg.b));
            float aMax = avg.maxColorComponent;
            why = aMax <= 0f || Lum(face) <= 0f ? "the probes are black at the seats" : null;
            if (why != null) return null;
            var tint = new Color(avg.r / aMax, avg.g / aMax, avg.b / aMax);
            var f = new Fill { Face = face, Top = up, Tint = tint, Field = tint.gamma, Share = share, OnFace = FillLevel(tint) * FaceGain, OnTop = FillLevel(tint) };
            f.Field.a = 1f;
            // the faces: a point over the table; the tops: a directional straight down (E/pi = lux / pi on an upward face)
            f.Lumen = f.OnFace * share * Lum(face) / (Lum(tint) * k) * 4f * Mathf.PI;
            f.Lux = f.OnTop * share * Mathf.PI * Mathf.Max(0f, Lum(up)) / Lum(tint);
            return f;
        }

        /// <summary>E/pi on a face at <paramref name="head"/> looking along <paramref name="dir"/>, from a point light of 1 cd: cos / (pi d^2).</summary>
        static float FromFill(Vector3 head, Vector3 dir, Vector3 src)
        {
            var to = src - head;
            return Mathf.Max(0.05f, Vector3.Dot(dir, to.normalized)) / (Mathf.PI * to.sqrMagnitude);
        }

        /// <summary>The same for the open scene: its baked probes and its Volume's players' multiplier.</summary>
        public static Fill? Reckon(Transform root, out string why)
        {
            var lp = LightmapSettings.lightProbes;
            why = "no baked light probes";
            if (!lp || lp.count == 0) return null;
            var vol = MainVolume(root);
            return Reckon(root, p => { LightProbes.GetInterpolatedProbe(p, null, out var sh); return sh; }, vol ? PlayersIndirect(vol.sharedProfile) : 1f, out why);
        }

        /// <summary>Sets ApvOnly/Ambient and Sky from the map's baked light probes (run after a bake): the probes' light on the
        /// players' faces at the 8 seats (heads 1.46 m up at r 1.4, facing the table), times the Volume's players' multiplier
        /// and OnFace, as a point light over the table that lights the faces alike. Its colour is the probes' average over
        /// all directions (the face direction alone is the fire across the table, too saturated). So the players look alike at
        /// quality 0 and 3 (no map probes there) and at 1 and 2. A recipe does not correct the two lights afterwards; the
        /// validator says so when they are not what this sets (APV_FILL). Says what it set.</summary>
        public static string ApvFill(Transform root)
        {
            var got = Reckon(root, out var why);
            if (got == null) return $"ApvFill: {why}, the fill keeps its value";
            var f = got.Value;
            PlayerLight(root, "ApvOnly/Ambient", LightType.Point, ApvFillPos, Vector3.zero, f.Field, f.Lumen, 6f);
            PlayerLight(root, "ApvOnly/Sky", LightType.Directional, new Vector3(0, 6f, 0), new Vector3(0, 0, 0.001f), f.Field, f.Lux);
            return $"ApvFill: the probes give the faces E/pi ({f.Face.r:0.#}, {f.Face.g:0.#}, {f.Face.b:0.#}) and the tops ({f.Top.r:0.#}, {f.Top.g:0.#}, {f.Top.b:0.#}), " +
                   $"x{f.Share:0.###} on the players' layer; the fill gives the faces x{f.OnFace:0.##} and the tops x{f.OnTop:0.##} of that; ApvOnly/Ambient {f.Lumen:0} lm and ApvOnly/Sky {f.Lux:0} lux, colour ({f.Field.r:0.00}, {f.Field.g:0.00}, {f.Field.b:0.00})";
        }

        /// <summary>What is wrong with the two fill lights against the probes of the open scene: (error?, text), or null.
        /// More colour than the probes have is an error: the light was set by older tools, or before the last bake. Less
        /// colour or another brightness may be meant, so that is a warning.</summary>
        static (bool Error, string What)? FillFault(Transform root)
        {
            var got = Reckon(root, out _);
            if (got == null) return null;
            var f = got.Value;
            foreach (var (name, want) in new[] { ("Ambient", f.Lumen), ("Sky", f.Lux) })
            {
                var t = root.Find(ApvOnlyGroup + "/" + name);
                var l = t ? t.GetComponent<Light>() : null;
                var hd = t ? t.GetComponent<HDAdditionalLightData>() : null;
                if (!l || !hd) return (false, $"{ApvOnlyGroup}/{name} is missing: at quality 0 and 3 the players get no light from the room's probes. Use MapLook.ApvFill");
                var c = l.color.linear; float m = Mathf.Max(c.maxColorComponent, 1e-4f), have = Lum(c) * hd.intensity, should = Lum(f.Tint) * want;
                float dr = c.r / m - f.Tint.r, dg = c.g / m - f.Tint.g, db = c.b / m - f.Tint.b, low = Mathf.Min(dr, Mathf.Min(dg, db)), high = Mathf.Max(dr, Mathf.Max(dg, db));
                string said = $"{name} is ({l.color.r:0.00}, {l.color.g:0.00}, {l.color.b:0.00}) at {hd.intensity:0}; the probes call for ({f.Field.r:0.00}, {f.Field.g:0.00}, {f.Field.b:0.00}) at {want:0}";
                if (low < -0.05f) return (true, said + ". The players come out more coloured than the room: run MapLook.ApvFill again (MapLook.RefillBatch does it without a bake)");
                if (high > 0.05f || Mathf.Abs(have / Mathf.Max(should, 1e-4f) - 1f) > 0.1f)
                    return (false, said + ". If a recipe corrects the light after MapLook.ApvFill, take that out: ApvFill writes the true colour");
            }
            return null;
        }

        /// <summary>Batchmode: -executeMethod LB8P.MapLook.RefillBatch -maps &lt;id,id|all&gt;. Opens each scene, runs ApvFill on the
        /// probes it has and saves it. No bake, no graphics card.</summary>
        public static void RefillBatch() => Cli.Run("refill", () =>
        {
            bool ok = true;
            foreach (var id in MapValidate.Ids(Cli.Arg("maps")))
            {
                var def = MapDef.Load(id);
                var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(def.Scene, UnityEditor.SceneManagement.OpenSceneMode.Single);
                var root = scene.GetRootGameObjects().First(g => g.name == def.Root).transform;
                Debug.Log($"[refill] {id}: {ApvFill(root)}");
                var left = FillFault(root);
                if (left != null || !LightmapSettings.lightProbes) { Debug.LogError($"[refill] {id}: {(left != null ? left.Value.What : "no baked light probes")}"); ok = false; continue; }
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
                ok &= UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            }
            return ok;
        });

        /// <summary>The fill against made-up probes: whatever the probes' tint, the light that leaves the lamp has it (Unity
        /// turns Light.color into linear), and it is as bright on the faces as before the tint was put right.</summary>
        public static bool SelfTest()
        {
            var go = new GameObject("SelfTestRoot") { hideFlags = HideFlags.HideAndDontSave };
            bool ok = true;
            try
            {
                foreach (var (name, tint) in new[] { ("white", Color.white), ("lamplight", new Color(1f, 0.6f, 0.36f)), ("deep orange", new Color(1f, 0.34f, 0.11f)), ("moonlight", new Color(0.5f, 0.7f, 1f)) })
                {
                    var sh = new SphericalHarmonicsL2();
                    sh.AddAmbientLight(tint * 40f);
                    sh.AddDirectionalLight(Vector3.up, tint, 60f);
                    var f = Reckon(go.transform, p => sh, 0.6f, out var why);
                    if (f == null) { Debug.LogError($"[selftest] fill, {name}: {why}"); ok = false; continue; }
                    PlayerLight(go.transform, "ApvOnly/Ambient", LightType.Point, ApvFillPos, Vector3.zero, f.Value.Field, f.Value.Lumen);
                    var l = go.transform.Find(ApvOnlyGroup + "/Ambient").GetComponent<Light>();
                    var c = l.color.linear;
                    float off = Mathf.Max(Mathf.Abs(c.r - tint.r), Mathf.Max(Mathf.Abs(c.g - tint.g), Mathf.Abs(c.b - tint.b)));
                    // What the first tools set, from their own formula: the linear tint in the gamma field, and the point light's
                    // angle taken to the top of the head. The light on a face must be as strong as then.
                    var head = new Vector3(0, 1.46f, 1.4f);
                    float d2 = (ApvFillPos - head).sqrMagnitude, cosTop = (ApvFillPos.y - head.y) / Mathf.Sqrt(d2);
                    float first = 0.6f * Lum(f.Value.Face) / (Lum(tint) * cosTop / (Mathf.PI * d2)) * 4f * Mathf.PI;
                    float times = Lum(c) * f.Value.Lumen / (Lum(tint.linear) * first);
                    bool good = off < 0.01f && Mathf.Abs(times - 1f) < 0.01f;
                    Debug.Log($"[selftest] fill, {name}: colour off by {off:0.000}, brightness x{times:0.000} of the first tools': {(good ? "good" : "WRONG")}");
                    ok &= good;
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
            return ok;
        }

        static float Lum(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        // =========================================================================================== 4. the waiting view
        /// <summary>Anchors/Cam_Waiting at a map-space pose looking at <paramref name="lookAt"/> (created or moved).</summary>
        public static Transform WaitingMarker(Transform root, Vector3 pos, Vector3 lookAt)
        {
            var anchors = root.Find("Anchors");
            if (!anchors) anchors = NewChild(root, "Anchors");
            var t = anchors.Find("Cam_Waiting");
            if (!t) t = NewChild(anchors, "Cam_Waiting");
            t.localPosition = pos;
            t.localRotation = Quaternion.LookRotation(lookAt - pos);
            EditorUtility.SetDirty(t);
            return t;
        }

        // =========================================================================================== 5. checks (the validator's)
        /// <summary>The look rules as validator issues: (error?, code, where, what).</summary>
        public static List<(bool Error, string Code, string Where, string What)> Check(Transform root, bool postBake)
        {
            var list = new List<(bool, string, string, string)>();
            var vol = MainVolume(root);
            string gap = vol ? ExposureGap(vol.sharedProfile) : "the map has no global Volume";
            if (gap != null) list.Add((true, "EXPOSURE", vol ? MapValidate.PathOf(vol.transform, root) : root.name,
                $"the map's Volume must own exposure ({gap}); the bar's automatic exposure and its 2.08-4.50 EV limits would apply. Use MapLook.OwnVolume"));

            int wrong = 0; string first = null;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (IsEditorOnly(r.transform)) continue;
                if ((r.renderingLayerMask & LightBits) != (uint)MapLayer) { wrong++; first ??= MapValidate.PathOf(r.transform, root); }
            }
            if (wrong > 0) list.Add((true, "LIGHT_LAYERS", first, $"{wrong} renderer(s) are not on the map's light layer 7 alone: the players' lights would light them. Use MapLook.ApplyLayers"));

            var players = root.GetComponentsInChildren<HDAdditionalLightData>(true).Where(h => !IsEditorOnly(h.transform) && IsPlayerLight(h.transform, root)).ToList();
            if (players.Count == 0)
                list.Add((false, "PLAYER_LIGHTS", root.name, $"no lights under {PlayersGroup}: at quality 0 and 3 the players get only the bar's light, black at a map's exposure"));
            foreach (var h in players)
            {
                var l = h.GetComponent<Light>();
                string where = MapValidate.PathOf(h.transform, root);
                if (h.lightlayersMask != PlayersLayer) list.Add((true, "PLAYER_LIGHTS", where, $"a player light must be on the players' layer only (is {h.lightlayersMask})"));
                if (l.shadows != LightShadows.None) list.Add((true, "PLAYER_LIGHTS", where, "a player light must not cast shadows"));
                if (l.lightmapBakeType != LightmapBakeType.Realtime) list.Add((true, "PLAYER_LIGHTS", where, "a player light must be realtime"));
            }
            if (players.Count > 6) list.Add((true, "PLAYER_LIGHTS", root.name, $"{players.Count} player lights (max 6)"));

            foreach (var h in root.GetComponentsInChildren<HDAdditionalLightData>(true).Where(h => !IsEditorOnly(h.transform) && !IsPlayerLight(h.transform, root)))
                if ((h.lightlayersMask & MapLayer) == 0)
                    list.Add((true, "LIGHT_LAYERS", MapValidate.PathOf(h.transform, root), "a map light must include the map's layer 7, or it lights nothing of the map"));
            foreach (var p in root.GetComponentsInChildren<HDAdditionalReflectionData>(true).Where(p => !IsEditorOnly(p.transform)))
                if ((p.lightLayers & MapLayer) == 0)
                    list.Add((true, "LIGHT_LAYERS", MapValidate.PathOf(p.transform, root), "a reflection probe must include the map's layer 7"));

            if (postBake)
            {
                if (players.Count > 0 && FillFault(root) is (bool, string) fill) list.Add((fill.Item1, "APV_FILL", ApvOnlyGroup, fill.Item2));
                var lms = LightmapSettings.lightmaps;
                if (lms.Length > 0 && (LightmapSettings.lightmapsMode != LightmapsMode.CombinedDirectional || lms.Any(m => !m.lightmapDir)))
                    list.Add((true, "LIGHTMAP_MODE", root.name, "the lightmaps must be directional (CombinedDirectional): the game renders them with DIRLIGHTMAP_COMBINED only, and a non-directional bake turns floors black and lights -X/-Y/-Z faces"));
            }
            if (Lightmapping.TryGetLightingSettings(out var ls) && ls && ls.bakedGI && ls.directionalityMode != LightmapsMode.CombinedDirectional)
                list.Add((true, "LIGHTMAP_MODE", ls.name, "the lighting settings bake non-directional lightmaps; the game needs CombinedDirectional"));
            return list;
        }

        // =========================================================================================== helpers
        public static bool IsEditorOnly(Transform t)
        {
            for (var p = t; p; p = p.parent) if (p.CompareTag("EditorOnly")) return true;
            return false;
        }

        static Transform NewChild(Transform parent, string name)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            return g.transform;
        }

        /// <summary>The transform at a path under root, made (with any missing parents) when absent.</summary>
        static Transform Path(Transform root, string path)
        {
            var cur = root;
            foreach (var part in path.Split('/'))
            {
                var c = cur.Find(part);
                if (!c) c = NewChild(cur, part);
                cur = c;
            }
            return cur;
        }
    }
}
