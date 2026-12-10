using System;
using System.Runtime.CompilerServices;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LiarsBar8P;

/// <summary>
/// FULLY LOADED as a second line of the main menu's neon sign, under BAR, where the mod's own
/// picture has it.
///
/// Since the Season 6 update the menu's logo is a neon sign made of pictures: the game's
/// NeonSignFlicker swaps the logo's sprite between lit, flaring and unlit frames in time with the
/// sign's buzz, and fades the logo with them. Its lettering is drawn art, not a font, so the line is
/// in neon letters of the mod's own made to the sign's measure (<see cref="NeonLetters"/>), drawn
/// once a session. If they cannot be drawn, the line is the menu's own face, Oswald Regular, drawn
/// as the sign's letters are, in glass tubes, pale where lit and glowing red, by a material made
/// from that font's own. Either way it hangs from the logo itself: it scales, fades and hides with
/// it, and is drawn just after it, before the buttons. Nothing of the game's art is copied or changed.
///
/// It flickers with the sign, so the two read as one sign on one supply, but never fainter than
/// can still be read (<see cref="LateTick"/>); in the sign's dark moments the neon letters turn to
/// unlit glass as the sign's own do. If reading the sign fails, the line just stays lit.
///
/// No logo, or a logo whose art is no longer the sign this was laid out on (a game update), and
/// there is no line: the version tag stays at the top of the menu instead (<see cref="VersionTag"/>).
/// Only with the mod on: never in <see cref="ModTicker"/>'s off or bare modes.
/// </summary>
internal static class LogoMark
{
    internal const string Name = "LB8P_LogoMark";
    private const string LogoName = "Logo";

    // What the sign was when this was laid out: 1024x1024 frames named title_000NN.
    private const string ArtPrefix = "title_";
    private const float ArtSize = 1024f;
    private static readonly string[] SignParts = { "NeonSignFlicker", "UISpriteAnimation" };

    // In the logo box's own units at its shipped 500x500, from the middle of its bottom edge:
    // centred under BAR, which leans right of the box's middle, inside the sign's red glow, and
    // clear of ENTER THE BAR below it. All of it scales with the box.
    private const float BoxHigh = 500f;
    private static readonly Vector2 At = new(18f, 74f), Size = new(250f, 44f);
    private const float FontSize = 34f, Spacing = 8f;

    // The neon letters: their caps this tall, about two fifths of BAR's, and their middle here, a
    // little lower than the words so the gap under BAR is close to the sign's own between its lines.
    private static readonly Vector2 TubesAt = new(18f, 63f);
    private const float TubesHigh = 48f;
    private const string TubesLabel = "neon letters";   // for the developer test switch (LIARSBAR8P_FAIL)

    // The sign's light at or above this is a flare (it rests at 0.8): for the test driver's pictures.
    private const float Flaring = 0.92f;

    // The sign's own resting alpha, and the faintest the line goes when the tubes dip or go dark.
    private const float Lit = 0.8f, Floor = 0.35f;
    private static readonly Color Ink = new(1f, 0.9f, 0.9f, 1f);

    // The sign's tubes: each letter its outline in pale glass, the sign's red glowing round it and
    // showing through inside. The red measured from the sign's art, the rest matched by eye.
    private static readonly Color Tube = new(1f, 0.82f, 0.82f, 1f);
    private static readonly Color Red = new(1f, 0.165f, 0.16f, 1f);

    // The light the tubes throw on the wall round the words, which a font's own glow is too small
    // to give at this size: a soft oval of the sign's red, made here, this much past the words.
    private static readonly Vector2 HaloPad = new(30f, 15f);
    private const float HaloAlpha = 0.3f;
    private const string RegularFace = "Fonts & Materials/Oswald Regular SDF";
    private const string BoldFace = "Fonts & Materials/Oswald Bold SDF";

    private static GameObject _banner;
    private static TextMeshProUGUI _words;
    private static RawImage _tubes;
    private static Texture2D _tubesLit, _tubesDark;
    private static bool _showingDark;
    private static Rect _ink;   // where the neon letters' caps are in their picture, in its pixels
    private static Image _logo, _halo;
    private static Sprite _unlit, _glow;
    private static Material _neon;
    private static IntPtr _on, _refusedOn, _neonFor;
    private static float _placedFor = -1f;
    private static bool _follow = true, _saidMissing, _saidArt, _saidGlow, _saidTubes;
    private static string _sign;

