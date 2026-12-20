using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// The darts preview's own pictures, made in code as it opens: the board (<see cref="DartsBoard.Picture"/>
/// as a texture), a round dot for the darts' ends seen head on, and a soft glow for the stand-in of
/// the developers' BULLSEYE. Nothing is loaded from anywhere. Everything made is listed in the
/// caller's list and destroyed as the preview closes (<see cref="Destroy"/>).
/// </summary>
internal static class DartsArt
{
    /// <summary>A texture of this many pixels a side from RGBA bytes (bottom row first), smoothed, with mipmaps so it stays clean when drawn small.</summary>
    internal static Texture2D Texture(byte[] rgba, int size, List<UnityEngine.Object> made)
    {
        if (rgba == null || rgba.Length != size * size * 4) throw new ArgumentException($"a {size}x{size} picture takes {size * size * 4} bytes");
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, true)
        {
            name = "LB8P_DartsPicture",
            filterMode = FilterMode.Trilinear,
            wrapMode = TextureWrapMode.Clamp,
            anisoLevel = 4,
            hideFlags = HideFlags.HideAndDontSave,
        };
        made.Add(texture);

        // Into one of the game's own colour arrays in a single copy: its elements start four pointers
        // in (the array's header, bounds and length), as the previews' pictures are read.
        var colours = new Il2CppStructArray<Color32>(size * size);
        Marshal.Copy(rgba, 0, IntPtr.Add(colours.Pointer, 4 * IntPtr.Size), rgba.Length);
        texture.SetPixels32(colours);
        texture.Apply(true, true);   // the mipmaps from it, and no copy kept in memory
        return texture;
    }

    /// <summary>A white disc with a smooth edge, <paramref name="size"/> pixels across, as a sprite to tint.</summary>
    internal static Sprite Disc(int size, List<UnityEngine.Object> made) =>
        MakeSprite(size, made, "LB8P_DartsDisc", d => Mathf.Clamp01((1f - d) * size * 0.5f));

    /// <summary>A soft white glow, strongest in the middle and gone at the edge, as a sprite to tint.</summary>
    internal static Sprite Glow(int size, List<UnityEngine.Object> made) =>
        MakeSprite(size, made, "LB8P_DartsGlow", d => d >= 1f ? 0f : (1f - d) * (1f - d));

    /// <summary>A square sprite of white whose cover at each point is <paramref name="cover"/> of its distance from the middle (1 at the edge).</summary>
    private static Sprite MakeSprite(int size, List<UnityEngine.Object> made, string name, Func<float, float> cover)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = name,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave,
        };
        made.Add(texture);

        var colours = new Il2CppStructArray<Color32>(size * size);
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - half) / half, dy = (y + 0.5f - half) / half;
                byte a = (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(cover(Mathf.Sqrt(dx * dx + dy * dy))));
                colours[y * size + x] = new Color32(255, 255, 255, a);
            }
        texture.SetPixels32(colours);
        texture.Apply(false, true);

        var sprite = UnityEngine.Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        sprite.name = name;
        sprite.hideFlags = HideFlags.HideAndDontSave;
        made.Add(sprite);
        return sprite;
    }

    /// <summary>A sprite the developers' code made (their crosshair's ring, their white), listed to go with the rest: they make a new one each time they are asked.</summary>
    internal static Sprite Keep(Sprite sprite, List<UnityEngine.Object> made)
    {
        if (sprite == null) return null;
        made.Add(sprite);
        try
        {
            var texture = sprite.texture;
            if (texture != null) made.Add(texture);
        }
        catch { /* the sprite alone, then */ }
        return sprite;
    }

    /// <summary>Everything in the list destroyed (what a scene change took already is skipped), and the list emptied. Never throws.</summary>
    internal static int Destroy(List<UnityEngine.Object> made)
    {
        int gone = 0;
        // Sprites before their textures.
        for (int i = made.Count - 1; i >= 0; i--)
        {
            try
            {
                var thing = made[i];
                if (thing == null) continue;
                UnityEngine.Object.Destroy(thing);
                gone++;
            }
            catch { /* already gone */ }
        }
        made.Clear();
        return gone;
    }
}
