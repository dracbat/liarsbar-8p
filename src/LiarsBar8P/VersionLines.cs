using System;
using TMPro;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// The mod's version where the game keeps its own small print, instead of a tag across the top of
/// every screen: beside the game's own version at the bottom left of the main menu, in the bar
/// along the bottom of a lobby, and at the right end of the lobby list's footer. At a table it is
/// on the Tab board (<see cref="MatchBoard"/>), and on the main menu the name is in the logo
/// (<see cref="LogoMark"/>). The top of the screen is kept for news: the updater's, a version that
/// differs, a bug report saved (<see cref="VersionTag"/>).
///
/// Each line is added to the game's own part beside it, in that part's type, so it scales, fades
/// and goes with it. Each place is built on its own, and one that cannot be (a part a game update
/// renamed) puts the tag back at the top of that screen. The words are the mod's own, so they may
/// carry colour; nothing anybody else wrote goes in.
/// </summary>
internal static class VersionLines
{
    internal const string Name = "LB8P_ModVersion";

    // The game's parts the lines go beside: the menu's version, LOBBY ID's caption and the divider
    // left of the middle in a lobby's bar. The lobby list's are <see cref="LobbyFooter"/>'s.
    private const string VersionName = "Version";
    private const string CaptionName = "LobbyID (1)";
    private const string DividerName = "bar (6)";

    /// <summary>The table size the mod plays by default. Any other, a player's own or the core held to four, is said.</summary>
    private const int UsualMax = 8;

    // Clear space after the game's version; from the lobby bar's divider, and where the divider is
    // when it is not found; the list's line at this much of its buttons' size, as far in from the right as
    // its first button is from the left, and kept this far from the buttons. The line under the logo's.
    private const float VersionGap = 14f;
    private const float DividerGap = 24f, DividerAt = -75f;
    private const float FooterScale = 0.7f, FooterInset = 240f, FooterRoom = 24f;
    private const float UnderSize = 16f;

    private static TextMeshProUGUI _menu, _lobby, _list;
    private static TMP_Text _version;
    private static TMP_FontAsset _versionFace;
    private static Material _versionLook;
    private static IntPtr _menuOn, _menuRefused, _lobbyOn, _lobbyRefused, _listOn, _listRefused;
    private static string _menuWords, _lobbyWords, _listWords, _lobbyName;
    private static int _menuAt = -1, _lobbyAt = -1, _listAt = -1, _listOpenAt = -1;
    private static bool _saidMenu, _saidLobby, _saidList, _saidCrowded;
    private static readonly Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Vector3> _corners = new(4);

    /// <summary>The main menu's line is up this frame, beside the game's version or under the logo's line.</summary>
    internal static bool MenuUp => _menuAt == Time.frameCount;

    /// <summary>The lobby's line is up in its bar this frame.</summary>
    internal static bool LobbyUp => _lobbyAt == Time.frameCount;

    /// <summary>The lobby list is open this frame, and whether its line is up in its footer.</summary>
    internal static bool ListOpen => _listOpenAt == Time.frameCount;
    internal static bool ListUp => _listAt == Time.frameCount;

    /// <summary>From <see cref="ModTicker"/>, before the tag, which stands in wherever a line is not up.</summary>
    internal static void Tick()
    {
        // Each place by itself, so one that fails costs only its own line.
        try { Menu(); }
        catch (Exception e)
        {
            if (!_saidMenu) Plugin.Log.LogWarning($"[version] no version line on the main menu, the tag stands in: {e.Message}");
            _saidMenu = true;
        }

        try { Lobby(); }
        catch (Exception e)
        {
            if (!_saidLobby) Plugin.Log.LogWarning($"[version] no version line in the lobby's bar, the tag stands in: {e.Message}");
            _saidLobby = true;
        }

        try { List(); }
        catch (Exception e)
        {
            if (!_saidList) Plugin.Log.LogWarning($"[version] no version line under the lobby list, the tag stands in: {e.Message}");
            _saidList = true;
        }
    }

    /// <summary>
    /// FULLY LOADED and the version, then the table size only when it is not the usual eight. The
    /// name in the colour given, if any, the rest in the text's own; without the name under the
    /// logo's line, which already says it.
    /// </summary>
    internal static string Words(TMP_FontAsset face, string nameColour, bool named = true)
    {
        string name = nameColour != null ? $"<color={nameColour}>{Plugin.TagName}</color>" : Plugin.TagName;
        string words = named ? $"{name} v{Plugin.Version}" : $"v{Plugin.Version}";
        int max = Limits.Max;
        if (max != UsualMax) words += Dot(face) + LiarsBar8P.Words.F(VersionTag.MaxWords, max);
        return words;
    }

