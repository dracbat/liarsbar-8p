using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LiarsBar8P;

/// <summary>
/// BOTS on the game's own HOST GAME screen: how many bots sit down when the lobby opens, 0 to 7.
///
/// A copy of the screen's LOBBY TYPE row, its label, its box and its dropdown (<see cref="UiClone"/>),
/// one row below it, so it looks, opens and steers with a pad as the game's own does. The frame
/// round the rows grows by one row to hold it, and the HOST arrow stays level with their middle.
/// 0, the default, hosts exactly as the game does. Above 0 a line under the row says what bots
/// mean for achievements (<see cref="AchievementGate"/>), and HOST seats that many bots once the
/// lobby is up (<see cref="Practice"/>).
///
/// The choice is kept in <c>practice.txt</c> beside the mod's other files. A test copy with a role
/// keeps a file of its own.
///
/// Shown only where bots can run on this copy: AllowBots on, the bots' seat patches in place, bots
/// on in the feature health, and at least one table whose bots are all in place. Hidden otherwise,
/// with the screen as the game made it, and HOST then hosts as the game does.
/// </summary>
internal static class PracticeRow
{
    // Every word a player sees from this class. The numbers are the dropdown's own choices.
    private const string LabelWords = "BOTS:";
    private const string NoteWords = "Achievements don't count while a bot is at the table.";

    /// <summary>The most bots a host can ask for: every seat of eight but their own.</summary>
    internal const int Most = 7;

    private const string RowName = "LB8P_BotsRow";
    private const string NoteName = "LB8P_BotsNote";
    private const string FileName = "practice.txt";
    private const string Folder = "LiarsBar8P";

    /// <summary>The line under the row: smaller than the labels, a little quieter, and a gap below the row.</summary>
    private const float NoteSize = 22f;
    private const float NoteHeight = 30f;
    private const float NoteGap = 4f;
    private const float NoteAlpha = 0.8f;

    /// <summary>A part of the screen moved or stretched to make room for the row: as the game made it, and grown.</summary>
    private sealed class Part
    {
        internal RectTransform Rect;
        internal Vector2 At, Size, GrownAt, GrownSize;
    }

    private static readonly List<Part> _parts = new();
    private static bool _grown;

    private static GameObject _screen, _row, _note;
    private static IntPtr _builtOn, _refusedOn;
    private static TMP_Dropdown _pick, _type;
    private static TMP_Text _label, _noteText;
    private static TMP_FontAsset _face;
    private static Material _faceMat;
    private static Navigation _typeWay;
    private static bool _steered;
    private static string _saidHidden;

    // The choice, as the file keeps it.
    private static bool _loaded;
    private static int _bots;
    private static string _path;
    private static bool _testFile;

    /// <summary>The bots HOST seats: the row's count while it is on the screen, else none.</summary>
    internal static int Chosen => _row != null && _row.activeInHierarchy ? Mathf.Clamp(_bots, 0, MostNow) : 0;

    /// <summary>The most a table here takes: every seat but the host's, one fewer where a bot cannot give its seat up.</summary>
    private static int MostNow => Mathf.Clamp(Limits.Max - 1 - (BotLobby.ArrivalOn ? 0 : 1), 1, Most);

    // ------------------------------------------------------------------ the screen

    /// <summary>The host screen opening: the row is made on it the first time, and shown or hidden every time.</summary>
    [HarmonyPatch]
    internal static class HostScreen
    {
        [HarmonyPostfix]
        [HarmonyPatch(typeof(CreateLobby), nameof(CreateLobby.OnEnable))]
        private static void Opened(CreateLobby __instance)
        {
            try
            {
                if (__instance == null) return;
                _screen = __instance.gameObject;
                Refresh();
            }
            catch (Exception e) { Plugin.Log.LogWarning($"[practice] the BOTS row could not be set up: {e.Message}"); }
        }
    }

