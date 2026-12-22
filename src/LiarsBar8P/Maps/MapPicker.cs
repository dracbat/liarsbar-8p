using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Mirror;
using TMPro;
using UnityEngine;

namespace LiarsBar8P.Maps;

/// <summary>
/// The lobby's MAP strip (design §3): MAP, the table's map between two arrows, a picture of it, a
/// line about it, and a status line saying who will see it. Everyone at a FULLY LOADED table sees
/// which map the table plays; only the host gets the arrows, the way the game shows its own deck
/// arrows and the house rules' arrows only to the host.
///
/// Made from the same lobby pieces as the house rules row (<see cref="RuleRow"/>): the bar picker's
/// arrows, shut while the lobby is up, and the LOBBY ID label, through <see cref="UiClone"/>. It
/// stands at the bottom right, beside the game's own SWITCH BAR button and above the bottom bar
/// that carries the game's bar name, left of the column of REMOVE BOT, ADD BOT and INVITE. In the
/// lobby shots at 4 and 8 players nothing of the game's is drawn there: the name plates are up by
/// the heads, the feet end well above it, and the lobby camera keeps its height on a wider screen,
/// so a wider screen only moves the strip further from the characters. Tied to the bottom right
/// corner, it follows that corner at 16:10 and ultrawide.
///
/// The stepping order is STOCK (the game's own bar, its name read off the game's bar name), then
/// RANDOM when there are two maps or more, then the maps in <c>maps.json</c> order. The pick itself
/// is <see cref="MapSync"/>'s: this class only asks for it, shows what the table will play, and
/// overwrites the game's bar name with the map's name on every copy that will show the map.
///
/// The game's own SWITCH BAR button stays. When the host switches the bar with it while a map is
/// picked, the bar no longer is the map's base, so the pick goes back to STOCK and keeps the bar the
/// host just chose (the game saved that click itself; nothing here undoes it).
///
/// Mouse only, as the house rules row: a controller's D-pad belongs to the wardrobe. Anything that
/// fails leaves no strip in this lobby and the table on STOCK; the rest of the maps carry on.
/// </summary>
internal static partial class MapPicker
{
    // The lobby's own pieces the strip is made of: the same ones as RuleRow's.
    private const string LeftArrow = "SelectBarPannel/LeftArrow";
    private const string RightArrow = "SelectBarPannel/RightArrow";
    private const string Label = "Alt/LobbyID (1)";
    private const string Under = "SelectBarButton";

    // Bottom right, in the canvas's 1080 units: clear of INVITE's column (85 wide at the right edge)
    // and above the bottom bar (35 high).
    private const float Wide = 380f;
    private const float FromRight = 112f;
    private const float FromBottom = 44f;

    private const float TitleHigh = 20f;
    private const float NameHigh = 36f;
    private const float Gap = 4f;
    private const float ThumbWide = 144f;      // 16:9, a quarter of the 512x288 picture's size
    private const float ThumbHigh = 81f;
    private const float WordsOnlyHigh = 40f;   // RANDOM's line: two lines at full width
    private const float StatusHigh = 36f;
    private const float ArrowWide = 31f;
    private const float ArrowHigh = 35f;
    private const float TitleSize = 16f;
    private const float NameSize = 22f;
    private const float LineSize = 15f;
    private const float StatusSize = 14f;

    /// <summary>A description longer than this is cut: the line is a teaser, not a page.</summary>
    private const int LongestLine = 180;

    /// <summary>After this many failures in a row, the strip goes for this lobby.</summary>
    private const int FailLimit = 3;

    private static readonly Color CardColour = new(0.06f, 0.05f, 0.04f, 0.85f);

    private static RectTransform _strip, _body, _thumbBox, _descBox, _statusBox;
    private static TextMeshProUGUI _title, _name, _desc, _status, _card;
    private static UnityEngine.UI.RawImage _thumb;
    private static UnityEngine.UI.Button _left, _right;
    private static string _said;
    private static bool _broken;
    private static int _fails, _frameFails;

    // The game's bar name: what this copy wants it to say (null: the game's own), what was last
    // written over it, and the game's own words, put back when the map goes.
    private static string _nameWanted, _nameWritten, _gameName;
    private static BarLabelStyle _barLabelStyle;

    // Only the custom name needs fitting. Keep every changed setting on the actual label so a new
    // lobby, STOCK, or a failed picker can put the game's label back exactly as it was.
    private sealed class BarLabelStyle
    {
        internal readonly TMP_Text Label;
        private readonly float _size, _min, _max;
        private readonly bool _auto, _wrap;
        private readonly TextOverflowModes _overflow;