    // How the line has followed the sign since the test driver last asked (Describe).
    private static float _lowest = 2f, _highest = -1f;
    private static int _frames, _dark;
    private static readonly Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Vector3> _corners = new(4);

    /// <summary>The line is under the logo of the main menu showing now.</summary>
    internal static bool Up => _banner != null && _on != IntPtr.Zero && FullyLoadedSwitch.Menu() is { } menu && menu.Pointer == _on;

    /// <summary>The line itself, for a line of the version to go under when the menu has no version of its own.</summary>
    internal static RectTransform Banner => Up ? _banner.GetComponent<RectTransform>() : null;

    /// <summary>For the test driver: the sign this frame, "lit", "dark" or "flare", while the line follows it.</summary>
    internal static string Sign => Up && _follow ? _sign : null;

    /// <summary>From <see cref="ModTicker"/>.</summary>
    internal static void Tick()
    {
        var menu = FullyLoadedSwitch.Menu();
        if (menu == null) return;

        if (_banner == null || _on != menu.Pointer)
        {
            if (_refusedOn == menu.Pointer) return;   // this menu has no logo to go under: not again every tick
            _refusedOn = menu.Pointer;                // nor if making the line throws
            Build(menu);
            if (_banner == null) return;
            _refusedOn = IntPtr.Zero;
        }

        Place();
        if (!_follow) Light(Lit);
    }

    private static void Build(Transform menu)
    {
        _banner = null;
        _words = null;
        _tubes = null;
        _halo = null;
        _logo = null;
        _unlit = null;
        _on = IntPtr.Zero;
        _placedFor = -1f;

        var logo = FindLogo(menu);
        var image = logo != null ? logo.GetComponent<Image>() : null;
        if (image == null)
        {
            if (!_saidMissing) Plugin.Log.LogWarning("[logo] no logo found - the tag stays at the top");
            _saidMissing = true;
            return;
        }

        // A sign laid out differently would have the words over its own art: the tag instead, until
        // the place has been checked against the new art.
        if (!LooksLikeTheSign(image.sprite))
        {
            if (!_saidArt)
                Plugin.Log.LogWarning($"[logo] the logo's art has changed ('{(image.sprite != null ? image.sprite.name : "none")}') - " +
                                      "the line under it is left out and the tag stays at the top; check its place");
            _saidArt = true;
            return;
        }

        var root = Part(Name, logo);
        string drawn;
        try { drawn = Make(root); }
        catch
        {
            UnityEngine.Object.Destroy(root.gameObject);   // never half a line under the sign
            throw;
        }
        if (drawn == null)
        {
            UnityEngine.Object.Destroy(root.gameObject);   // nothing to draw it in yet: the tag covers it
            return;
        }

        _logo = image;
        Light(Lit);
        _unlit = UnlitFrame(logo);
        _on = menu.Pointer;
        Place();
        Plugin.Log.LogInfo($"[logo] {Plugin.TagName} is under the main menu's logo ({drawn}" +
                           $"{(_follow && _unlit != null ? ", following its flicker" : ", steady")})");
    }

    /// <summary>
    /// The line's parts: the mod's own neon letters, or if they cannot be drawn the words in the
    /// menu's face over a soft light. What it is drawn in, or null for nothing (no face either).
    /// </summary>
    private static string Make(RectTransform root)
    {
        root.anchorMin = root.anchorMax = new Vector2(0.5f, 0f);
        root.pivot = new Vector2(0.5f, 0.5f);

        if (Tubes(root))
        {
            _banner = root.gameObject;
            return "neon letters";
        }

        var face = ModCanvas.Load(RegularFace) ?? ModCanvas.Load(BoldFace) ?? ModCanvas.GameFont();
        if (face == null) return null;

        // Behind the words, so first. Without it the words still glow, only closer in.
        Image halo = null;
        try
        {
            var glow = Part("halo", root);
            glow.anchorMin = Vector2.zero;
            glow.anchorMax = Vector2.one;
            halo = glow.gameObject.AddComponent<Image>();
            halo.sprite = Glow();
            halo.color = new Color(Red.r, Red.g, Red.b, HaloAlpha);
            halo.raycastTarget = false;
        }
        catch (Exception e) { Plugin.Log.LogWarning($"[logo] no soft light round the line: {e.Message}"); }

        var words = Part("words", root);
        words.anchorMin = Vector2.zero;
        words.anchorMax = Vector2.one;
        words.offsetMin = words.offsetMax = Vector2.zero;

        var text = words.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = face;
        text.text = Plugin.TagName;   // the mod's name, in English everywhere, as the game's sign is
        text.alignment = TextAlignmentOptions.Center;
        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Overflow;
        text.richText = false;
        text.extraPadding = true;
        text.raycastTarget = false;
        text.characterSpacing = Spacing;
        text.color = Ink;
        try { text.fontSharedMaterial = Neon(face); }
        catch (Exception e)
        {
            // The plain face then: the words still read, without the light round them.
            Plugin.Log.LogWarning($"[logo] no glow for the line, plain letters instead: {e.Message}");
        }

        _banner = root.gameObject;
        _words = text;
        _halo = halo;
        return face.name;
    }