    /// <summary>From <see cref="ModTicker"/>: while the host screen is open, the row as bots can run now, its words and its line.</summary>
    internal static void Tick()
    {
        if (_screen == null || !_screen.activeInHierarchy) return;
        Refresh();
    }

    /// <summary>Why the row is not offered: a reason for the log, or null when it shows.</summary>
    private static string WhyHidden()
    {
        if (Loopback.Requested) return "the loopback harness has no Steam lobby to host";
        if (!BotManager.Allowed) return "bots are switched off (AllowBots in the config)";
        if (!BotSeats.Works || !FeatureHealth.On(Feature.Practice)) return "bots are off in this version of the game";
        if (BotTurnGuard.Tripped) return "bots are off until the game restarts";
        if (!AnyTable()) return "no table can take bots in this version of the game";
        return null;
    }

    /// <summary>A table whose bots are all in place: a deck, the Chaos deck, the dice, Liar's Poker or Liar's Slots.</summary>
    private static bool AnyTable() =>
        BotManager.Unwelcome(CustomNetworkManager.GameMode.LiarsDeck, 0) == null ||
        BotManager.Unwelcome(CustomNetworkManager.GameMode.LiarsDeck, CustomNetworkManager.ChaosDeckMode) == null ||
        BotManager.Unwelcome(CustomNetworkManager.GameMode.LiarsDice, 0) == null ||
        BotManager.Unwelcome(CustomNetworkManager.GameMode.LiarsTexas, 0) == null ||
        BotManager.Unwelcome(CustomNetworkManager.GameMode.LiarsSpin, 0) == null;

    private static void Refresh()
    {
        // Asked before anything is made, so a copy where bots cannot run never builds the row at all.
        string why = WhyHidden();
        if (why != null)
        {
            Show(false);
            if (_saidHidden != why) Plugin.Log.LogInfo($"[practice] no BOTS row on the host screen: {why}");
            _saidHidden = why;
            return;
        }
        _saidHidden = null;

        IntPtr on = _screen.Pointer;
        if (_row == null || _builtOn != on)
        {
            if (_refusedOn == on) return;
            // Half a row is no row: anything that fails puts the screen back as the game made it.
            try { Build(_screen.transform); }
            catch (Exception e)
            {
                Grow(false);
                Forget();
                Plugin.Log.LogWarning($"[practice] the BOTS row could not be made - the host screen stays as the game made it: {e.Message}");
            }
            if (_row == null) { _refusedOn = on; return; }
        }

        Load();
        Fit();
        Show(true);
    }

    // ------------------------------------------------------------------ the parts