        internal BarLabelStyle(TMP_Text label)
        {
            Label = label;
            _size = label.fontSize;
            _min = label.fontSizeMin;
            _max = label.fontSizeMax;
            _auto = label.enableAutoSizing;
            _wrap = label.enableWordWrapping;
            _overflow = label.overflowMode;
        }

        internal void Fit()
        {
            float max = _auto ? _max : _size;
            Label.enableWordWrapping = false;
            Label.fontSizeMax = max;
            Label.fontSizeMin = Mathf.Min(12f, max);
            Label.enableAutoSizing = true;
            Label.overflowMode = TextOverflowModes.Ellipsis;
        }

        internal void Restore()
        {
            Label.enableAutoSizing = _auto;
            Label.fontSize = _size;
            Label.fontSizeMin = _min;
            Label.fontSizeMax = _max;
            Label.enableWordWrapping = _wrap;
            Label.overflowMode = _overflow;
        }
    }

    /// <summary>Whether the strip is on screen now, for the test driver.</summary>
    internal static bool Up => _strip != null && _strip.gameObject.activeInHierarchy;

    static partial void InstallPart(Func<Type, string, bool, bool> apply)
    {
        // Not needed for the feature: without the strip a guest still sees the host's map, and a
        // host without arrows simply plays STOCK.
        apply(typeof(Build), "maps: the lobby's MAP strip", false);
        apply(typeof(BarName), "maps: the map's name on the lobby's bar name", false);
        Watch();
    }

    static partial void TickPart()
    {
        // The bar name, the loading picture and the SWITCH BAR watch work without the strip too.
        if (_broken) return;
        try
        {
            Tick(LobbyController.Instance);
            _fails = 0;
        }
        catch (Exception e)
        {
            if (++_fails >= FailLimit) Break($"the strip failed {FailLimit} times: {e.Message}");
            else MapApi.Log($"picker tick failed: {e.Message}");
        }
    }

    // ------------------------------------------------------------------ building

    [HarmonyPatch]
    internal static class Build
    {
        [HarmonyPostfix]
        [HarmonyPatch(typeof(LobbyController), nameof(LobbyController.Start))]
        private static void Started(LobbyController __instance)
        {
            try { Make(__instance); }
            catch (Exception e)
            {
                Drop();
                Plugin.Log.LogWarning($"{MapApi.Tag} no MAP strip in this lobby: {e.Message}");
            }

            // The picture over the loading video has its own try: either can fail without the other.
            try { MapThumb.BuildCover(__instance); }
            catch (Exception e) { Plugin.Log.LogWarning($"{MapApi.Tag} no map picture on the loading screen: {e.Message}"); }
        }
    }

    /// <summary>
    /// The game writes its bar name in its lobby Update; this runs after it, so the map's name stays
    /// on top on every copy that will show the map, and the game's own comes back when it goes.
    /// </summary>
    [HarmonyPatch]
    internal static class BarName
    {
        [HarmonyPostfix]
        [HarmonyPatch(typeof(LobbyController), nameof(LobbyController.Update))]
        private static void Updated(LobbyController __instance)
        {
            if (_frameFails >= FailLimit) return;
            try
            {
                Frame(__instance);
                _frameFails = 0;
            }
            catch (Exception e)
            {
                if (++_frameFails >= FailLimit)
                {
                    RestoreBarLabel();
                    Plugin.Log.LogWarning($"{MapApi.Tag} the bar name is left to the game from now on: {e.Message}");
                }
            }
        }
    }