    /// <summary>
    /// The neon letters, in a picture over the line's box, its light hanging over the box's edges.
    /// In a try of its own: if they cannot be drawn, nothing of them is left and the line is drawn
    /// in the menu's face instead, said once.
    /// </summary>
    private static bool Tubes(RectTransform root)
    {
        RectTransform part = null;
        try
        {
            if (FeatureHealth.FailsOnPurpose(Feature.None, TubesLabel))
                throw new InvalidOperationException("left out on purpose for a developer test (LIARSBAR8P_FAIL)");

            _tubesLit = NeonLetters.Draw(Plugin.TagName, true, out _ink);
            part = Part("tubes", root);
            part.anchorMin = Vector2.zero;
            part.anchorMax = Vector2.one;
            var picture = part.gameObject.AddComponent<RawImage>();
            picture.texture = _tubesLit;
            picture.color = Color.white;
            picture.raycastTarget = false;
            _tubes = picture;
            _showingDark = false;

            // The same letters unlit, for the sign's dark moments. Without them the lit ones just dim.
            try { _tubesDark = NeonLetters.Draw(Plugin.TagName, false, out _); }
            catch (Exception e)
            {
                _tubesDark = null;
                Plugin.Log.LogWarning($"[logo] no unlit neon letters, the lit ones dim in the sign's dark moments: {e.Message}");
            }
            return true;
        }
        catch (Exception e)
        {
            if (part != null) UnityEngine.Object.Destroy(part.gameObject);
            _tubes = null;
            _tubesLit = _tubesDark = null;
            if (!_saidTubes) Plugin.Log.LogWarning($"[logo] no neon letters, the line is in the menu's own face instead: {e.Message}");
            _saidTubes = true;
            return false;
        }
    }

    /// <summary>
    /// The logo: by its name, else the part of the menu that runs a sign (by the name of its type,
    /// so a game without it still loads), else the largest picture on the menu drawn from the sign's
    /// frames.
    /// </summary>
    private static Transform FindLogo(Transform menu)
    {
        var named = menu.Find(LogoName);
        if (named != null) return named;

        for (int i = 0; i < menu.childCount; i++)
        {
            var child = menu.GetChild(i);
            foreach (var part in child.GetComponents<Component>())
            {
                string type = part != null ? part.GetIl2CppType().Name : null;
                if (Array.IndexOf(SignParts, type) >= 0) return child;
            }
        }

        Transform best = null;
        float most = 0f;
        for (int i = 0; i < menu.childCount; i++)
        {
            var child = menu.GetChild(i);
            var image = child.gameObject.activeInHierarchy ? child.GetComponent<Image>() : null;
            if (image == null || image.sprite == null || !image.sprite.name.StartsWith(ArtPrefix, StringComparison.Ordinal)) continue;
            var box = image.rectTransform.rect;
            if (box.width * box.height > most) { most = box.width * box.height; best = child; }
        }
        return best;
    }

    private static bool LooksLikeTheSign(Sprite sprite)
    {
        if (sprite == null || sprite.name == null || !sprite.name.StartsWith(ArtPrefix, StringComparison.Ordinal)) return false;
        var frame = sprite.rect;
        return Mathf.Approximately(frame.width, ArtSize) && Mathf.Approximately(frame.height, ArtSize);
    }

