using System;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using TMPro;
using Town.Slots;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// The developers' paytable and countdown for the slot machine, each built by their own code on a
/// canvas of its own, as their machine has them: the paytable slides in from the left while TAB (a
/// pad's LB) is held, with a gold bar on the row a waiting win is on; the countdown under the machine
/// counts down the seconds left to choose KEEP or DOUBLE?, after which the win is kept.
///
/// <b>No coins.</b> Their paytable is written for a machine that takes coins: its line under the title
/// says what a pull costs, and its rows' payouts are in coins. Both are written over as it is made:
/// the line with the mod's own words (<see cref="LuckWords.PaytableSub"/>), each payout with the
/// multiple the game's rules give its row, worked out from the rules themselves (every line of three
/// symbols, what it pays and which row it is on). Then every word on it is read back, and a paytable
/// that still speaks of coins anywhere is not shown at all. Their coin picture is only drawn when
/// their machine hands one over, and none is.
///
/// Each part fails alone: a paytable that cannot be made, or whose coin words cannot all be written
/// over, is left out and the rest plays on; the same for the countdown.
/// </summary>
internal sealed class LuckTable
{
    private const string SubName = "Sub";
    private const string CoinWord = "coin";

    /// <summary>The fewest lines of three symbols a row of the paytable takes: every symbol and the blank.</summary>
    private const int Symbols = 9;

    private TownSlotsPaytable _table;
    private TownSlotsCountdown _count;
    private int _rows;

    /// <summary>The paytable is up.</summary>
    internal bool HasTable => _table != null;

    /// <summary>The countdown is up.</summary>
    internal bool HasCount => _count != null;

    /// <summary>
    /// The developers' own picture settings for these two, with the preview's stand-in symbols (their
    /// own pictures do not ship) and the game's face. Their colours are their own defaults.
    /// </summary>
    private static TownSlotsScreen.Art Art(LuckArt art, TMP_FontAsset face, TMP_FontAsset tableFace)
    {
        var made = new TownSlotsScreen.Art();
        made.font = face;
        made.tableFont = tableFace ?? face;
        var icons = new Il2CppReferenceArray<Sprite>(LuckArt.SymbolCount);
        for (int i = 0; i < LuckArt.SymbolCount; i++) icons[i] = art.Icons[i];
        made.icons = icons;
        return made;
    }

    /// <summary>
    /// The paytable (shut) and the countdown (hidden), each on its own canvas, sorted for the window
    /// (<see cref="PreviewWindow.OwnCanvasOrder"/>) and owned by it. <paramref name="countTop"/>: where the
    /// countdown's top goes, in canvas units from the screen's bottom.
    /// </summary>
    internal static LuckTable Make(PreviewWindow window, LuckArt art, TMP_FontAsset face, TMP_FontAsset tableFace,
                                   float countTop, out string tableWhy, out string countWhy)
    {
        var made = new LuckTable();
        tableWhy = countWhy = null;

        string missing = LuckProbe.Missing("TownSlotsScreen");
        TownSlotsScreen.Art look = null;
        if (missing == null)
        {
            try { look = Art(art, face, tableFace); }
            catch (Exception e) { missing = $"its picture settings could not be made ({e.GetType().Name}: {e.Message})"; }
        }

        tableWhy = missing ?? LuckProbe.Missing("TownSlotsPaytable", ("Create", 1), ("Tick", 2), ("RowOf", 1));
        if (tableWhy == null)
        {
            try { tableWhy = made.MakeTable(window, look, face); }
            catch (Exception e) { tableWhy = $"{e.GetType().Name}: {e.Message}"; }
            if (tableWhy != null) made.DropTable();
        }

        countWhy = missing ?? LuckProbe.Missing("TownSlotsCountdown", ("Create", 1), ("Tick", 2));
        if (countWhy == null)
        {
            try { countWhy = made.MakeCount(window, look, countTop); }
            catch (Exception e) { countWhy = $"{e.GetType().Name}: {e.Message}"; }
            if (countWhy != null) made.DropCount();
        }
        return made;
    }