    /// <summary>A new lobby screen: a new strip. A failure leaves none and logs why.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Make(LobbyController room)
    {
        Drop();
        _broken = false;
        _fails = _frameFails = 0;
        _nameWanted = _nameWritten = _gameName = null;
        if (room == null || RankedGuard.Near) return;

        var label = room.LoobyIdText;
        var canvas = label != null && label.canvas != null ? label.canvas.rootCanvas : null;
        var root = canvas != null ? canvas.transform : null;
        var left = root != null ? root.Find(LeftArrow) : null;
        var right = root != null ? root.Find(RightArrow) : null;
        var words = root != null ? root.Find(Label) : null;
        if (left == null || right == null || words == null)
        {
            MapApi.Log("the lobby screen is not laid out as expected - no MAP strip");
            return;
        }

        var go = new GameObject("LB8P_Map") { layer = 5 };
        var strip = go.AddComponent<RectTransform>();
        strip.SetParent(root, false);
        strip.anchorMin = strip.anchorMax = strip.pivot = new Vector2(1f, 0f);
        strip.sizeDelta = new Vector2(Wide, TitleHigh + NameHigh);
        strip.anchoredPosition = new Vector2(-FromRight, FromBottom);

        // Under everything the game draws after its bar button, its loading screen among them.
        var under = root.Find(Under);
        if (under != null) strip.SetSiblingIndex(under.GetSiblingIndex() + 1);

        try
        {
            if (!Fill(strip, words.gameObject, left.gameObject, right.gameObject))
            {
                UnityEngine.Object.Destroy(go);
                MapApi.Log("a piece of the MAP strip could not be copied - no MAP strip");
                return;
            }
        }
        catch
        {
            UnityEngine.Object.Destroy(go);
            throw;
        }

        go.SetActive(false);
        _strip = strip;
    }

    private static bool Fill(RectTransform strip, GameObject words, GameObject left, GameObject right)
    {
        _title = Text(words, strip, "title", TitleSize);
        _name = Text(words, strip, "name", NameSize);
        _left = Arrow(left, strip, "left", 0f, () => Pressed(-1));
        _right = Arrow(right, strip, "right", 1f, () => Pressed(1));
        if (_title == null || _name == null || _left == null || _right == null) return false;

        Top(_title.rectTransform, 0f, TitleHigh, 0f, 0f);
        _title.text = LiarsBar8P.Words.T(MapWords.Map);

        Top(_name.rectTransform, TitleHigh, NameHigh, ArrowWide + 6f, ArrowWide + 6f);
        _name.richText = true;
        _name.enableAutoSizing = true;
        _name.fontSizeMax = NameSize;
        _name.fontSizeMin = 14f;

        // The picture and the line beside it.
        var bodyGo = new GameObject("body") { layer = 5 };
        _body = bodyGo.AddComponent<RectTransform>();
        _body.SetParent(strip, false);
        Top(_body, TitleHigh + NameHigh + Gap, ThumbHigh, 0f, 0f);

        var boxGo = new GameObject("picture") { layer = 5 };
        _thumbBox = boxGo.AddComponent<RectTransform>();
        _thumbBox.SetParent(_body, false);
        _thumbBox.anchorMin = _thumbBox.anchorMax = _thumbBox.pivot = new Vector2(0f, 1f);
        _thumbBox.sizeDelta = new Vector2(ThumbWide, ThumbHigh);
        _thumbBox.anchoredPosition = Vector2.zero;
        var back = boxGo.AddComponent<UnityEngine.UI.Image>();
        back.color = CardColour;
        back.raycastTarget = false;

        var picGo = new GameObject("thumb") { layer = 5 };
        var pic = picGo.AddComponent<RectTransform>();
        pic.SetParent(_thumbBox, false);
        Stretch(pic);
        _thumb = picGo.AddComponent<UnityEngine.UI.RawImage>();
        _thumb.raycastTarget = false;
        picGo.SetActive(false);

        // A map with no picture gets a plain card with its name (design §1.4).
        _card = Text(words, _thumbBox, "card", LineSize);
        if (_card == null) return false;
        Stretch(_card.rectTransform);
        _card.enableWordWrapping = true;
        _card.enableAutoSizing = true;
        _card.fontSizeMax = LineSize;
        _card.fontSizeMin = 10f;
        _card.richText = false;
        _card.color = ModCanvas.Cream;

        _desc = Text(words, _body, "description", LineSize);
        if (_desc == null) return false;
        _descBox = _desc.rectTransform;
        _desc.alignment = TextAlignmentOptions.TopLeft;
        _desc.enableWordWrapping = true;
        _desc.enableAutoSizing = true;
        _desc.fontSizeMax = LineSize;
        _desc.fontSizeMin = 11f;
        _desc.overflowMode = TextOverflowModes.Ellipsis;
        _desc.richText = false;
        _desc.color = ModCanvas.Cream;

        _status = Text(words, strip, "status", StatusSize);
        if (_status == null) return false;
        _statusBox = _status.rectTransform;
        _status.alignment = TextAlignmentOptions.Top;
        _status.enableWordWrapping = true;
        _status.enableAutoSizing = true;
        _status.fontSizeMax = StatusSize;
        _status.fontSizeMin = 11f;
        _status.overflowMode = TextOverflowModes.Ellipsis;
        _status.richText = false;
        return true;
    }