    /// <summary>A middle dot between the version and the size, where the face has one.</summary>
    private static string Dot(TMP_FontAsset face) =>
        face != null && face.HasCharacter('\u00B7', true, true) ? "  \u00B7  " : "   ";

    // ------------------------------------------------------------------ the main menu

    private static void Menu()
    {
        var menu = FullyLoadedSwitch.Menu();
        if (menu == null) return;

        if (_menu == null || _menuOn != menu.Pointer)
        {
            // Refused until it is built, so a part that throws is tried once per menu, not every tick.
            if (_menuRefused == menu.Pointer) return;
            _menuRefused = menu.Pointer;
            BuildMenu(menu);
            if (_menu == null) return;
            _menuRefused = IntPtr.Zero;
        }

        if (_version != null)
        {
            // The game's version is localized and may change face with the language: its face, size
            // and colour each time they change, and always just after its words.
            if (_version.font != _versionFace)
            {
                _versionFace = _version.font;
                _versionLook = _version.fontSharedMaterial;
                _menu.font = _versionFace;
                _menu.fontSharedMaterial = _versionLook;
                _menuWords = null;
            }
            if (!Mathf.Approximately(_menu.fontSize, _version.fontSize)) _menu.fontSize = _version.fontSize;
            if (_menu.color != _version.color) _menu.color = _version.color;

            var box = _menu.rectTransform;
            var at = new Vector2(_version.preferredWidth + VersionGap, 0f);
            if (box.anchoredPosition != at) box.anchoredPosition = at;
        }

        string words = Words(_menu.font, ModCanvas.GoldTag, named: _version != null);
        if (words != _menuWords)
        {
            if (_version != null) FullyLoadedSwitch.FitFace(_menu, _versionFace, _versionLook, words);
            _menu.text = words;
            _menuWords = words;
            var box = _menu.rectTransform;
            box.sizeDelta = new Vector2(_menu.GetPreferredValues(words).x + 4f, box.sizeDelta.y);
        }
        _menuAt = Time.frameCount;
    }

    /// <summary>Beside the game's own version, in its face, size and colour; under the logo's line if the menu has none.</summary>
    private static void BuildMenu(Transform menu)
    {
        _menu = null;
        _version = null;
        _versionFace = null;
        _versionLook = null;
        _menuWords = null;

        var found = menu.Find(VersionName);
        var version = found != null ? found.GetComponent<TMP_Text>() : null;
        if (version != null)
        {
            var text = Line(found, version.font, version.fontSize, version.color);
            text.fontSharedMaterial = version.fontSharedMaterial;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            var box = text.rectTransform;
            box.anchorMin = box.anchorMax = box.pivot = Vector2.zero;
            box.sizeDelta = new Vector2(300f, version.rectTransform.rect.height);
            box.anchoredPosition = new Vector2(version.preferredWidth + VersionGap, 0f);

            _menu = text;
            _version = version;
            _versionFace = version.font;
            _versionLook = version.fontSharedMaterial;
            _menuOn = menu.Pointer;
            Plugin.Log.LogInfo("[version] the version is beside the game's own on the main menu");
            return;
        }

        var banner = LogoMark.Banner;
        if (banner == null)
        {
            Plugin.Log.LogWarning($"[version] the main menu has no {VersionName} and no logo line to go beside - the tag stays at the top");
            return;
        }

        var words = banner.Find("words")?.GetComponent<TMP_Text>();
        var under = Line(banner, words != null ? words.font : ModCanvas.GameFont(), UnderSize, ModCanvas.Cream);
        under.alignment = TextAlignmentOptions.Center;
        var place = under.rectTransform;
        place.anchorMin = place.anchorMax = new Vector2(0.5f, 0f);
        place.pivot = new Vector2(0.5f, 1f);
        place.sizeDelta = new Vector2(300f, UnderSize * 1.5f);
        place.anchoredPosition = new Vector2(0f, -2f);

        _menu = under;
        _menuOn = menu.Pointer;
        Plugin.Log.LogInfo($"[version] the main menu has no {VersionName} of its own: the version is under the logo's line");
    }

    // ------------------------------------------------------------------ a lobby