    /// <summary>Where the line goes in the logo's box, at the box's size now.</summary>
    private static void Place()
    {
        var logo = _logo != null ? _logo.rectTransform : null;
        if (logo == null) return;
        float high = logo.rect.height;
        if (Mathf.Approximately(high, _placedFor)) return;
        _placedFor = high;

        float k = high > 0f ? high / BoxHigh : 1f;
        var box = _banner.GetComponent<RectTransform>();
        if (_tubes != null)
        {
            // The box is the letters' caps, the picture round it as much bigger as its light needs.
            float unit = TubesHigh / _ink.height * k;
            var whole = new Vector2(_tubes.texture.width, _tubes.texture.height);
            box.anchoredPosition = TubesAt * k;
            box.sizeDelta = _ink.size * unit;
            _tubes.rectTransform.offsetMin = -_ink.min * unit;
            _tubes.rectTransform.offsetMax = (whole - _ink.max) * unit;
            return;
        }
        box.anchoredPosition = At * k;
        box.sizeDelta = Size * k;
        _words.fontSize = FontSize * k;
        if (_halo != null)
        {
            _halo.rectTransform.offsetMin = -HaloPad * k;
            _halo.rectTransform.offsetMax = HaloPad * k;
        }
    }

    /// <summary>How lit the line is, its letters or words and the light round them together.</summary>
    private static void Light(float alpha)
    {
        if (_tubes != null) _tubes.canvasRenderer.SetAlpha(alpha);
        if (_words != null) _words.canvasRenderer.SetAlpha(alpha);
        if (_halo != null) _halo.canvasRenderer.SetAlpha(alpha);
    }

