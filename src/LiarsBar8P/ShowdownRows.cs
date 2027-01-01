using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// A row for every hand at Liar's Poker's showdown.
///
/// The host has every copy show the hands still in one by one, each on the row of its number in
/// <c>WinStats</c>, and the game ships with four rows. A fifth hand's number runs past the end of
/// that list on every copy that did not lengthen it, which throws in the middle of a message from
/// the host. The mod used to lengthen it on the host only, by repeating the same four rows, so a
/// fifth hand was written over the first one there.
///
/// So the rows are made for real, on every copy, before a showdown needs them. Every row carries the
/// same slide, which moves it sideways and nothing else, so a copy put lower down slides in at its
/// own height. Five hands fit under the shared cards at the game's own size. From six on, all the
/// rows are drawn a little smaller and closer, keeping the first one's top edge where it is. At a
/// table of four nothing here touches anything.
/// </summary>
[HarmonyPatch]
internal static class ShowdownRows
{
    /// <summary>Where a row waits, past the left edge. The game's own slide starts from here.</summary>
    private const float Parked = -1624f;

    /// <summary>Half a row's height.</summary>
    private const float Half = 50f;

    /// <summary>The lowest a row may reach, from the middle of a screen whose bottom edge is at -540.</summary>
    internal const float Floor = -480f;

    /// <summary>The step between two rows if the game's own cannot be measured.</summary>
    private const float UsualStep = 119f;

    /// <summary>The row the new ones are copied from: it has the line that parts two rows, and no sound of its own.</summary>
    private const int Model = 2;

    private static int _table;
    private static readonly List<float> _heights = new();   // the game's own rows' heights at this table
    private static bool _repeated;                          // no row could be made, so the old ones stand in
    private static float _nextLook;
    private static bool _complained;

    /// <summary>How many hands the last showdown here made room for, and at what size, for the tests.</summary>
    internal static (int Rows, float Size) Last { get; private set; } = (0, 1f);

    /// <summary>From <see cref="ModTicker"/>, on every copy: once a second, so the rows are there long before they are needed.</summary>
    internal static void Tick()
    {
        if (Time.unscaledTime < _nextLook) return;
        _nextLook = Time.unscaledTime + 1f;
        var m = Manager.Instance;
        if (m == null || !m.GameStarted || m.Players == null || m.Players.Count <= Limits.VanillaPlayers) return;
        if (TableHand.Playing() != TableHand.Kind.Texas) return;
        Ready(m.TexasGame, m.Players.Count);
    }

    /// <summary>Makes the rows that many hands need.</summary>
    internal static void Ready(TexasGamePlayManager t, int hands)
    {
        var rows = t != null ? t.WinStats : null;
        if (rows == null || rows.Count == 0) return;

        if (_table != t.GetInstanceID())
        {
            _table = t.GetInstanceID();
            _repeated = false;
            _heights.Clear();
            for (int i = 0; i < rows.Count; i++)
                _heights.Add(rows[i] != null ? rows[i].GetComponent<RectTransform>().anchoredPosition.y : 145f - i * UsualStep);
        }

        int had = rows.Count;
        if (had >= hands) return;
        while (rows.Count < hands)
        {
            var row = _repeated ? null : Make(rows, rows.Count);
            if (row == null) _repeated = true;
            rows.Add(row != null ? row : rows[rows.Count % _heights.Count]);
        }
        if (_repeated) Plugin.Log.LogWarning($"[showdown] a row could not be made: {had} rows stand in for {hands} hands");
        else Plugin.Log.LogInfo($"[showdown] {had} rows made into {rows.Count}, one for every hand at the table");
    }