    private static void Lobby()
    {
        var room = LobbyController.Instance;
        if (room == null || Manager.Instance != null) return;

        var label = room.LoobyIdText;
        var bar = label != null ? label.transform.parent : null;
        if (bar == null) return;

        if (_lobby == null || _lobbyOn != bar.Pointer)
        {
            if (_lobbyRefused == bar.Pointer) return;
            _lobbyRefused = bar.Pointer;
            BuildLobby(bar, label);
            if (_lobby == null) return;
            _lobbyRefused = IntPtr.Zero;
        }

        string words = Words(_lobby.font, _lobbyName);
        if (words != _lobbyWords)
        {
            _lobby.text = words;
            _lobbyWords = words;
            var box = _lobby.rectTransform;
            box.sizeDelta = new Vector2(_lobby.GetPreferredValues(words).x + 4f, box.sizeDelta.y);
        }
        _lobbyAt = Time.frameCount;
    }

    /// <summary>
    /// In the bar along the bottom, just left of the divider left of its middle, in LOBBY ID's own
    /// type: the name in its caption's colour, the version in the number's.
    /// </summary>
    private static void BuildLobby(Transform bar, TMP_Text number)
    {
        _lobby = null;
        _lobbyWords = null;

        var caption = bar.Find(CaptionName)?.GetComponent<TMP_Text>();
        var like = caption ?? number;
        var barBox = bar.GetComponent<RectTransform>();
        if (like == null || barBox == null)
        {
            Plugin.Log.LogWarning("[version] the lobby's bar has no LOBBY ID to match - the tag stays at the top");
            return;
        }

        var text = Line(bar, like.font, like.fontSize, number != null ? number.color : Color.white);
        text.fontSharedMaterial = like.fontSharedMaterial;
        text.alignment = TextAlignmentOptions.MidlineRight;

        var divider = bar.Find(DividerName)?.GetComponent<RectTransform>();
        float x = divider != null ? Middle(divider, barBox).x : DividerAt;
        float y = Middle(like.rectTransform, barBox).y;

        var box = text.rectTransform;
        box.anchorMin = box.anchorMax = new Vector2(0.5f, 0.5f);
        box.pivot = new Vector2(1f, 0.5f);
        box.sizeDelta = new Vector2(300f, like.rectTransform.rect.height);
        box.anchoredPosition = new Vector2(x - DividerGap, y);

        _lobbyName = caption != null ? "#" + ColorUtility.ToHtmlStringRGB(caption.color) : ModCanvas.GoldTag;
        _lobby = text;
        _lobbyOn = bar.Pointer;
        Plugin.Log.LogInfo($"[version] the version is in the lobby's bar{(divider != null ? "" : " (its divider was not found)")}");
    }

    // ------------------------------------------------------------------ the lobby list

    private static void List()
    {
        var list = LobbyListManager.instance;
        var panel = list != null ? QuickMatch.ListPanel(list) : null;
        if (panel == null || !panel.gameObject.activeInHierarchy || NetworkActive()) return;
        _listOpenAt = Time.frameCount;

        var footer = LobbyFooter.Of(list);
        if (footer == null) return;

        if (_list == null || _listOn != footer.Pointer)
        {
            if (_listRefused == footer.Pointer) return;
            _listRefused = footer.Pointer;
            BuildList(footer);
            if (_list == null) return;
            _listRefused = IntPtr.Zero;
        }

        string words = Words(_list.font, ModCanvas.GoldTag);
        if (words != _listWords)
        {
            _list.text = words;
            _listWords = words;
            var box = _list.rectTransform;
            box.sizeDelta = new Vector2(_list.GetPreferredValues(words).x + 4f, box.sizeDelta.y);
        }

        // Only where it is free: a language whose buttons run long, or a narrow screen, could bring
        // QUICK JOIN up to it. Then it hides, and the tag says it instead.
        var row = LobbyFooter.Row(footer);
        bool free = row != null || (Clear(_list.rectTransform, LobbyFooter.Button(footer, LobbyFooter.QuickJoin)) &&
                                    Clear(_list.rectTransform, LobbyFooter.Button(footer, LobbyFooter.JoinWithId)));
        for (int i = 0; row != null && free && i < row.childCount; i++) free = Clear(_list.rectTransform, row.GetChild(i));
        if (_list.gameObject.activeSelf != free) _list.gameObject.SetActive(free);
        if (!free)
        {
            if (!_saidCrowded) Plugin.Log.LogInfo("[version] the lobby list's footer has no room for the version - the tag says it");
            _saidCrowded = true;
            return;
        }
        _listAt = Time.frameCount;
    }

