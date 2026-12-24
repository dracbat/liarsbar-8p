using System;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// The mod's strip at the top of the screen, for news: the updater's line, the warning when
/// somebody's build differs, where a bug report went, and on the main menu what is off on this
/// game version. The tag that says which version is running heads it whenever there is news.
///
/// Otherwise the version sits where the game keeps its own small print (<see cref="VersionLines"/>,
/// the logo's line, the Tab board), and the tag only stands in on a screen whose own place for it
/// could not be put up, and at a table while Tab is held where no board opens.
/// <see cref="VersionHud"/> draws all of it plainly if <see cref="ModCanvas"/> fails for good.
/// </summary>
internal static class VersionTag
{
    private const float RowHeight = 28f;
    private const float RowGap = 4f;
    private const float TagSize = 18f;
    private const float LineSize = 18f;

    private static readonly Vector2 TopMiddle = new(0.5f, 1f);

    /// <summary>
    /// The round help button of each game in the lobby, under the bar of game tabs. Two of them,
    /// Liar's Poker's and Liar's Dice's, sit in the strip the tag is drawn in, one either side of
    /// the middle, so no one place for the tag clears both: it steps aside from whichever is up.
    /// </summary>
    private const string TabBar = "GameMode Button";
    internal const string MaxWords = "MAX {0}";
    private static readonly string[] HelpButtons =
    {
        "Dice/HelpDiceBasic", "Dice/HelpDiceTraditanial", "Poker/HelpPoker", "Slots/HelpSlot",
        "DeckGameModes/HelpDeckBasic", "DeckGameModes/HelpDeckDevil",
        "DeckGameModes/HelpDeck2", "DeckGameModes/HelpDeckChaos", "DeckGameModes/HelpDeckChaos2",
    };

    /// <summary>Clear space kept between the tag and a help button's own box, in screen pixels at 1080.</summary>
    private const float HelpGap = 12f;

    /// <summary>
    /// The game's notice for the next Liar's Roulette round, on the main menu since its 24 Dec 2026
    /// update. It comes down from the top edge five minutes before a round and goes back up when the
    /// round's doors have closed, so for about eight minutes of every hour it is out where the news
    /// is drawn.
    /// </summary>
    private const string RoundNotice = "RouletteWarning";

    /// <summary>Clear space kept under the notice, in the tag canvas's own units.</summary>
    private const float NoticeGap = 6f;

    private static ModCanvas.Line _tag, _note, _warning, _report, _health, _pending;
    private static IntPtr _helpsFor;
    private static RectTransform[] _helps;
    private static IntPtr _noticeOn;
    private static RectTransform _notice;
    private static bool _saidNotice, _noticeFailed;
    private static readonly Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Vector3> _corners = new(4);

    /// <summary>How far the tag stands aside in the lobby, in the tag canvas's own units. For the test driver.</summary>
    internal static float Shift { get; private set; }

    /// <summary>The warning, when it has a name in it the game's fonts cannot draw.</summary>
    internal static string PlainWarning { get; private set; }

    /// <summary>Whether the tag row itself is up, for the test driver.</summary>
    internal static bool Shown => _tag != null && _tag.Box != null && _tag.Box.gameObject.activeSelf;