    private static void Build(Transform screen)
    {
        Forget();

        // The screen's own rows: LOBBY NAME's box is the input, LOBBY TYPE's the one dropdown.
        TMP_Dropdown type = null;
        int dropdowns = 0;
        foreach (var d in screen.GetComponentsInChildren<TMP_Dropdown>(true))
            if (d != null && !d.gameObject.name.StartsWith("LB8P_", StringComparison.Ordinal)) { type = d; dropdowns++; }
        var input = screen.GetComponentInChildren<TMP_InputField>(true);
        var typeRow = type != null ? type.transform.parent : null;
        var nameRow = input != null ? input.transform.parent : null;
        var rows = typeRow != null ? typeRow.parent : null;
        if (dropdowns != 1 || typeRow == null || nameRow == null || rows == null || nameRow.parent != rows || rows.parent != screen)
        {
            Plugin.Log.LogWarning($"[practice] the host screen is not as expected ({dropdowns} dropdown(s), rows found: " +
                                  $"{typeRow != null && nameRow != null}) - no BOTS row");
            return;
        }

        // One row's step down the screen, in the rows' own units and the screen's.
        float step = typeRow.localPosition.y - nameRow.localPosition.y;
        float stepOnScreen = screen.InverseTransformPoint(typeRow.position).y - screen.InverseTransformPoint(nameRow.position).y;
        if (!(step < -30f && step > -300f) || !(stepOnScreen < -30f && stepOnScreen > -300f))
        {
            Plugin.Log.LogWarning($"[practice] the host screen's rows are not one under the other ({step:0}) - no BOTS row");
            return;
        }

        var copy = UiClone.Make(typeRow.gameObject, rows, RowName, null, "LocalizeDropdown");
        var pick = copy != null ? copy.GetComponentInChildren<TMP_Dropdown>(true) : null;
        var label = copy != null ? OwnText(copy.transform) : null;
        var note = label != null ? UiClone.Make(label.gameObject, rows, NoteName) : null;
        var noteText = note != null ? note.GetComponent<TMP_Text>() : null;
        if (pick == null || label == null || noteText == null)
        {
            if (copy != null) UnityEngine.Object.Destroy(copy);
            if (note != null) UnityEngine.Object.Destroy(note);
            Plugin.Log.LogWarning("[practice] LOBBY TYPE's row could not be copied cleanly - no BOTS row");
            return;
        }

        _row = copy;
        _note = note;
        _pick = pick;
        _type = type;
        _label = label;
        _noteText = noteText;
        _builtOn = screen.gameObject.Pointer;
        _row.SetActive(false);
        _note.SetActive(false);

        Plan(screen, rows, typeRow, -stepOnScreen, -step);
        Grow(true);
        var mine = _row.GetComponent<RectTransform>();
        mine.localPosition = typeRow.localPosition + new Vector3(0f, step, 0f);

        // The dropdown: 0 to the most, nothing of LOBBY TYPE's choices or wiring.
        Choices();
        _pick.onValueChanged.AddListener(new Action<int>(Picked));

        // The label as the game's, plain text, smaller only where a language's word would not fit.
        Plain(_label, 1f);
        _face = _label.font;
        _faceMat = _label.fontSharedMaterial;

        // The line: the label's face, smaller and quieter, across the rows' width under the row.
        Plain(_noteText, NoteSize / Mathf.Max(_noteText.fontSize, 1f));
        _noteText.alignment = TextAlignmentOptions.Center;
        var c = _noteText.color;
        _noteText.color = new Color(c.r, c.g, c.b, c.a * NoteAlpha);
        var box = _note.GetComponent<RectTransform>();
        box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 0.5f);
        box.sizeDelta = new Vector2(rows.GetComponent<RectTransform>().rect.width - 20f, NoteHeight);
        float rowHalf = mine.rect.height * 0.5f;
        box.localPosition = new Vector3(0f, mine.localPosition.y - rowHalf - NoteGap - NoteHeight * 0.5f, 0f);
        Grow(false);

