using System;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// The plain version of <see cref="VersionTag"/>: draws the running mod version at the top of the
/// screen, in the middle, with its lines under it, for good if <see cref="ModCanvas"/> ever fails.
/// While that is up the version sits in the game's own small print instead (<see cref="VersionLines"/>).
/// Also where the update window gets drawn, because that has to be from an OnGUI, and in the Nexus
/// Mods build its note that it doesn't update itself.
///
/// Version drift between players has repeatedly broken sessions, and spotting it meant
/// reading each person's log by hand. Putting the version on screen means anyone can
/// check their own at a glance, and a screenshot settles it.
///
/// When the host's audit finds players on other builds, their names are shown here too,
/// so the problem is visible to the person who can actually do something about it.
/// </summary>
internal sealed class VersionHud : MonoBehaviour
{
    public VersionHud(IntPtr ptr) : base(ptr) { }

    /// <summary>Set by VersionCheck when the lobby contains mismatched builds.</summary>
    internal static string Mismatch = null;

    private GUIStyle _style;
    private GUIStyle _warnStyle;
    private Texture2D _backdrop;

    private void OnGUI()
    {
        // In front of every other window of the mod's while the update window (or the Nexus Mods
        // build's note) is up, and first to be offered the clicks.
        GUI.depth = WindowUp() ? -100 : 0;

        if (ModCanvas.Ready)
        {
            try { DrawPlainWarning(); }
            catch { /* never let a HUD draw break the game */ }

            Windows();
            return;
        }

        // Until the game's font is up, only news is drawn plainly, as the strip would draw it; the
        // version itself is in the game's own small print. Once ModCanvas has given up for good,
        // the plain tag is always there.
        if (!ModCanvas.Failed && !News())
        {
            Windows();
            return;
        }

        try
        {
            Styles();

            string label = $"{Plugin.TagName}  v{Plugin.Version}  {Words.F(VersionTag.MaxWords, Limits.Max)}";

            // Top centre. Every mode puts something of its own in the top left - the table
            // card in Liar's Deck, the last bid in Liar's Dice, the last call in Texas - and
            // this sat on top of all of them. The top right is taken in Texas and in the
            // lobby. The middle of the top edge is empty in every one of them, and the bottom
            // is where the game prints its own version.
            float y = 4f;

            // A panel behind the text, because it has to stay readable over a bright menu
            // as well as a dark bar. A drop shadow alone was not enough.
            Vector2 size = _style.CalcSize(new GUIContent(label));
            float x = Mathf.Round((Screen.width - size.x) / 2f);
            GUI.DrawTexture(new Rect(x - 5f, y - 2f, size.x + 10f, size.y + 6f), _backdrop);
            GUI.Label(new Rect(x, y, size.x + 4f, 22f), label, _style);

            string note = AutoUpdate.Note;
            if (!string.IsNullOrEmpty(note))
            {
                y += size.y + 8f;
                Vector2 nsize = _style.CalcSize(new GUIContent(note));
                float nx = Mathf.Round((Screen.width - nsize.x) / 2f);
                GUI.DrawTexture(new Rect(nx - 5f, y - 2f, nsize.x + 10f, nsize.y + 6f), _backdrop);
                GUI.Label(new Rect(nx, y, nsize.x + 4f, 22f), note, _style);
            }

            string health = FullyLoadedSwitch.AtMenu ? FeatureHealth.MenuLine : null;
            if (!string.IsNullOrEmpty(health))
            {
                y += size.y + 8f;
                Vector2 hsize = _warnStyle.CalcSize(new GUIContent(health));
                float hx = Mathf.Round((Screen.width - hsize.x) / 2f);
                GUI.DrawTexture(new Rect(hx - 5f, y - 2f, hsize.x + 10f, hsize.y + 6f), _backdrop);
                GUI.Label(new Rect(hx, y, hsize.x + 4f, 22f), health, _warnStyle);
            }

            if (!string.IsNullOrEmpty(Mismatch))
            {
                y += size.y + 8f;
                Vector2 wsize = _warnStyle.CalcSize(new GUIContent(Mismatch));
                float wx = Mathf.Round((Screen.width - wsize.x) / 2f);
                GUI.DrawTexture(new Rect(wx - 5f, y - 2f, wsize.x + 10f, wsize.y + 6f), _backdrop);
                GUI.Label(new Rect(wx, y, wsize.x + 4f, 22f), Mismatch, _warnStyle);
            }

            string report = BugReport.Shown;
            if (!string.IsNullOrEmpty(report))
            {
                y += size.y + 8f;
                Vector2 rsize = _style.CalcSize(new GUIContent(report));
                float rx = Mathf.Round((Screen.width - rsize.x) / 2f);
                GUI.DrawTexture(new Rect(rx - 5f, y - 2f, rsize.x + 10f, rsize.y + 6f), _backdrop);
                GUI.Label(new Rect(rx, y, rsize.x + 4f, 22f), report, _style);
            }
        }
        catch { /* never let a HUD draw break the game */ }

        // Last, so it is drawn over the rest, and outside the catch above: whatever goes wrong
        // there, the window still gets the chance to switch the game's menus back on.
        Windows();
    }

    /// <summary>Whether a window of the mod's drawn here is up: the update window, or the Nexus Mods build's note.</summary>
    private static bool WindowUp() =>
#if NEXUS
        NexusNote.Showing ||
#endif
        UpdatePrompt.Showing;

    /// <summary>
    /// The mod's windows drawn with Unity's immediate GUI, over the rest: the update window, and in
    /// the Nexus Mods build, which has none, its note that it doesn't update itself (NexusNote).
    /// </summary>
    private static void Windows()
    {
        UpdatePrompt.Draw();
#if NEXUS
        NexusNote.Draw();
#endif
    }

    /// <summary>Anything for the strip to say: the updater's line, what is off, a differing build, a saved report.</summary>
    private static bool News()
    {
        try
        {
            return !string.IsNullOrEmpty(AutoUpdate.Note) || !string.IsNullOrEmpty(Mismatch) || !string.IsNullOrEmpty(BugReport.Shown) ||
                   (FullyLoadedSwitch.AtMenu && !string.IsNullOrEmpty(FeatureHealth.MenuLine));
        }
        catch { return false; }   // never let a HUD draw break the game, nor keep the update window from drawing
    }

    private void Styles()
    {
        if (_style == null)
        {
            _style = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                alignment = TextAnchor.UpperLeft,
                richText = false
            };
            _style.normal.textColor = new Color(1f, 1f, 1f, 0.75f);

            _warnStyle = new GUIStyle(_style) { fontSize = 15 };
            _warnStyle.normal.textColor = new Color(1f, 0.45f, 0.35f, 0.95f);
        }

        if (_backdrop == null)
        {
            _backdrop = new Texture2D(1, 1);
            _backdrop.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.55f));
            _backdrop.Apply();
        }
    }

    /// <summary>Under the tag, for the one case the tag's own line cannot show.</summary>
    private void DrawPlainWarning()
    {
        string words = VersionTag.PlainWarning;
        if (string.IsNullOrEmpty(words)) return;

        Styles();
        Vector2 size = _warnStyle.CalcSize(new GUIContent(words));
        float x = Mathf.Round((Screen.width - size.x) / 2f), y = 40f * Screen.height / 1080f;
        GUI.DrawTexture(new Rect(x - 5f, y - 2f, size.x + 10f, size.y + 6f), _backdrop);
        GUI.Label(new Rect(x, y, size.x + 4f, 22f), words, _warnStyle);
    }
}
