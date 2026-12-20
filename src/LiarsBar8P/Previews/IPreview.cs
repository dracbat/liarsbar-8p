using System;

namespace LiarsBar8P;

/// <summary>
/// One preview of the developers' unreleased content, behind the main menu's COMING SOON
/// (PREVIEWS) entry (<see cref="PreviewHub"/>). Each lives in its own folder under Previews/ and is
/// listed once in <see cref="PreviewHub"/>; nothing else in the mod names it.
///
/// <b>What the hub does, so a preview never has to.</b> It opens a preview only on the main menu
/// (scene SteamTest, its own page up), with no connection, nowhere near ranked or the Arena, on a
/// game build the previews were checked on, and closes it the moment any of that changes. While it
/// is open the main menu cannot react underneath: the menu's keyboard and pad navigation, its
/// input manager, its pad manager and the mod's own update window and changelog all wait
/// (<see cref="PreviewInput"/>). It draws the window, the title, the preview's line and the way out
/// (ESC, or B or START on a pad) and handles them. It catches everything a preview throws: one that
/// throws is closed and switched off for the session, and nothing else goes with it.
///
/// <b>What a preview must never do</b> (the owner's rules): go online, to a table, a lobby or ranked;
/// touch coins, Unity's online services, cloud saves, the developers' servers or matchmaker, or Steam
/// lobbies; write the game's own PlayerPrefs (keep anything in <see cref="PreviewStore"/>, and name the
/// game's own keys a preview's code writes in <see cref="PrefsPrefixes"/>); call Application.Quit or
/// load the menu again; ship the game's assets (using them from the player's own install while it
/// runs is fine). Its words say it is the developers' unreleased content, never their finished
/// feature, and public text (README, CHANGELOG, NOTES, words.tsv) names it only by what the player
/// sees: no internal names, no unannounced details.
///
/// <b>Loading.</b> Keep the class itself free of fields of the game's types: put them in a class of
/// its own that only <see cref="Open"/> reaches. Every preview is made inside a try of its own, so
/// a game update that renames something costs only the preview that names it.
/// </summary>
internal interface IPreview
{
    /// <summary>
    /// Short, lower case, no spaces, never changing: the test driver's name for it
    /// (<c>preview open mayhem</c>) and its storage file's (<see cref="PreviewStore"/>).
    /// </summary>
    string Id { get; }

    /// <summary>The name on its row and its window, in English capitals. Shown through <see cref="Words.T"/>, so words.tsv has it.</summary>
    string Title { get; }

    /// <summary>
    /// One line under the title, in English: what it is, and that it is the developers' unreleased
    /// content (stand-ins by FULLY LOADED said as such). Through <see cref="Words.T"/> as well.
    /// </summary>
    string Blurb { get; }

    /// <summary>
    /// Whether it can open on this copy now, and if not, why, in English for the log (never shown).
    /// Asked about once a second while the main menu is up, and again on every click, so cheap: no
    /// search of the scene. The hub's own conditions (menu, connection, build) are already met.
    /// </summary>
    bool Available(out string why);

    /// <summary>
    /// Build into <paramref name="window"/>: its <see cref="PreviewWindow.Content"/>, a picture from
    /// <see cref="PreviewWindow.Picture"/>, or a canvas of its own at <see cref="PreviewWindow.OwnCanvasOrder"/>.
    /// Throwing closes the window (<see cref="Close"/> is still called) and switches the preview off
    /// for the session.
    /// </summary>
    void Open(PreviewWindow window);

    /// <summary>
    /// Undo everything <see cref="Open"/> and <see cref="Frame"/> did that the window does not undo
    /// itself (the window destroys its own objects, pictures and sound sources, gives the menu music,
    /// the cursor and the menu's input back, and saves <see cref="PreviewStore"/>). Called exactly once
    /// per open, however it ended: ESC, B or START, the hub's guard, an error, a scene change. It may
    /// find its objects already destroyed by a scene change: check before use. Must not throw.
    /// </summary>
    void Close();

    /// <summary>
    /// Every frame while open, from the mod's ticker's Update, starting the frame after
    /// <see cref="Open"/>: the key that opened it never reaches it. Read input here (legacy Input or
    /// the Input System) and step the preview.
    /// </summary>
    void Frame();

    /// <summary>Every frame while open, from the mod's ticker's LateUpdate, after the game's own Update and animation.</summary>
    void Late();

    // ------------------------------------------------------------ optional: defaults below

    /// <summary>One line for the test driver's <c>preview state</c>: what it is doing, in English, with no names and nothing typed.</summary>
    string State() => "";

    /// <summary>
    /// The test driver's <c>preview do ...</c> while this preview is open: the line after "do",
    /// and an answer for the log, or null for a line it does not know. It runs in the kit's real
    /// Steam copies too, so it may do only what the player could do in the preview (its keys and
    /// buttons, its own test helpers such as a bot playing it) or read its state: never anything
    /// that touches a lobby, a table or the network.
    /// </summary>
    string Drive(string line) => null;

    /// <summary>
    /// The preview's own Harmony patch classes and a label for each, or null. They go on through the
    /// mod's own Plugin.Apply the first time the preview opens, never before and never on a build
    /// the previews were not checked on, and once only. One that fails keeps the preview shut for
    /// the session. Every patch must leave the game's code alone unless the object is the preview's
    /// own (compare <c>__instance.Pointer</c>), so the day the developers release the real thing it
    /// is never touched.
    /// </summary>
    (Type Patch, string Label)[] Patches => null;

    /// <summary>
    /// The beginnings of the game's own PlayerPrefs keys this preview's code writes (the developers'
    /// code saving its settings), or null. While the preview is open, and for a second after, a
    /// write to such a key never reaches the game's PlayerPrefs: it is kept in the preview's
    /// <see cref="PreviewStore"/> under the same key instead, for the preview to read back and hand
    /// to the game's code itself on the next open. Reads are left alone (the game's code finds
    /// nothing and uses its defaults). "" takes every key.
    /// </summary>
    string[] PrefsPrefixes => null;

    /// <summary>
    /// Scenes this preview loads itself and may be open in, or null for a preview that stays on the
    /// main menu (all of them but a walk through the bars). While one of these is the active scene
    /// the hub skips its main-menu checks for this preview (the connection, ranked and Arena checks
    /// stay), and the mod's table and lobby features stand aside (<see cref="PreviewHub.OwnsScene"/>).
    /// Such a preview's <see cref="Close"/> takes the game back to the main menu the game's own way.
    /// </summary>
    string[] Scenes => null;

    /// <summary>
    /// Every frame, open or not, from the hub's frame outside the Arena: what this preview still
    /// looks after once its window has gone. Only the bar walk has any: a bar of its own that it left
    /// to a connection of the game's, in case that connection ends with the bar still up. Cheap (a
    /// flag first), and never acting at a table, in a lobby or while a connection runs. Throwing
    /// switches the preview off for the session. Nothing by default.
    /// </summary>
    void LookAfter() { }
}
