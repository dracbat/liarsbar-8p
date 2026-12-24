using System;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// The Arena's button, Liar's Roulette, answered with a way in instead of only a no.
///
/// Liar's Roulette is played on the developers' own servers, and a copy with the mod never goes
/// there (<see cref="RankedGuard.ArenaLine"/>). So when its button is pressed, a line under the
/// FULLY LOADED switch asks whether to turn the mod off to play it, and for a few seconds the switch
/// itself is the answer: it reads TURN OFF AND RESTART, and one click turns FULLY LOADED off and
/// restarts the game the switch's own way (<see cref="FullyLoadedSwitch"/>). The game is then the
/// base game, Liar's Roulette included, until the switch turns the mod back on. Doing nothing leaves
/// everything as it was.
///
/// The button, LIAR'S ROULETTE, is on ENTER THE BAR's page and the switch on the main page, which
/// the game never shows at once. Up to v3.2.1 the question therefore never appeared from the button
/// itself, only the refusal in the lobby list's box (seen on the game's 19 Dec 2026 build, the first
/// where the button could be pressed). Now the main page is brought back first
/// (<see cref="FullyLoadedSwitch.ShowMenu"/>), the game's own way. The notice for the next round,
/// which the main page itself has had since the game's 24 Dec 2026 update, needs no change of page:
/// a click on it brings the question at once.
///
/// The question is one of the mod's own lines, in the game's type (<see cref="ModCanvas"/>); the
/// button is the switch the menu always has. Away from the main menu, or with the switch not able
/// to show, the refusal is said as before, in the lobby list's box.
/// </summary>
internal static class RouletteOffer
{
    // Every word a player sees from this class. FULLY LOADED stays as it is.
    private const string Question = "Liar's Roulette runs on the developers' servers. Turn FULLY LOADED off to play it?";

    /// <summary>How long the question stands, and the switch answers it with one click.</summary>
    private const float OfferSeconds = 12f;

    private const float LineHeight = 30f;
    private const float LineSize = 18f;

    /// <summary>Between the switch's words and the line, in screen pixels at 1080.</summary>
    private const float Gap = 10f;

    private static ModCanvas.Line _line;
    private static bool _saidPlace;

    /// <summary>For the test driver: the question's words while they are on the screen, or null.</summary>
    internal static string Showing =>
        _line != null && _line.Box != null && _line.Box.gameObject.activeInHierarchy && _line.Text != null ? _line.Text.text : null;

    /// <summary>
    /// From the Arena's refusal. True when the question is up; false leaves the refusal to be said
    /// the old way.
    /// </summary>
    internal static bool Offer()
    {
        try
        {
            // The button is on ENTER THE BAR's page and the switch on the main page. (The round
            // notice is on the main page too, where the switch already shows.)
            if (FullyLoadedSwitch.Shown == null && !FullyLoadedSwitch.ShowMenu())
            {
                Plugin.Log.LogInfo("[roulette] the Arena's button: the main menu's page could not be brought back for the switch");
                return false;
            }
            if (!FullyLoadedSwitch.Offer(OfferSeconds)) return false;
            Plugin.Log.LogInfo("[roulette] the Arena's button: the switch on the main menu offers to turn the mod off for it");
            Tick();
            return true;
        }
        catch (Exception e)
        {
            Plugin.Log.LogWarning($"[roulette] could not ask on the main menu: {e.Message}");
            return false;
        }
    }

    /// <summary>From <see cref="ModTicker"/>: the line, while the question stands, under the switch.</summary>
    internal static void Tick()
    {
        if (_line == null)
        {
            if (!FullyLoadedSwitch.Offering || !ModCanvas.Build()) return;
            _line = ModCanvas.NewLine("roulette", Vector2.zero, LineHeight, LineSize, ModCanvas.Cream, rule: true,
                                      align: TMPro.TextAlignmentOptions.Left);
            _line.Box.pivot = new Vector2(0f, 1f);
        }

        var words = FullyLoadedSwitch.Offering ? FullyLoadedSwitch.Shown : null;
        if (words == null) { _line.Set(null); return; }

        _line.Set(Words.T(Question));
        Place(words);
    }

    /// <summary>
    /// Under the switch's words, starting where they start. Worked in screen pixels, because the
    /// game's canvas and the mod's scale with the screen in different ways, then turned into the
    /// line's own units.
    /// </summary>
    private static void Place(TMPro.TMP_Text words)
    {
        float scale = _line.Box.lossyScale.x;
        if (scale <= 0f) return;

        var canvas = words.canvas != null ? words.canvas.rootCanvas : null;
        var eye = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;

        // Where the words are drawn, not the whole button, which may be wider than they are.
        var bounds = words.textBounds;
        Vector3 low = words.rectTransform.TransformPoint(bounds.min);
        Vector2 at = RectTransformUtility.WorldToScreenPoint(eye, low);

        float gap = Gap * Screen.height / 1080f;
        float x = Mathf.Max(at.x, 0f);
        float y = at.y - gap;
        if (y - LineHeight * scale < 0f)
        {
            // No room under it: above the game's buttons instead would cover them, so at the top.
            x = (Screen.width - _line.Box.rect.width * scale) / 2f;
            y = Screen.height - 4f * LineHeight * scale;
            if (!_saidPlace) Plugin.Log.LogInfo("[roulette] no room under the switch - the question is at the top of the screen");
            _saidPlace = true;
        }

        _line.Box.anchoredPosition = new Vector2(x / scale, y / scale);
    }
}
