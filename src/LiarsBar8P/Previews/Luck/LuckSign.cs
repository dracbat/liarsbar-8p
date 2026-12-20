using System;
using Town.Slots;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// The developers' own lit sign for the slot machine, run by their code: it draws the whole sign
/// itself (the bulbs round its edge, its title, a status line and a ticker that scroll, and its
/// moods: calm, spinning, a win, the jackpot, a bang, a click) into a small picture, a few dozen
/// times a second, for whatever it is put on. Their machine puts it on a panel of its own, which does
/// not ship; here it is put on a renderer that draws nothing, and its picture is shown in the
/// cabinet's bezel (<see cref="LuckCabinet.Sign"/>).
///
/// What it says is the mod's own (<see cref="LuckWords"/>), never a coin or an amount: their machine's
/// own words for it speak of coins. Its lettering has only capitals, digits and a little punctuation.
/// </summary>
internal sealed class LuckSign
{
    internal enum Mood { Calm, Spinning, Win, Jackpot, Bang, Click }
    internal enum Tint { Amber, Gold, Red, Pale }

    private readonly GameObject _host;
    private readonly TownSlotsLed _led;
    private readonly LedScene _scene;
    private string _status, _ticker;
    private Mood _mood;
    private Tint _tint;
    private bool _blink, _shown;

    private LuckSign(GameObject host, TownSlotsLed led, LedScene scene)
    {
        _host = host;
        _led = led;
        _scene = scene;
    }

    /// <summary>The sign, lit, or null and why. Its object is the window's (<see cref="PreviewWindow.Own"/>).</summary>
    internal static LuckSign Make(PreviewWindow window, out string why)
    {
        why = LuckProbe.Missing("TownSlotsLed", ("Show", 1), ("Ensure", 0)) ?? LuckProbe.Missing("LedScene") ?? LuckProbe.Missing("LedMood");
        if (why != null) return null;

        // The sign finds the renderer it draws for on its own object as it wakes, so the renderer comes
        // first. A renderer with no mesh draws nothing, and it is switched off besides.
        var host = new GameObject("LB8P_LuckSign");
        window.Own(host);
        host.transform.position = new Vector3(0f, -10000f, 0f);
        var screen = host.AddComponent<MeshRenderer>();
        screen.enabled = false;
        var led = host.AddComponent<TownSlotsLed>();
        if (led == null) { why = "the sign could not be made"; return null; }

        // Its picture is made as it wakes; without one there is nothing to show.
        if (!led.Ensure() || led.texture == null) { why = "the sign made no picture"; return null; }
        return new LuckSign(host, led, new LedScene());
    }

    /// <summary>The sign's picture: 96 by 48 lamps, its own top row at the top.</summary>
    internal Texture Picture => _led != null ? _led.texture : null;

    /// <summary>The sign is still there (a scene change takes it).</summary>
    internal bool Alive => _host != null && _led != null;

    /// <summary>
    /// What the sign shows: a status line, its colour and whether it blinks, the ticker along the
    /// bottom and the mood. Handed to the sign only when something changed, so a mood or a line that
    /// stays keeps its own animation running.
    /// </summary>
    internal void Show(string status, Tint tint, bool blink, string ticker, Mood mood)
    {
        if (_shown && status == _status && tint == _tint && blink == _blink && ticker == _ticker && mood == _mood) return;
        _status = status;
        _tint = tint;
        _blink = blink;
        _ticker = ticker;
        _mood = mood;
        _shown = true;

        _scene.Status = status ?? "";
        _scene.StatusColor = tint switch
        {
            Tint.Gold => TownSlotsLed.Gold,
            Tint.Red => TownSlotsLed.Red,
            Tint.Pale => TownSlotsLed.Pale,
            _ => TownSlotsLed.Amber,
        };
        _scene.Blink = blink;
        _scene.Ticker = ticker ?? "";
        _scene.Mood = mood switch
        {
            Mood.Spinning => LedMood.Spinning,
            Mood.Win => LedMood.Win,
            Mood.Jackpot => LedMood.Jackpot,
            Mood.Bang => LedMood.Bang,
            Mood.Click => LedMood.Click,
            _ => LedMood.Calm,
        };
        _led.Show(_scene);
    }

    internal string Describe() => Alive ? $"'{_status}' ({_mood}{(_blink ? ", blinking" : "")})" : "gone";

    /// <summary>
    /// Only what the sign's lettering can draw: capitals, digits, a space, its punctuation and the
    /// small x of a multiple. Anything else is left out, as the sign would draw it as nothing anyway.
    /// </summary>
    internal static string Letters(string words)
    {
        if (string.IsNullOrEmpty(words)) return "";
        var chars = words.ToCharArray();
        int n = 0;
        foreach (char raw in chars)
        {
            char c = raw == 'x' ? 'x' : char.ToUpperInvariant(raw);
            if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == 'x' || " '!?.,:-+/()*".IndexOf(c) >= 0)
                chars[n++] = c;
        }
        return new string(chars, 0, n);
    }
}