    /// <summary>From <see cref="ModTicker"/>.</summary>
    internal static void Tick()
    {
        try
        {
            if (!ModCanvas.Build()) return;

            if (_tag == null)
            {
                _tag = ModCanvas.NewLine("tag", TopMiddle, RowHeight, TagSize, ModCanvas.Cream, rule: true, rich: true);
                _note = ModCanvas.NewLine("note", TopMiddle, RowHeight, LineSize, ModCanvas.Cream);
                _warning = ModCanvas.NewLine("warning", TopMiddle, RowHeight, LineSize, ModCanvas.Warning);
                _report = ModCanvas.NewLine("report", TopMiddle, RowHeight, LineSize, ModCanvas.Cream);
                _health = ModCanvas.NewLine("health", TopMiddle, RowHeight, LineSize, ModCanvas.Warning);
                _pending = ModCanvas.NewLine("pending", TopMiddle, RowHeight, LineSize, ModCanvas.Cream);
            }

            string note = AutoUpdate.Note;
            string warning = VersionHud.Mismatch;
            string report = BugReport.Shown;
            bool fits = ModCanvas.Fits(warning);
            PlainWarning = fits ? null : warning;

            // The tag heads news, and stands in where this screen's own line is not up. The table
            // size this copy really plays, which a piece of the core that failed holds to four.
            bool news = !string.IsNullOrEmpty(note) || !string.IsNullOrEmpty(warning) || !string.IsNullOrEmpty(report);
            // StandIn reads the game's classes by name: one a game update renamed fails it as it is
            // compiled, before its own try can run, and that must not take the rest of this tick.
            bool tag;
            try { tag = news || StandIn(); }
            catch (Exception e)
            {
                tag = true;
                if (!_saidStandIn) Plugin.Log.LogWarning($"[version] could not tell whether this screen shows the version, so the tag does: {e.Message}");
                _saidStandIn = true;
            }
            _tag.Set(tag
                ? $"<color={ModCanvas.GoldTag}>{Plugin.TagName}</color>  v{Plugin.Version}  " +
                  $"<color={ModCanvas.FaintTag}>{Words.F(MaxWords, Limits.Max)}</color>"
                : null);

            float x = 0f;
            try { x = Aside(); }
            catch (Exception e)
            {
                _helps = null;
                Plugin.Log.LogWarning($"[version] could not keep the tag clear of the lobby's help button: {e.Message}");
            }
            Shift = x;

            float top = 0f;
            if (!_noticeFailed)
            {
                try { top = Below(FullyLoadedSwitch.Menu()); }
                catch (Exception e)
                {
                    _noticeFailed = true;   // the news stays at the top edge from here on
                    Plugin.Log.LogWarning($"[version] could not keep the news clear of the game's round notice: {e.Message}");
                }
            }
            _tag.Box.anchoredPosition = new Vector2(x, -top);

            float y = top + (tag ? RowHeight + RowGap : 0f);
            y = Place(_note, note, x, y);

            // What is off on this game version, on the main menu only (FeatureHealth). News by itself,
            // without the tag over it: its own words start with the mod's name.
            y = Place(_health, FullyLoadedSwitch.AtMenu ? FeatureHealth.MenuLine : null, x, y);

            // A Max Players change made on the FULLY LOADED tab, waiting for the next start (SettingsTab).
            y = Place(_pending, FullyLoadedSwitch.AtMenu ? SettingsTab.PendingLine : null, x, y);

            y = Place(_warning, fits ? warning : null, x, y);

            // Where a bug report went, for a few seconds after it is saved.
            Place(_report, report, x, y);
        }
        catch (Exception e) { ModCanvas.Fail("the tag at the top", e); }
    }

    /// <summary>
    /// Whether this screen's own place for the version is not up, so the tag stands in for it: on
    /// the main menu the logo's line and the line beside the game's version, in a lobby its bar's
    /// line, on the lobby list its footer's. At a table, only while Tab is held where no board opens
    /// (Liar's Slots), since the board's foot says it everywhere else. Every other screen has none.
    /// </summary>
    private static bool StandIn()
    {
        try
        {
            if (Manager.Instance != null) return MatchBoard.TabAlone;
            if (FullyLoadedSwitch.AtMenu) return !LogoMark.Up || !VersionLines.MenuUp;
            if (LobbyController.Instance != null) return !VersionLines.LobbyUp;
            return VersionLines.ListOpen && !VersionLines.ListUp;
        }
        catch (Exception e)
        {
            // Not knowing where the version is, the tag says it: never the other way round.
            if (!_saidStandIn) Plugin.Log.LogWarning($"[version] could not tell whether this screen shows the version, so the tag does: {e.Message}");
            _saidStandIn = true;
            return true;
        }
    }

    private static bool _saidStandIn;

    /// <summary>One more line under the tag, if it has anything to say. Returns where the next would go.</summary>
    private static float Place(ModCanvas.Line line, string words, float x, float y)
    {
        line.Set(words);
        if (string.IsNullOrEmpty(words)) return y;

        line.Box.anchoredPosition = new Vector2(x, -y);
        return y + RowHeight + RowGap;
    }