    private string MakeTable(PreviewWindow window, TownSlotsScreen.Art look, TMP_FontAsset face)
    {
        _table = TownSlotsPaytable.Create(look);
        if (_table == null) return "it was not made";
        var root = _table.gameObject;
        window.Own(root);
        Sort(root);
        // Shut at once: it is made open.
        _table.Tick(false, -1);

        // Their size for it. Their code scales it as it wakes, and it wakes before it has a panel to scale.
        var panel = _table.panel;
        if (panel != null) panel.localScale = Vector3.one * Mathf.Clamp(_table.panelScale, 0.5f, 1f);

        // The line under the title: the mod's own words in place of what a pull costs.
        TMP_Text sub = null;
        foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
            if (text != null && text.name == SubName) { sub = text; break; }
        if (sub == null) return "its line under the title was not found, so its coin words could not be written over";
        if (face != null) sub.font = face;
        sub.richText = false;
        sub.text = Words.T(LuckWords.PaytableSub);

        // Each row's payout: the multiple the rules give that row, in place of coins.
        var rows = _table.rows;
        _rows = rows != null ? rows.Length : 0;
        if (_rows == 0) return "it has no rows";
        var pays = Multiples(_rows);
        for (int r = 0; r < _rows; r++)
        {
            var row = rows[r];
            if (row == null || row.pays == null) return $"its row {r} has no payout to write over";
            // A row no line of the rules lands on (none should) keeps no payout at all rather than its coins.
            if (pays[r] <= 0) Plugin.Log.LogWarning($"[preview] luck: no line of the rules lands on the paytable's row {r}: its payout is left blank");
            row.pays.text = pays[r] > 0 ? "x" + pays[r] : "";
        }

        // Read back: not a word of coins anywhere on it.
        foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
            if (text != null && text.text != null && text.text.IndexOf(CoinWord, StringComparison.OrdinalIgnoreCase) >= 0)
                return $"its {text.name} still speaks of coins";
        return null;
    }

    /// <summary>
    /// What each row of the paytable pays, from the game's rules: every line of three symbols (the
    /// blank too), what the rules pay for it, and the row the paytable puts it on.
    /// </summary>
    private static int[] Multiples(int rows)
    {
        var pays = new int[rows];
        var line = new Il2CppStructArray<SlotSymbol>(3);
        for (int a = 0; a < Symbols; a++)
            for (int b = 0; b < Symbols; b++)
                for (int c = 0; c < Symbols; c++)
                {
                    line[0] = (SlotSymbol)a;
                    line[1] = (SlotSymbol)b;
                    line[2] = (SlotSymbol)c;
                    int m = SlotsRules.Pays(line, out _);
                    if (m <= 0) continue;
                    int r = TownSlotsPaytable.RowOf(line);
                    if (r >= 0 && r < rows && m > pays[r]) pays[r] = m;
                }
        return pays;
    }

    private string MakeCount(PreviewWindow window, TownSlotsScreen.Art look, float countTop)
    {
        _count = TownSlotsCountdown.Create(look);
        if (_count == null) return "it was not made";
        window.Own(_count.gameObject);
        Sort(_count.gameObject);

        // Their countdown hangs from the screen's bottom middle; here it goes under the machine's line.
        var panel = _count.panel;
        if (panel != null)
        {
            float height = panel.sizeDelta.y > 0f ? panel.sizeDelta.y : 136f;
            panel.anchoredPosition = new Vector2(0f, Mathf.Max(0f, countTop - height));
        }
        _count.Tick(false, 0f);

        foreach (var text in _count.gameObject.GetComponentsInChildren<TMP_Text>(true))
            if (text != null && text.text != null && text.text.IndexOf(CoinWord, StringComparison.OrdinalIgnoreCase) >= 0)
                return $"its {text.name} speaks of coins";
        return null;
    }

    /// <summary>Over the window's backing and under its title and way out.</summary>
    private static void Sort(GameObject root)
    {
        var canvas = root.GetComponent<Canvas>();
        if (canvas != null) canvas.sortingOrder = PreviewWindow.OwnCanvasOrder;
    }

    /// <summary>
    /// A frame: the paytable open while <paramref name="open"/>, with the row <paramref name="lit"/>
    /// lit (-1 for none); the countdown shown while <paramref name="counting"/>. A part that throws is
    /// put away and the rest goes on; true while both that were made still work.
    /// </summary>
    internal bool Tick(bool open, int lit, bool counting, float secondsLeft, out string failed)
    {
        failed = null;
        if (_table != null)
        {
            try { _table.Tick(open, lit >= 0 && lit < _rows ? lit : -1); }
            catch (Exception e)
            {
                failed = $"the paytable ({e.GetType().Name}: {e.Message})";
                DropTable();
            }
        }
        if (_count != null)
        {
            try { _count.Tick(counting, Mathf.Max(0f, secondsLeft)); }
            catch (Exception e)
            {
                failed = (failed != null ? failed + "; " : "") + $"the countdown ({e.GetType().Name}: {e.Message})";
                DropCount();
            }
        }
        return failed == null;
    }

    /// <summary>
    /// The row of the paytable a line of the rules is on, or -1 (none, or no paytable). Never with no
    /// line: their code does not take one.
    /// </summary>
    internal int RowOf(Il2CppStructArray<SlotSymbol> line)
    {
        if (_table == null || line == null) return -1;
        try { return TownSlotsPaytable.RowOf(line); }
        catch { return -1; }
    }

    internal string Describe() =>
        $"paytable {(_table != null ? (_table.open > 0.01f ? "open" : "shut") : "off")}, countdown {(_count != null ? "on" : "off")}";

    private void DropTable()
    {
        var table = _table;
        _table = null;
        try { if (table != null) UnityEngine.Object.Destroy(table.gameObject); } catch { }
    }

    private void DropCount()
    {
        var count = _count;
        _count = null;
        try { if (count != null) UnityEngine.Object.Destroy(count.gameObject); } catch { }
    }
}
