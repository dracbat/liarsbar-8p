using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// The buttons along the bottom of the lobby list. The game's update of 25 Dec 2026 gave them a row
/// of their own inside the footer, which lays itself out, with BACK first in it; before that they
/// stood in the footer itself. Both are looked for, so a button is found either way.
/// </summary>
internal static class LobbyFooter
{
    private const string FooterName = "footer", RowName = "Buttons";
    internal const string QuickJoin = "QuickJoin", JoinWithId = "JoinWithId";

    /// <summary>The lobby list's footer, or null.</summary>
    internal static Transform Of(LobbyListManager list)
    {
        var panel = list != null ? QuickMatch.ListPanel(list) : null;
        return panel != null ? panel.Find(FooterName) : null;
    }

    /// <summary>The row that lays its buttons out by itself, or null where they stand in the footer.</summary>
    internal static Transform Row(Transform footer) => footer != null ? footer.Find(RowName) : null;

    /// <summary>One of the game's buttons there, or null.</summary>
    internal static Transform Button(Transform footer, string name)
    {
        var row = Row(footer);
        var found = row != null ? row.Find(name) : null;
        return found != null || footer == null ? found : footer.Find(name);
    }
}