    /// <summary>A box hung from the top of its parent: at <paramref name="from"/> down, this high, inset at the sides.</summary>
    private static void Top(RectTransform box, float from, float high, float inLeft, float inRight)
    {
        box.anchorMin = new Vector2(0f, 1f);
        box.anchorMax = new Vector2(1f, 1f);
        box.pivot = new Vector2(0.5f, 1f);
        box.sizeDelta = new Vector2(-(inLeft + inRight), high);
        box.anchoredPosition = new Vector2((inLeft - inRight) / 2f, -from);
    }

    private static void Stretch(RectTransform box)
    {
        box.anchorMin = Vector2.zero;
        box.anchorMax = Vector2.one;
        box.pivot = new Vector2(0.5f, 0.5f);
        box.sizeDelta = Vector2.zero;
        box.anchoredPosition = Vector2.zero;
    }

    private static TextMeshProUGUI Text(GameObject like, Transform parent, string name, float size)
    {
        var copy = UiClone.Make(like, parent, name);
        var text = copy != null ? copy.GetComponent<TextMeshProUGUI>() : null;
        if (text == null) return null;

        text.fontSize = size;
        text.alignment = TextAlignmentOptions.Center;
        text.enableWordWrapping = false;
        text.raycastTarget = false;
        return text;
    }

    private static UnityEngine.UI.Button Arrow(GameObject like, Transform parent, string name, float side, Action click)
    {
        var copy = UiClone.Make(like, parent, name, click);
        var button = copy != null ? copy.GetComponent<UnityEngine.UI.Button>() : null;
        if (button == null) return null;

        // Beside the name, level with it.
        var box = copy.GetComponent<RectTransform>();
        box.anchorMin = box.anchorMax = box.pivot = new Vector2(side, 1f);
        box.sizeDelta = new Vector2(ArrowWide, ArrowHigh);
        box.anchoredPosition = new Vector2(0f, -(TitleHigh + (NameHigh - ArrowHigh) / 2f));
        return button;
    }

    private static void Drop()
    {
        RestoreBarLabel();
        if (_strip != null)
        {
            try { UnityEngine.Object.Destroy(_strip.gameObject); } catch { }
        }
        _strip = _body = _thumbBox = _descBox = _statusBox = null;
        _title = _name = _desc = _status = _card = null;
        _thumb = null;
        _left = _right = null;
        _said = null;
    }

    /// <summary>
    /// The strip went wrong more than once: it goes for this lobby, and a host's custom pick goes back
    /// to STOCK, so the table never plays a map its host can no longer see or change.
    /// </summary>
    private static void Break(string why)
    {
        _broken = true;
        MapApi.Log($"the MAP strip is off for this lobby: {why}");
        try
        {
            if (NetworkServer.active && MapSync.Picked != MapApi.StockId)
                MapSync.PickerPick(MapApi.StockId, true, out _);
        }
        catch { }
        Drop();
        _nameWanted = null;
        try { MapThumb.Cover(null); } catch { }
    }

    // ------------------------------------------------------------------ the 4 Hz upkeep

    /// <summary>On or off, the arrows for the host, the words, the picture, and the SWITCH BAR watch.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Tick(LobbyController room)
    {
        var nm = NetworkManager.singleton != null ? NetworkManager.singleton.TryCast<CustomNetworkManager>() : null;
        bool lobby = room != null && !RankedGuard.Near && Table.Modded && Manager.Instance == null &&
                     nm != null && !nm.Matchmaking && !nm.isVelvetRoom && !ArenaGuard.InArena &&
                     FeatureHealth.On(Feature.Maps);

        string shown = MapSync.Shown ?? MapApi.StockId;
        string live = MapSync.Live ?? shown;

        // With no map installed and none picked by the host, the lobby is v3.3.1's: no strip.
        bool show = lobby && (MapRegistry.Count > 0 || shown != MapApi.StockId);
        if (_strip != null && _strip.gameObject.activeSelf != show) _strip.gameObject.SetActive(show);

        // The map's name over the game's bar name and its picture over the loading video, on every
        // copy that will show it, strip or no strip (the loading screen comes after the lock).
        MapDefinition liveDef = null;
        bool mine = lobby && MapApi.IsMapId(live, true) && Sees(live, out liveDef, out _);
        _nameWanted = mine ? Clean(liveDef.Name, MapApi.MaxIdLength + 16) : null;
        if (_nameWanted == null) RestoreBarLabel();
        MapThumb.Cover(mine ? MapThumb.For(liveDef) : null);

        if (!show || _strip == null) return;

        bool host = NetworkServer.active;
        bool arrows = host && !HouseRules.Locked(room) && MapApi.Enabled && MapRegistry.Count > 0 && MapSync.PickerCanPick();
        if (_left.gameObject.activeSelf != arrows) _left.gameObject.SetActive(arrows);
        if (_right.gameObject.activeSelf != arrows) _right.gameObject.SetActive(arrows);

        Show(room, shown, host, arrows);
    }

