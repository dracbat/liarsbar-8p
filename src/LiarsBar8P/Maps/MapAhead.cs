namespace LiarsBar8P.Maps;

/// <summary>
/// Which map's bundles are open before its load begins. They are packed small for the download (LZMA), so the
/// engine unpacks each one whole into memory when it opens: about half a second a file on a fast PC, and tens of
/// megabytes until it closes. So the opening is done where nobody waits for it, and nothing stays open for no use:
///
/// - in the lobby the map the table shows is open;
/// - from the lock on it is this match's map, also when only the lock said which one it is (RANDOM): it unpacks
///   while the game loads the table;
/// - once the table has decided about it, the load has taken the bundles over, or the game's bar is shown and
///   they close. Until the lock is gone they are not opened a second time.
///
/// Plain .NET (no Unity type), so the offline checks run it.
/// </summary>
internal static class MapAhead
{
    private static string _decided;

    /// <summary>The table has decided about the locked map: it loads now, or the game's bar is shown.</summary>
    internal static void Decided(string live) => _decided = live;

    /// <summary>The map to have open now, or null for none. <paramref name="live"/>: the lock's map, null without a lock.</summary>
    internal static string Want(string live, string shown)
    {
        if (string.IsNullOrEmpty(live)) { _decided = null; return shown; }
        return live == _decided ? null : live;
    }
}