    private static TexasWinStat Make(Il2CppSystem.Collections.Generic.List<TexasWinStat> rows, int index)
    {
        var model = rows[Math.Min(Model, _heights.Count - 1)];
        var above = rows[index - 1];
        if (model == null || above == null) return null;

        var row = UiClone.Make(model.gameObject, model.transform.parent, $"Player{index + 1}");
        var stat = row != null ? row.GetComponent<TexasWinStat>() : null;
        if (stat == null) { if (row != null) UnityEngine.Object.Destroy(row); return null; }

        // The game marks the winner by looking each row's name up at the table, so a new row starts with none.
        stat.Name = "";
        stat.Winner = -1;

        var place = row.GetComponent<RectTransform>();
        place.anchoredPosition = new Vector2(Parked, Height(index));
        place.localScale = Vector3.one;
        place.SetSiblingIndex(above.transform.GetSiblingIndex() + 1);

        // The model's line lies under it. The new row's lies over it, so that the last row has none under it, as in the game.
        for (int i = 0; i < place.childCount; i++)
        {
            var line = place.GetChild(i).TryCast<RectTransform>();
            if (line != null && line.name.StartsWith("Line", StringComparison.Ordinal))
                line.anchoredPosition = new Vector2(line.anchoredPosition.x, Step / 2f);
        }
        return stat;
    }

    private static float Step => _heights.Count > 1 ? (_heights[0] - _heights[_heights.Count - 1]) / (_heights.Count - 1) : UsualStep;

    /// <summary>A row's height at the game's own size.</summary>
    private static float Height(int index)
    {
        int last = _heights.Count - 1;
        return index <= last ? _heights[index] : _heights[last] - Step * (index - last);
    }

    /// <summary>The size at which that many rows end above <see cref="Floor"/>: 1 is the game's own.</summary>
    internal static float SizeFor(float top, float bottom) => bottom >= Floor ? 1f : (top - Floor) / (top - bottom);

    /// <summary>Every row at the height and size that suit that many hands. Its slide only moves it sideways.</summary>
    private static void Arrange(TexasGamePlayManager t, int hands)
    {
        if (_repeated || _heights.Count == 0) return;
        float top = Height(0) + Half;
        float size = SizeFor(top, Height(Math.Max(1, hands) - 1) - Half);
        for (int i = 0; i < t.WinStats.Count; i++)
        {
            var place = t.WinStats[i] != null ? t.WinStats[i].GetComponent<RectTransform>() : null;
            if (place == null) continue;
            place.anchoredPosition = new Vector2(place.anchoredPosition.x, top - (top - Height(i)) * size);
            place.localScale = new Vector3(size, size, 1f);
        }
        Last = (hands, size);
    }

    /// <summary>The hands a showdown shows: everybody alive who called and did not fold, as every copy knows.</summary>
    private static int StillIn()
    {
        var m = Manager.Instance;
        if (m == null || m.Players == null) return 0;
        int hands = 0;
        foreach (var p in m.Players)
        {
            if (p == null || p.Dead) continue;
            var gp = p.GetComponent<TexasGamePlay>();
            if (gp != null && gp.Rised && !gp.Folded) hands++;
        }
        return hands;
    }

    /// <summary>One hand is about to be shown on this copy, on the row of that number.</summary>
    [HarmonyPrefix]
    [HarmonyPatch(typeof(TexasGamePlayManager), nameof(TexasGamePlayManager.UserCode_SetVersusMenu__GameObject__Int32__Int32__Int32))]
    private static void Showing(TexasGamePlayManager __instance, int playercount)
    {
        try
        {
            int hands = Math.Max(playercount + 1, StillIn());
            if (hands <= Limits.VanillaPlayers && __instance.WinStats.Count <= Limits.VanillaPlayers) return;
            Ready(__instance, hands);
            Arrange(__instance, hands);
            Dev.Log("showdown", $"hand {playercount + 1} of {hands}, {__instance.WinStats.Count} rows at size {Last.Size:0.00}");
        }
        catch (Exception e)
        {
            if (_complained) return;
            _complained = true;
            Plugin.Log.LogWarning($"[showdown] no room could be made for hand {playercount + 1}: {e.Message}");
        }
    }
}