    /// <summary>The words and the picture for the table's map, as this copy sees it.</summary>
    private static void Show(LobbyController room, string shown, bool host, bool arrows)
    {
        string heading = LiarsBar8P.Words.T(MapWords.Map);
        if (_title.text != heading) _title.text = heading;

        string name, desc = null, status = null, card = null;
        bool warn = false, picture = false;
        Texture2D tex = null;

        if (shown == MapApi.StockId)
        {
            // The game's own bar, by the name the game gives it.
            name = GameBarName(room);
        }
        else if (shown == MapApi.RandomId)
        {
            name = LiarsBar8P.Words.T(MapWords.Random);
            desc = LiarsBar8P.Words.T(MapWords.RandomHelp);
        }
        else
        {
            bool sees = Sees(shown, out var def, out string why);
            name = def != null ? Clean(def.Name, MapApi.MaxIdLength + 16) : MapSync.PickerShownName(shown);
            desc = def != null ? Clean(def.PickerDescription(Tongue()), LongestLine) : null;
            picture = true;
            tex = def != null ? MapThumb.For(def) : null;
            card = tex == null ? name : null;

            if (!sees)
            {
                status = LiarsBar8P.Words.F(MapWords.YouSeeBar, LiarsBar8P.Words.T(why));
                warn = true;
            }
            else if (host)
            {
                int others = MapSync.PickerOthersSeeBar();
                if (others == 0) status = LiarsBar8P.Words.T(MapWords.EveryoneSees);
                else if (others > 0)
                {
                    status = LiarsBar8P.Words.N(MapWords.OthersSeeBarOne, MapWords.OthersSeeBarMany, others);
                    warn = true;
                }
            }
        }

        string words = $"<color=#FFEF83>I</color>  {name}  <color=#FFEF83>I</color>";
        if (_name.text != words) _name.text = words;

        Lay(picture, tex, card, desc, status, warn);

        string said = $"{shown} as '{name}'{(arrows ? ", host" : "")}{(picture ? (tex != null ? ", picture" : ", card") : "")}" +
                      $"{(status != null ? $", status '{status}'" : "")}";
        if (said != _said)
        {
            _said = said;
            MapApi.Log($"lobby strip shows {said}");
        }
    }

    /// <summary>Places the body and the status line, and sizes the strip to them, its foot fixed.</summary>
    private static void Lay(bool picture, Texture2D tex, string card, string desc, string status, bool warn)
    {
        float y = TitleHigh + NameHigh;

        bool body = picture || !string.IsNullOrEmpty(desc);
        if (_body.gameObject.activeSelf != body) _body.gameObject.SetActive(body);
        if (body)
        {
            float high = picture ? ThumbHigh : WordsOnlyHigh;
            y += Gap;
            Top(_body, y, high, 0f, 0f);
            y += high;

            if (_thumbBox.gameObject.activeSelf != picture) _thumbBox.gameObject.SetActive(picture);
            if (picture)
            {
                var pic = _thumb.gameObject;
                if (tex != null)
                {
                    if (_thumb.texture == null || _thumb.texture.Pointer != tex.Pointer) _thumb.texture = tex;
                    if (!pic.activeSelf) pic.SetActive(true);
                }
                else if (pic.activeSelf) pic.SetActive(false);

                bool showCard = tex == null && !string.IsNullOrEmpty(card);
                if (_card.gameObject.activeSelf != showCard) _card.gameObject.SetActive(showCard);
                if (showCard && _card.text != card) _card.text = card;
            }

            // The line beside the picture, or the strip's whole width without one.
            float inLeft = picture ? ThumbWide + 8f : 0f;
            _descBox.anchorMin = new Vector2(0f, 0f);
            _descBox.anchorMax = new Vector2(1f, 1f);
            _descBox.pivot = new Vector2(0.5f, 0.5f);
            _descBox.sizeDelta = new Vector2(-inLeft, 0f);
            _descBox.anchoredPosition = new Vector2(inLeft / 2f, 0f);
            _desc.alignment = picture ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.Top;

            string line = desc ?? "";
            if (_desc.text != line) _desc.text = line;
        }

        bool hasStatus = !string.IsNullOrEmpty(status);
        if (_status.gameObject.activeSelf != hasStatus) _status.gameObject.SetActive(hasStatus);
        if (hasStatus)
        {
            y += Gap;
            Top(_statusBox, y, StatusHigh, 0f, 0f);
            y += StatusHigh;
            if (_status.text != status) _status.text = status;
            var colour = warn ? ModCanvas.Warning : ModCanvas.Cream;
            if (_status.color != colour) _status.color = colour;
        }

        if (Mathf.Abs(_strip.sizeDelta.y - y) > 0.5f) _strip.sizeDelta = new Vector2(Wide, y);
    }