    /// <summary>At the right end of the list's footer, on the line of its buttons, in their type and smaller.</summary>
    private static void BuildList(Transform footer)
    {
        _list = null;
        _listWords = null;

        var id = LobbyFooter.Button(footer, LobbyFooter.JoinWithId);
        var like = (id ?? LobbyFooter.Button(footer, LobbyFooter.QuickJoin))?.GetComponentInChildren<TMP_Text>(true);
        var left = LobbyFooter.Row(footer) ?? id;   // the row starts where its first button does
        var footBox = footer.GetComponent<RectTransform>();
        if (like == null || footBox == null)
        {
            Plugin.Log.LogWarning("[version] the lobby list's footer has no button to match - the tag stays at the top");
            return;
        }

        var text = Line(footer, like.font, like.fontSize * FooterScale, like.color);
        text.fontSharedMaterial = like.fontSharedMaterial;
        text.alignment = TextAlignmentOptions.MidlineRight;

        // As far in from the right as the first button is from the left, on its line.
        float inset = FooterInset, y = 0f;
        if (left != null)
        {
            var leftBox = left.GetComponent<RectTransform>();
            leftBox.GetWorldCorners(_corners);
            var low = footBox.InverseTransformPoint(_corners[0]);
            inset = low.x - footBox.rect.xMin;
            y = Middle(leftBox, footBox).y;
        }

        var box = text.rectTransform;
        box.anchorMin = box.anchorMax = new Vector2(1f, 0.5f);
        box.pivot = new Vector2(1f, 0.5f);
        box.sizeDelta = new Vector2(300f, like.fontSize);
        box.anchoredPosition = new Vector2(-inset, y);

        _list = text;
        _listOn = footer.Pointer;
        Plugin.Log.LogInfo("[version] the version is at the right of the lobby list's footer");
    }

    /// <summary>Whether a part of the footer, if it is up, stays this far from the line.</summary>
    private static bool Clear(RectTransform line, Transform other)
    {
        var part = other != null && other.gameObject.activeInHierarchy ? other.GetComponent<RectTransform>() : null;
        if (part == null) return true;

        line.GetWorldCorners(_corners);
        float left = _corners[0].x, low = _corners[0].y, high = _corners[2].y;
        float room = FooterRoom * line.lossyScale.x;
        part.GetWorldCorners(_corners);
        bool apart = _corners[2].x + room <= left || _corners[0].y >= high || _corners[2].y <= low;
        return apart;
    }

    // ------------------------------------------------------------------ for the test driver

    /// <summary>Which lines are up now, and where each one's letters are on the screen, beside the game's version's.</summary>
    internal static string Describe()
    {
        var said = new System.Text.StringBuilder();
        said.Append($"menu {(MenuUp ? Where(_menu) : "not up")}");
        if (MenuUp && _version != null) said.Append($" (the game's version {Where(_version)})");
        said.Append($"; lobby {(LobbyUp ? Where(_lobby) : "not up")}; list {(ListOpen ? (ListUp ? Where(_list) : "open, no line") : "shut")}");
        return said.ToString();
    }

    /// <summary>A text's letters on the screen, from its top left, in pixels.</summary>
    private static string Where(TMP_Text text)
    {
        if (text == null) return "gone";
        var b = text.textBounds;
        var low = text.rectTransform.TransformPoint(b.min);
        var high = text.rectTransform.TransformPoint(b.max);
        return $"x {low.x:0}-{high.x:0} y {Screen.height - high.y:0}-{Screen.height - low.y:0}";
    }

    // ------------------------------------------------------------------ parts

    private static bool NetworkActive() => Mirror.NetworkClient.active || Mirror.NetworkServer.active;

    /// <summary>A part's middle, as an anchored place in the middle of another part it shares a canvas with.</summary>
    private static Vector2 Middle(RectTransform part, RectTransform within)
    {
        part.GetWorldCorners(_corners);
        var mid = within.InverseTransformPoint((_corners[0] + _corners[2]) / 2f);
        return new Vector2(mid.x - within.rect.center.x, mid.y - within.rect.center.y);
    }

    /// <summary>A line of text on a part of the game's, in the face, size and colour given. It takes no clicks.</summary>
    private static TextMeshProUGUI Line(Transform parent, TMP_FontAsset face, float size, Color colour)
    {
        var go = new GameObject(Name) { layer = parent.gameObject.layer };
        var box = go.AddComponent<RectTransform>();
        box.SetParent(parent, false);

        var text = go.AddComponent<TextMeshProUGUI>();
        text.font = face;
        text.fontSize = size;
        text.color = colour;
        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Overflow;
        text.richText = true;   // the mod's own words only: the colour of the name
        text.raycastTarget = false;
        return text;
    }
}
