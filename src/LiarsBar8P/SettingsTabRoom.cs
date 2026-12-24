using System;

namespace LiarsBar8P;

/// <summary>
/// How high a row of the FULLY LOADED tab is and where its frame stands (<see cref="SettingsTab"/>),
/// reckoned from the lines on the page and the room between the tabs and the footer's line.
///
/// The game centres each of its own pages on the screen, with rows of 44. Ours has more lines than any
/// of them, and one row more (Map Music) was enough to push its help and its frame over the footer's
/// line. So the page's height stands nowhere as a number: the rows are the game's own height for as
/// long as they fit, then as much lower as it takes, all alike. The next new row only makes them a
/// little lower.
///
/// A row that comes and goes while the player is on the tab (Restart Now) has its room from the start.
/// When it comes, the frame grows downwards into that room, and no row above it moves away from under
/// the pointer.
///
/// Heights are in the screen's own units (1080 from top to bottom on a 16:9 screen of any size),
/// counted up from the page's middle. No type of Unity's or the game's in here, so the offline check
/// can ask it for every screen shape and for the rows as they stand in <see cref="SettingsTabRows"/>.
/// </summary>
internal static class SettingsTabRoom
{
    /// <summary>The game's own row, if it cannot be read off one.</summary>
    internal const float GameRow = 44f;

    /// <summary>
    /// The lowest row that still reads well under the game's own letters (22 points). Where even that is
    /// too much, the whole page is drawn smaller instead, so it ends above the line in any case.
    /// </summary>
    internal const float LeastRow = 32f;

    /// <summary>What stays free at least: from the tabs' row to the frame, and from the frame to the footer's line.</summary>
    internal const float Air = 24f;

    /// <summary>
    /// Where the game has the two (build 27567326, the same on all three screens): the tabs' row ends this
    /// far above the middle, and the footer's line lies this far above the screen's lower edge. Only
    /// used when they cannot be read off the screen.
    /// </summary>
    internal const float TabsAboveMiddle = 390f, LineAboveEdge = 119f;

    /// <summary>A page as reckoned: a row's height, the frame's upper edge, its height with every line there, and how large it is drawn (1, but for a page that has too many rows).</summary>
    internal readonly struct Page
    {
        internal readonly float Row, Top, Height, Scale;
        internal Page(float row, float top, float height, float scale) { Row = row; Top = top; Height = height; Scale = scale; }
    }

    /// <summary>
    /// The page for this room. <paramref name="tabs"/> and <paramref name="line"/>: the lower edge of the
    /// tabs' row and the upper edge of the footer's line. <paramref name="lines"/>: every line a row high
    /// that can stand on the page now, <paramref name="comes"/> of them only sometimes.
    /// <paramref name="around"/>: what else the frame holds, its own margins and the help area.
    /// <paramref name="game"/>: the game's own row, which ours are never higher than.
    /// </summary>
    internal static Page Reckon(float tabs, float line, int lines, int comes, float around, float game)
    {
        float highest = tabs - Air, lowest = line + Air, room = highest - lowest;
        float row = game;
        if (lines > 0) row = Math.Min(game, Math.Max(LeastRow, (float)Math.Floor((room - around) / lines)));

        float whole = lines * row + around;
        float scale = whole > room && room > 0f ? room / whole : 1f;
        whole *= scale;

        // Centred like the game's own pages, by the lines that are always there; the others go below.
        float top = (whole - comes * row * scale) / 2f;
        top = Math.Min(highest, Math.Max(top, lowest + whole));
        return new Page(row, top, whole, scale);
    }
}