    // ------------------------------------------------------------------ what this copy will see

    /// <summary>
    /// Whether this copy will show <paramref name="id"/>, and if not, the reason (a
    /// <see cref="MapWords"/> reason key). Worked out from the registry and the player's setting;
    /// <see cref="MapSync"/> has the last word, as it knows the host's version of the map.
    /// </summary>
    private static bool Sees(string id, out MapDefinition def, out string why)
    {
        bool found = MapRegistry.TryGet(id, out def, out why);
        bool sees = found && MapApi.Enabled && FeatureHealth.On(Feature.Maps);
        if (found && !MapApi.Enabled) why = MapWords.MapsOff;
        else if (found && !sees) why = MapWords.CouldNotLoad;

        MapSync.PickerLocalView(id, ref sees, ref why);
        if (sees && def == null) sees = false;           // nothing to name or show
        if (sees) why = null;
        else if (string.IsNullOrEmpty(why)) why = MapWords.CouldNotLoad;
        return sees;
    }

    /// <summary>The game's own name for its bar: what it last wrote, before any map's name went over it.</summary>
    private static string GameBarName(LobbyController room)
    {
        if (_gameName != null) return Clean(_gameName, 40);
        try
        {
            var label = room != null ? room.MapName : null;
            if (label != null) return Clean(label.text, 40);
        }
        catch { }
        return "";
    }

    private static string Tongue() => LiarsBar8P.Words.Now switch
    {
        LiarsBar8P.Tongue.Tr => "tr",
        LiarsBar8P.Tongue.Ru => "ru",
        LiarsBar8P.Tongue.Zh => "zh-Hans",
        _ => "en",
    };

    /// <summary>
    /// Words from a file or the network, made safe for a text box: no markup (the name box reads
    /// colour tags for its bars), no line breaks in a name, and no longer than <paramref name="most"/>.
    /// </summary>
    internal static string Clean(string text, int most)
    {
        if (string.IsNullOrEmpty(text)) return text ?? "";
        var sb = new System.Text.StringBuilder(Math.Min(text.Length, most));
        foreach (char c in text)
        {
            if (sb.Length >= most) break;
            if (c == '<' || c == '>') continue;
            sb.Append(c == '\r' || c == '\n' || c == '\t' ? ' ' : c);
        }
        return sb.ToString().Trim();
    }

    // ------------------------------------------------------------------ every frame, after the game's lobby Update

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Frame(LobbyController room)
    {
        // The 4 Hz upkeep does not run in the Arena; the strip must not stay up there.
        if (_strip != null && _strip.gameObject.activeSelf && ArenaGuard.InArena) _strip.gameObject.SetActive(false);

        var label = room != null ? room.MapName : null;
        if (_barLabelStyle != null && (_barLabelStyle.Label == null || label == null || _barLabelStyle.Label.Pointer != label.Pointer))
            RestoreBarLabel();
        if (label == null) return;
        string now = label.text;

        if (_nameWanted == null)
        {
            RestoreBarLabel();
            _gameName = label.text;
            return;
        }

        _barLabelStyle ??= new BarLabelStyle(label);
        _barLabelStyle.Fit();
        if (now != _nameWanted)
        {
            if (now != _nameWritten) _gameName = now;     // the game wrote its own again
            label.text = _nameWanted;
        }
        _nameWritten = _nameWanted;
    }

