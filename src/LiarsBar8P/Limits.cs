namespace LiarsBar8P;

/// <summary>
/// The one place the mod decides how many players a table holds.
///
/// Two numbers, and they mean different things:
///
///   <see cref="Max"/>            what this install is configured to allow. Everything
///                                that raises a cap reads this and nothing else.
///   <see cref="VanillaPlayers"/> what the game shipped with. This is a fact about the
///                                game, not a setting, and is used to scale things in
///                                proportion - cards per player, the seat circle. Tying
///                                it to the configured maximum would silently change the
///                                deck's composition.
/// </summary>
internal static class Limits
{
    /// <summary>Seats the game was built around. Never changes.</summary>
    public const int VanillaPlayers = 4;

    /// <summary>The number this process started with, kept for its whole life (0 until <see cref="Pin"/>).</summary>
    private static int _pinned;

    /// <summary>
    /// From <c>Plugin.Load</c>, right after the setting is read: this process keeps the number it
    /// started with. The FULLY LOADED tab in the game's settings can change the setting while the game
    /// runs; the change is saved at once and used from the next start, so caps, joins, the transport,
    /// turn order, the deal and the lobby list never disagree about the size of a table.
    /// </summary>
    internal static void Pin()
    {
        if (_pinned == 0 && Plugin.MaxPlayers != null) _pinned = Plugin.MaxPlayers.Value;
    }

    /// <summary>
    /// Configured maximum, as this process started with it. Falls back to eight if settings are not
    /// loaded yet. Held to four for the session when a piece of the core did not go on
    /// (<see cref="FeatureHealth.Clamped"/>), so a table above four is then neither hosted nor
    /// joined. The config file keeps its own value.
    /// </summary>
    public static int Max
    {
        get
        {
            int configured = Running;
            return FeatureHealth.Clamped ? System.Math.Min(configured, VanillaPlayers) : configured;
        }
    }

    /// <summary>The number this process runs with, before any hold to four.</summary>
    internal static int Running => _pinned > 0 ? _pinned : Plugin.MaxPlayers != null ? Plugin.MaxPlayers.Value : 8;

    /// <summary>The number the settings file holds now: the next start's.</summary>
    internal static int Chosen => Plugin.MaxPlayers != null ? Plugin.MaxPlayers.Value : Running;

    /// <summary>A change waits for the next start.</summary>
    internal static bool Pending => _pinned > 0 && Chosen != _pinned;

    /// <summary>Highest seat index at the configured maximum.</summary>
    public static int MaxSlot => Max - 1;

    /// <summary>
    /// What a lobby hosted here actually seats. The caps only ever raise the game's own four,
    /// so a <see cref="Max"/> below that still makes a lobby of four.
    /// </summary>
    public static int LobbySeats => System.Math.Max(Max, VanillaPlayers);
}