    /// <summary>A soft oval, white so the image's colour tints it, brightest in the middle. Made once.</summary>
    private static Sprite Glow()
    {
        if (_glow != null) return _glow;

        const int w = 64, h = 32;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            name = "LB8P_LogoGlow",
            hideFlags = HideFlags.DontUnloadUnusedAsset,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
        };
        var px = tex.GetPixels32();
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = (x + 0.5f - w / 2f) / (w / 2f), dy = (y + 0.5f - h / 2f) / (h / 2f);
                float d = Mathf.Clamp01(dx * dx + dy * dy);
                px[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt((1f - d) * (1f - d) * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply(false, true);

        _glow = Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        _glow.name = tex.name;
        _glow.hideFlags = HideFlags.DontUnloadUnusedAsset;
        return _glow;
    }

    /// <summary>
    /// A material of the font's own with the sign's light in it: letters drawn as their outlines in
    /// pale glass, a red glow round them and a soft red underlay inside. Exactly the two effects the
    /// game's own glowing TextMesh Pro material is built with, so the shader has them in every copy;
    /// without them the pale outlines alone still read.
    /// </summary>
    private static Material Neon(TMP_FontAsset face)
    {
        if (_neon != null && _neonFor == face.Pointer) return _neon;

        var neon = new Material(face.material) { name = "LB8P_Neon", hideFlags = HideFlags.DontUnloadUnusedAsset };
        neon.shaderKeywords = new[] { "GLOW_ON", "UNDERLAY_ON" };
        Set(neon, "_FaceColor", new Color(Tube.r, Tube.g, Tube.b, 0f));   // hollow: a letter is its tube
        Set(neon, "_OutlineColor", Tube);
        Set(neon, "_OutlineWidth", 0.22f);
        Set(neon, "_OutlineSoftness", 0.05f);
        Set(neon, "_GlowColor", Red);
        Set(neon, "_GlowOuter", 1f);
        Set(neon, "_GlowInner", 0.05f);
        Set(neon, "_GlowPower", 0.4f);
        Set(neon, "_GlowOffset", 0f);
        Set(neon, "_UnderlayColor", new Color(Red.r, Red.g, Red.b, 0.6f));
        Set(neon, "_UnderlaySoftness", 1f);
        Set(neon, "_UnderlayDilate", 1f);
        Set(neon, "_UnderlayOffsetX", 0f);
        Set(neon, "_UnderlayOffsetY", 0f);

        if (!_saidGlow)
            Plugin.Log.LogInfo($"[logo] the glow is built on '{(neon.shader != null ? neon.shader.name : "no shader")}' " +
                               $"(glow {(neon.IsKeywordEnabled("GLOW_ON") ? "on" : "OFF")}, underlay {(neon.IsKeywordEnabled("UNDERLAY_ON") ? "on" : "OFF")})");
        _saidGlow = true;

        _neon = neon;
        _neonFor = face.Pointer;
        return neon;
    }

    private static void Set(Material m, string name, float value)
    {
        int id = Shader.PropertyToID(name);
        if (m.HasProperty(id)) m.SetFloat(id, value);
    }

    private static void Set(Material m, string name, Color value)
    {
        int id = Shader.PropertyToID(name);
        if (m.HasProperty(id)) m.SetColor(id, value);
    }

    private static RectTransform Part(string name, Transform parent)
    {
        var go = new GameObject(name) { layer = parent.gameObject.layer };
        var part = go.AddComponent<RectTransform>();
        part.SetParent(parent, false);
        return part;
    }

    // ------------------------------------------------------------------ the flicker

    /// <summary>
    /// From <see cref="ModTicker"/>'s LateUpdate, every frame, after the sign has set its own frame
    /// and alpha: the line takes the sign's alpha, the unlit frame's dark as the faintest it goes,
    /// and a flare's full brightness. The sign rests at 0.8, and so does the line.
    /// </summary>
    internal static void LateTick()
    {
        if (!_follow || (_words == null && _tubes == null) || _logo == null || !_banner.activeInHierarchy) return;

        float alpha;
        bool dark;
        try
        {
            var shown = _logo.sprite;
            dark = _unlit != null && shown != null && shown.Pointer == _unlit.Pointer;
            alpha = dark ? Floor : Mathf.Clamp(_logo.color.a, Floor, 1f);
            _sign = dark ? "dark" : alpha >= Flaring ? "flare" : "lit";

            // The neon letters go to unlit glass while the sign shows its own.
            if (_tubes != null && _tubesDark != null && dark != _showingDark)
            {
                _tubes.texture = dark ? _tubesDark : _tubesLit;
                _showingDark = dark;
            }
        }
        catch (Exception e)
        {
            _follow = false;
            Plugin.Log.LogWarning($"[logo] the line stops following the sign's flicker and stays lit: {e.Message}");
            return;
        }

        Light(alpha);
        _frames++;
        if (dark) _dark++;
        if (alpha < _lowest) _lowest = alpha;
        if (alpha > _highest) _highest = alpha;
    }

    /// <summary>For the test driver: where the words are on the screen, and how they followed the sign since last asked.</summary>
    internal static string Describe()
    {
        if (!Up) return "no line on this menu";

        Vector3 low, high;
        if (_tubes != null)
        {
            _banner.GetComponent<RectTransform>().GetWorldCorners(_corners);
            low = _corners[0];
            high = _corners[2];
        }
        else
        {
            var b = _words.textBounds;
            low = _words.rectTransform.TransformPoint(b.min);
            high = _words.rectTransform.TransformPoint(b.max);
        }
        _logo.rectTransform.GetWorldCorners(_corners);
        string said = $"{(_follow ? "following the sign" : "steady")}, alpha {_lowest:0.00} to {_highest:0.00} over {_frames} frames " +
                      $"({_dark} unlit), letters x {low.x:0}-{high.x:0} and y {Screen.height - high.y:0}-{Screen.height - low.y:0} from the top, " +
                      $"logo box x {_corners[0].x:0}-{_corners[2].x:0} y {Screen.height - _corners[2].y:0}-{Screen.height - _corners[0].y:0}, " +
                      $"{(_tubes != null ? $"neon letters, caps {high.y - low.y:0} px" : $"font {_words.fontSize:0.0}")}, " +
                      $"screen {Screen.width}x{Screen.height}";
        _lowest = 2f;
        _highest = -1f;
        _frames = _dark = 0;
        return said;
    }

    /// <summary>
    /// The sign's unlit frame, which it shows at its full resting alpha: without it a dark moment
    /// would look like a lit one. By itself, so a game without the sign's part fails only here, and
    /// then the line stays lit.
    /// </summary>
    private static Sprite UnlitFrame(Transform logo)
    {
        try { return Unlit(logo); }
        catch (Exception e)
        {
            _follow = false;
            Plugin.Log.LogWarning($"[logo] the sign's unlit frame was not found, so the line stays lit: {e.Message}");
            return null;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Sprite Unlit(Transform logo)
    {
        var sign = logo.GetComponent<NeonSignFlicker>();
        if (sign == null)
        {
            _follow = false;
            Plugin.Log.LogInfo("[logo] the logo has no flicker of its own: the line stays lit");
            return null;
        }
        return sign.offSprite;
    }
}