    private static void RestoreBarLabel()
    {
        var style = _barLabelStyle;
        if (style == null) return;
        try
        {
            if (style.Label != null)
            {
                style.Restore();
                if (_nameWritten != null && style.Label.text == _nameWritten && _gameName != null)
                    style.Label.text = _gameName;
            }
        }
        catch (Exception e) { MapApi.Log($"the game's bar label could not be restored: {e.Message}"); }
        finally
        {
            _barLabelStyle = null;
            _nameWritten = _gameName = null;
        }
    }

    // ------------------------------------------------------------------ the game's SWITCH BAR button
    //
    // Merged with maps:sync: MapSync.WatchTheBarButton already sends the pick back to STOCK on the bar
    // the host clicked (it knows the bar it stepped to), so the picker has no watch of its own.

    // ------------------------------------------------------------------ the host's arrows
    //
    // The order is MapSync.Order(): STOCK, RANDOM (two maps or more), then the maps in maps.json order,
    // so the arrows, the driver and the harness all step the same list.

    /// <summary>
    /// No sound of its own: the arrows copied from the bar picker click through the game's own
    /// button feel, as the house rules' do.
    /// </summary>
    private static void Pressed(int by)
    {
        try
        {
            // MapSync logs why a step was refused (PickAs), so nothing more to say here.
            MapSync.Step(by);
            Tick(LobbyController.Instance);
        }
        catch (Exception e) { MapApi.Log($"could not change the map: {e.Message}"); }
    }

    // ------------------------------------------------------------------ the three rows on the FULLY LOADED tab

    /// <summary>
    /// CUSTOM MAPS, MAP EFFECTS and MAP MUSIC write their settings themselves (SettingsTabRows). What a change
    /// does here: it is logged, the strip says so at once, and a host who turns CUSTOM MAPS off
    /// takes the table back to STOCK (with the stock bar the host had), since they would no longer
    /// see the map they picked. MAP EFFECTS is the loader's and MAP MUSIC is MapMusic's, each read
    /// at its next look.
    /// </summary>
    private static void Watch()
    {
        if (Plugin.CustomMaps != null) Plugin.CustomMaps.SettingChanged += (_, _) => Changed("Custom Maps");
        if (Plugin.MapEffectsLevel != null) Plugin.MapEffectsLevel.SettingChanged += (_, _) => Changed("Map Effects");
        if (Plugin.MapMusic != null) Plugin.MapMusic.SettingChanged += (_, _) => Changed("Map Music");
    }

    private static void Changed(string row)
    {
        try
        {
            MapApi.Log($"{row} is now {(row == "Map Effects" ? MapApi.Effects.ToString() : (row == "Custom Maps" ? MapApi.Enabled : Plugin.MapMusic.Value) ? "On" : "Off")}");
            if (!MapApi.Enabled && NetworkServer.active && (MapSync.Picked ?? MapApi.StockId) != MapApi.StockId &&
                !HouseRules.Locked(LobbyController.Instance))
            {
                if (!MapSync.PickerPick(MapApi.StockId, false, out string why))
                    MapApi.Log($"could not go back to STOCK: {why}");
            }
            if (!_broken && _strip != null) Tick(LobbyController.Instance);
        }
        catch (Exception e) { MapApi.Log($"the {row} change was saved, but the lobby did not follow it: {e.Message}"); }
    }

    // ------------------------------------------------------------------ for the test driver

    /// <summary>Press one of the strip's own arrows, through its button, as a click would.</summary>
    internal static bool Press(int by)
    {
        var button = by < 0 ? _left : _right;
        if (button == null || !Up || !button.gameObject.activeInHierarchy) return false;
        button.onClick.Invoke();
        return true;
    }

    /// <summary>Where the strip is on screen, in pixels, and what it says.</summary>
    internal static string Describe()
    {
        if (_broken) return "the strip is off for this lobby";
        if (_strip == null) return "no strip in this lobby";
        if (!Up) return $"strip built, not shown; {MapThumb.Describe()}";

        var corners = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Vector3>(4);
        _strip.GetWorldCorners(corners);
        return $"strip at x {corners[0].x:0}..{corners[2].x:0}, y {corners[0].y:0}..{corners[2].y:0} of {Screen.width}x{Screen.height}, " +
               $"arrows {(_left.gameObject.activeSelf ? "on" : "off")}, saying {_said ?? "nothing yet"}; " +
               $"bar name {(_nameWanted != null ? $"'{_nameWanted}' over the game's '{_gameName}'" : "the game's own")}; {MapThumb.Describe()}";
    }
}