        Dev.Log("practice", $"BOTS row under LOBBY TYPE, a row's step {step:0}, {_parts.Count} part(s) of the screen moved for it; " +
                            $"steering: type {type.navigation.mode}, name {Way(input)}, the copy {pick.navigation.mode}; " +
                            $"left on the copy: {Kinds(copy)}");
        Plugin.Log.LogInfo("[practice] BOTS is on the host screen");
    }

    /// <summary>The row's own label: the text that is the row's child, not the dropdown's.</summary>
    private static TMP_Text OwnText(Transform row)
    {
        for (int i = 0; i < row.childCount; i++)
        {
            var text = row.GetChild(i).GetComponent<TMP_Text>();
            if (text != null) return text;
        }
        return null;
    }

    private static void Plain(TMP_Text text, float scale)
    {
        text.richText = false;
        text.enableWordWrapping = false;
        float size = text.fontSize * scale;
        text.fontSize = size;
        text.fontSizeMax = size;
        text.fontSizeMin = size * 0.5f;
        text.enableAutoSizing = true;
    }

    /// <summary>The dropdown's choices, "0" up to the most a table here takes, and the kept count shown.</summary>
    private static void Choices()
    {
        int most = MostNow;
        bool changed = false;
        if (_pick.options.Count != most + 1)
        {
            _pick.options.Clear();
            for (int i = 0; i <= most; i++) _pick.options.Add(new TMP_Dropdown.OptionData(i.ToString(CultureInfo.InvariantCulture)));
            changed = true;
        }
        int want = Mathf.Clamp(_bots, 0, most);
        if (_pick.value != want) { _pick.SetValueWithoutNotify(want); changed = true; }
        if (changed) _pick.RefreshShownValue();
    }

    /// <summary>
    /// What makes room for the row, worked out once: the frame and the line between the labels and
    /// the boxes grow one row down, the line under the rows moves one row down, the rows' panel grows
    /// with everything in it kept where it was, and the HOST arrow moves half a row down to stay
    /// level with the rows' middle. Found by where they are, not by name.
    /// </summary>
    private static void Plan(Transform screen, Transform rows, Transform typeRow, float drop, float dropInRows)
    {
        _parts.Clear();
        float typeAt = screen.InverseTransformPoint(typeRow.position).y;

        for (int i = 0; i < screen.childCount; i++)
        {
            var rect = screen.GetChild(i).TryCast<RectTransform>();
            if (rect == null || rect == rows || rect.anchorMin != rect.anchorMax || rect.GetComponent<Image>() == null) continue;

            float high = rect.rect.height * rect.localScale.y, wide = rect.rect.width * rect.localScale.x;
            float at = rect.localPosition.y;
            float top = at + (1f - rect.pivot.y) * high, bottom = at - rect.pivot.y * high;

            if (high <= 10f && wide >= 200f && at < typeAt)
                Add(rect, new Vector2(0f, -drop), 0f);                                  // the line under the rows
            else if (high > 50f && top > typeAt && bottom < typeAt)
                Add(rect, new Vector2(0f, -drop * (1f - rect.pivot.y)), drop / rect.localScale.y);   // the frame, the line between
        }

        // The rows' panel, its top where it is, and what is in it kept in place.
        var panel = rows.TryCast<RectTransform>();
        Add(panel, new Vector2(0f, -dropInRows * (1f - panel.pivot.y)), dropInRows);
        float rowsTop = typeRow.localPosition.y + 1000f;
        for (int i = 0; i < rows.childCount; i++)
        {
            var rect = rows.GetChild(i).TryCast<RectTransform>();
            if (rect == null || rect.gameObject == _row || rect.gameObject == _note || rect.anchorMin.y != rect.anchorMax.y) continue;
            float keep = dropInRows * (1f - rect.anchorMin.y);
            // The HOST arrow, level with the rows: half a row lower, as the rows reach a row lower.
            bool arrow = rect.GetComponent<Button>() != null && rect.localPosition.y < rowsTop &&
                         Mathf.Abs(rect.localPosition.y - typeRow.localPosition.y) < Mathf.Abs(dropInRows) * 1.5f;
            Add(rect, new Vector2(0f, keep - (arrow ? dropInRows * 0.5f : 0f)), 0f);
        }
    }

    private static void Add(RectTransform rect, Vector2 move, float taller)
    {
        if (rect == null) return;
        _parts.Add(new Part
        {
            Rect = rect,
            At = rect.anchoredPosition,
            Size = rect.sizeDelta,
            GrownAt = rect.anchoredPosition + move,
            GrownSize = rect.sizeDelta + new Vector2(0f, taller),
        });
    }

    /// <summary>The screen with room for the row, or as the game made it.</summary>
    private static void Grow(bool on)
    {
        foreach (var part in _parts)
        {
            if (part.Rect == null) continue;
            part.Rect.anchoredPosition = on ? part.GrownAt : part.At;
            part.Rect.sizeDelta = on ? part.GrownSize : part.Size;
        }
        _grown = on;
    }

    private static void Show(bool on)
    {
        if (_row == null) return;
        if (_row.activeSelf != on) _row.SetActive(on);
        if (_grown != on) Grow(on);
        Steer(on);
        if (!on)
        {
            if (_note.activeSelf) _note.SetActive(false);
            return;
        }

        Put(_label, Words.T(LabelWords));
        bool line = Chosen > 0;
        if (line) Put(_noteText, Words.T(NoteWords));
        if (_note.activeSelf != line) _note.SetActive(line);
    }

    private static void Put(TMP_Text text, string words)
    {
        if (text == null || text.text == words) return;
        FullyLoadedSwitch.FitFace(text, _face, _faceMat, words);
        text.text = words;
    }

    /// <summary>
    /// A pad reaches the row from LOBBY TYPE, as it reaches LOBBY TYPE from LOBBY NAME. Where the
    /// screen steers by hand, LOBBY TYPE's down leads to the row and the row's down to where
    /// LOBBY TYPE's led, and LOBBY TYPE's own steering is put back while the row is hidden.
    /// </summary>
    private static void Steer(bool on)
    {
        if (_type == null || _pick == null || on == _steered) return;
        if (on)
        {
            _typeWay = _type.navigation;
            if (_typeWay.mode == Navigation.Mode.Explicit)
            {
                var mine = _pick.navigation;
                mine.mode = Navigation.Mode.Explicit;
                mine.selectOnUp = _type;
                mine.selectOnDown = _typeWay.selectOnDown;
                mine.selectOnLeft = _typeWay.selectOnLeft;
                mine.selectOnRight = _typeWay.selectOnRight;
                _pick.navigation = mine;
                var way = _typeWay;
                way.selectOnDown = _pick;
                _type.navigation = way;
            }
        }
        else if (_typeWay.mode == Navigation.Mode.Explicit) _type.navigation = _typeWay;
        _steered = on;
    }

    private static string Way(Selectable part) => part != null ? part.navigation.mode.ToString() : "none";

    /// <summary>The kinds of part left on a copy, for the developer log: no LOBBY TYPE wiring may be among them.</summary>
    private static string Kinds(GameObject copy)
    {
        var kinds = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var part in copy.GetComponentsInChildren<MonoBehaviour>(true))
            if (part != null) kinds.Add(part.GetIl2CppType().Name);
        return string.Join(",", kinds);
    }

    private static void Forget()
    {
        if (_row != null) UnityEngine.Object.Destroy(_row);
        if (_note != null) UnityEngine.Object.Destroy(_note);
        _row = _note = null;
        _pick = _type = null;
        _label = _noteText = null;
        _parts.Clear();
        _grown = _steered = false;
    }

    // ------------------------------------------------------------------ the choice

    private static void Picked(int value)
    {
        try
        {
            _bots = Mathf.Clamp(value, 0, MostNow);
            Save();
            Show(_row != null && _row.activeSelf);
            Plugin.Log.LogInfo($"[practice] BOTS {_bots}");
        }
        catch (Exception e) { Plugin.Log.LogWarning($"[practice] the BOTS choice failed: {e.Message}"); }
    }

    /// <summary>The kept count, made to fit what a table here takes today.</summary>
    private static void Fit()
    {
        _bots = Mathf.Clamp(_bots, 0, MostNow);
        Choices();
    }

    private static string PathOf()
    {
        if (_path != null) return _path;
        string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Folder);
        string role = null;
        try { role = Environment.GetEnvironmentVariable("LIARSBAR8P_ROLE"); }
        catch { }
        _testFile = Dev.Enabled && !string.IsNullOrEmpty(role) && role.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
        _path = Path.Combine(root, _testFile ? $"practice-{role}.txt" : FileName);
        return _path;
    }

    private static void Load()
    {
        if (_loaded) return;
        _loaded = true;
        try
        {
            string path = PathOf();
            if (!File.Exists(path)) return;
            foreach (string raw in File.ReadAllLines(path))
            {
                int cut = raw.IndexOf('=');
                if (cut <= 0 || raw.Substring(0, cut).Trim() != "bots") continue;
                if (int.TryParse(raw.Substring(cut + 1).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int b)) _bots = b;
            }
            _bots = Mathf.Clamp(_bots, 0, Most);
            Plugin.Log.LogInfo($"[practice] BOTS kept from last time{(_testFile ? " (this copy's test file)" : "")}: {_bots}");
        }
        catch (Exception e) { Plugin.Log.LogWarning($"[practice] could not read the BOTS kept from last time - starting at 0: {e.Message}"); }
    }

    /// <summary>Through a temporary file and a replace, as the block list is kept.</summary>
    private static void Save()
    {
        try
        {
            string path = PathOf();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp";
            File.WriteAllLines(temp, new[] { $"bots={_bots.ToString(CultureInfo.InvariantCulture)}" });
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }
        catch (Exception e) { Plugin.Log.LogWarning($"[practice] could not keep the BOTS choice: {e.Message}"); }
    }

    // ------------------------------------------------------------------ for the test driver

    /// <summary>What the row holds and shows, in the mod's own words: no name, no id.</summary>
    internal static string Describe() =>
        $"BOTS {Mathf.Clamp(_bots, 0, Most)}, HOST seats {Chosen}; row on the screen: {_row != null && _row.activeInHierarchy}, " +
        $"line on the screen: {_note != null && _note.activeInHierarchy}, room made: {_grown}, " +
        $"hidden because: {WhyHidden() ?? "(shown)"}; {Practice.ForTest("", "")}";

    /// <summary>
    /// "practice state|bots N|lobbytype N|list|pad|seat N|start": the row and the screen through
    /// their own controls, as a mouse or a pad would, and the lobby's seating and START.
    /// </summary>
    internal static string ForTest(string line)
    {
        string what = line, rest = "";
        int space = line.IndexOf(' ');
        if (space > 0) { what = line.Substring(0, space); rest = line.Substring(space + 1).Trim(); }

        switch (what)
        {
            case "seat":
            case "start":
                return Practice.ForTest(what, rest);
            case "state":
                return Describe();
        }

        if (_row == null || !_row.activeInHierarchy) return $"the BOTS row is not on the screen: {Describe()}";
        switch (what)
        {
            case "bots":
                if (!int.TryParse(rest, NumberStyles.None, CultureInfo.InvariantCulture, out int n) || n > MostNow) return $"bots needs 0 to {MostNow}";
                _pick.value = n;   // as picking that line of the open dropdown does
                return $"picked {n}: {Describe()}";
            case "lobbytype":
                if (!int.TryParse(rest, NumberStyles.None, CultureInfo.InvariantCulture, out int t) || t >= _type.options.Count) return "no such lobby type";
                _type.value = t;
                return $"the game's own lobby type is now choice {t} of {_type.options.Count}";
            case "list":
                _pick.Show();
                return $"the BOTS list is open: {_pick.IsExpanded}";
            case "pad":
                return Pad();
        }
        return $"no '{what}'";
    }

    /// <summary>Where a pad's up and down go from LOBBY TYPE and from BOTS, as the event system's own move asks the controls.</summary>
    private static string Pad()
    {
        string Name(Selectable s) => s == null ? "nothing" : s.Pointer == _pick.Pointer ? "BOTS" : s.Pointer == _type.Pointer ? "LOBBY TYPE" : s.gameObject.name;
        var events = EventSystem.current;
        if (events != null) events.SetSelectedGameObject(_pick.gameObject);
        bool selected = events != null && events.currentSelectedGameObject != null && events.currentSelectedGameObject.Pointer == _pick.gameObject.Pointer;
        return $"down from LOBBY TYPE: {Name(_type.FindSelectableOnDown())}; up from BOTS: {Name(_pick.FindSelectableOnUp())}; " +
               $"down from BOTS: {Name(_pick.FindSelectableOnDown())}; BOTS can hold a pad's selection: {selected}";
    }
}