    /// <summary>
    /// In the lobby, how far to move the tag sideways so it does not touch the help button that is
    /// up, and nothing anywhere else. Worked in screen pixels, because the game's canvas and the
    /// tag's scale with the screen in different ways, then turned into the tag's own units.
    /// </summary>
    private static float Aside()
    {
        var room = LobbyController.Instance;
        if (room == null || Manager.Instance != null || !_tag.Box.gameObject.activeSelf) return 0f;

        var helps = Helps(room);
        if (helps == null) return 0f;

        float scale = _tag.Box.lossyScale.x;
        if (scale <= 0f) return 0f;

        float middle = Screen.width / 2f;
        float half = _tag.Box.rect.width * scale / 2f;
        float bottom = Screen.height - RowHeight * scale;
        float gap = HelpGap * Screen.height / 1080f;

        foreach (var help in helps)
        {
            if (help == null || !help.gameObject.activeInHierarchy) continue;

            help.GetWorldCorners(_corners);
            float left = _corners[0].x, right = _corners[2].x, low = _corners[0].y;
            if (low >= Screen.height || _corners[2].y <= bottom) continue;           // not in the tag's strip
            if (right + gap <= middle - half || left - gap >= middle + half) continue;  // already clear

            float move = (left + right) / 2f >= middle
                ? (left - gap) - (middle + half)     // the button is to the right: step left
                : (right + gap) - (middle - half);   // to the left: step right
            return move / scale;
        }
        return 0f;
    }

    /// <summary>
    /// How far down the first row starts: under the game's round notice while that is out on the main
    /// menu, and at the top edge everywhere else. The notice's own lower edge is followed, so the news
    /// goes down and up with it. Worked in screen pixels, for the reason <see cref="Aside"/> gives.
    /// </summary>
    private static float Below(Transform menu)
    {
        if (menu == null) return 0f;
        if (_noticeOn != menu.Pointer)
        {
            _noticeOn = menu.Pointer;
            var found = menu.Find(RoundNotice);   // none before the game's 24 Dec 2026 update
            _notice = found != null ? found.GetComponent<RectTransform>() : null;
        }
        if (_notice == null || !_notice.gameObject.activeInHierarchy) return 0f;

        // Under a page that lies over the main menu the notice cannot be seen, and there the game lets no click
        // through to it, as on its way back up: the news then starts at the top edge, as it always did.
        if (WhatsNew.Showing) return 0f;
        var group = _notice.GetComponent<CanvasGroup>();
        if (group != null && !group.blocksRaycasts) return 0f;

        float scale = _tag.Box.lossyScale.x;
        if (scale <= 0f) return 0f;

        var canvas = _notice.GetComponentInParent<Canvas>();
        var root = canvas != null ? canvas.rootCanvas : null;
        var eye = root != null && root.renderMode != RenderMode.ScreenSpaceOverlay ? root.worldCamera : null;
        _notice.GetWorldCorners(_corners);
        float down = Screen.height - RectTransformUtility.WorldToScreenPoint(eye, _corners[0]).y;
        if (down <= 0f) return 0f;   // up above the edge, where it waits

        if (!_saidNotice) Plugin.Log.LogInfo($"[version] the game's round notice is out: the news starts under it, {down:0} px down");
        _saidNotice = true;
        return down / scale + NoticeGap;
    }

    /// <summary>The help buttons of this lobby, found once per lobby.</summary>
    private static RectTransform[] Helps(LobbyController room)
    {
        if (_helps != null && _helpsFor == room.Pointer) return _helps;

        var label = room.LoobyIdText;
        var canvas = label != null && label.canvas != null ? label.canvas.rootCanvas : null;
        var bar = canvas != null ? canvas.transform.Find(TabBar) : null;
        if (bar == null) return null;

        var found = new RectTransform[HelpButtons.Length];
        for (int i = 0; i < HelpButtons.Length; i++)
        {
            var t = bar.Find(HelpButtons[i]);
            found[i] = t != null ? t.GetComponent<RectTransform>() : null;
        }

        _helps = found;
        _helpsFor = room.Pointer;
        return found;
    }
}