// ---------------------------------------------------------------------- what the picker asks the other parts
//
// The picker needs four answers from MapSync and two from the registry that MapApi.cs does not
// declare. They are asked through partial methods declared here: each "...Part" is filled in the
// owner's file (MapSync.cs, MapDefinition.cs) at the merge, and until then is compiled out and the
// picker uses the safe answer written beside it.

internal static partial class MapSync
{
    /// <summary>Whether the host may pick now (design §2.2's CanPick). Unanswered: no, and the strip has no arrows.</summary>
    internal static bool PickerCanPick()
    {
        bool can = false;
        PickerCanPickPart(ref can);
        return can;
    }

    /// <summary>
    /// The host's pick from the strip: <c>stock</c>, <c>random</c> or a map's ID. With
    /// <paramref name="keepGameBar"/> (the host switched the game's own bar, or the strip broke) a
    /// return to STOCK keeps the bar the game has now instead of the remembered one.
    /// </summary>
    internal static bool PickerPick(string id, bool keepGameBar, out string why)
    {
        bool done = false;
        string said = "custom maps are not in this build yet";
        PickerPickPart(id, keepGameBar, ref done, ref said);
        why = done ? null : said;
        return done;
    }

    /// <summary>On the host: how many others at the table will see the game's bar for the shown map (MapsHave). -1: not known.</summary>
    internal static int PickerOthersSeeBar()
    {
        int count = -1;
        PickerOthersSeeBarPart(ref count);
        return count;
    }

    /// <summary>
    /// Whether this copy will show <paramref name="id"/>: the picker's answer from the registry and
    /// the setting comes in, and MapSync may change it (a different version from the host's, a
    /// failed load) with a <see cref="MapWords"/> reason key.
    /// </summary>
    internal static void PickerLocalView(string id, ref bool sees, ref string why) => PickerLocalViewPart(id, ref sees, ref why);

    /// <summary>The name of a map this copy does not have: the host's, if it sent one, else the ID made readable.</summary>
    internal static string PickerShownName(string id)
    {
        string name = null;
        PickerShownNamePart(id, ref name);
        if (string.IsNullOrEmpty(name)) name = (id ?? "").Replace('_', ' ').Trim().ToUpperInvariant();
        return MapPicker.Clean(name, MapApi.MaxIdLength + 16);
    }

    static partial void PickerCanPickPart(ref bool can);
    static partial void PickerPickPart(string id, bool keepGameBar, ref bool done, ref string why);
    static partial void PickerOthersSeeBarPart(ref int count);
    static partial void PickerLocalViewPart(string id, ref bool sees, ref string why);
    static partial void PickerShownNamePart(string id, ref string name);
}

internal sealed partial class MapDefinition
{
    /// <summary>The map's line in <paramref name="tongue"/> (en, tr, ru, zh-Hans), English when that one is empty. Unanswered: none.</summary>
    internal string PickerDescription(string tongue)
    {
        string text = null, thumb = null;
        PickerTextPart(tongue, ref text, ref thumb);
        if (string.IsNullOrEmpty(text) && tongue != "en") PickerTextPart("en", ref text, ref thumb);
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    /// <summary>The picture's file name inside the maps folder (<c>maps.json</c>'s <c>thumb</c>). Unanswered: <c>thumbs/&lt;id&gt;.jpg</c>.</summary>
    internal string PickerThumbFile()
    {
        string text = null, thumb = null;
        PickerTextPart("en", ref text, ref thumb);
        return thumb;
    }

    partial void PickerTextPart(string tongue, ref string description, ref string thumbFile);
}

// ---------------------------------------------------------------------- the test kit's part (filled at the merge)

internal static partial class MapPicker
{
    /// <summary>
    /// <c>map pick &lt;id&gt;</c>: press the strip's own right arrow until the pick is <paramref name="id"/>, as a
    /// host's clicks would. Not done when the strip or its arrows are not up, so the driver uses the API.
    /// </summary>
    static partial void TestPressPart(string id, ref bool done, ref string said)
    {
        if (!Up || _right == null || !_right.gameObject.activeInHierarchy) { said = "the strip's arrows are not up"; return; }
        var order = MapSync.Order();
        if (!order.Contains(id)) { said = $"{id} is not in the strip's order ({string.Join(", ", order)})"; return; }
        for (int i = 0; i < order.Count && (MapSync.Picked ?? MapApi.StockId) != id; i++)
            if (!Press(1)) break;
        done = (MapSync.Picked ?? MapApi.StockId) == id;
        said = done ? $"pressed through the strip; {Describe()}" : $"the strip stopped at {MapSync.Picked}";
    }
}
