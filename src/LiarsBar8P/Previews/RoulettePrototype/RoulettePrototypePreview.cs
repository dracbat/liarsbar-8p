using System;

namespace LiarsBar8P;

/// <summary>
/// THE OLD REVOLVER TABLE: the developers' early, unused revolver table, from before their released
/// Liar's Roulette (not that, and no practice of it: the owner removed that). Its three characters,
/// Bristle, Foxy and Toar, and the animations the developers made for it, played one character at a
/// time in a window on the main menu, offline, on this PC.
///
/// <b>What is in the game, and what is not.</b> The table's players are still in the game's files:
/// one for each of the three, with a revolver in hand and an animator of its own (aim at your own
/// head or at the seat to the left, across or to the right, cock, fire, click on an empty chamber,
/// reload, put the gun down, cover up, lose an arm and play on one-handed, die), and the code that
/// drove them. The table is not: no scene, no table, no manager and no game mode, so it cannot be
/// played. So this shows what can honestly be shown, the characters and their animations, driven
/// the way the developers' own code drove them (<see cref="RevolverActs"/>), with the game's own
/// revolver sounds. Their blood, the arm and the head their code took off, the bullets and the turns
/// are left out, and the window says so.
///
/// <b>How.</b> Copies of the three are made with every script of the game's taken off before they
/// are ever switched on (<see cref="RevolverCast"/>), so nothing of the game's code runs, nothing
/// reaches Mirror and nothing is saved, and filmed by a camera and lights of the mod's own far above
/// the menu's scene into a picture the window shows (<see cref="RevolverStudio"/>). No patch, no
/// PlayerPrefs, no network, no scene load: the main menu stays as it is underneath.
///
/// This class names nothing of the game's, so a game update that renames what it uses costs only
/// this preview, which then stays shut for the session and logs why. The recipe and its checks:
/// tools/isil_out/ov/v330/town/assess_town-other.json and check_town-other.json.
/// </summary>
internal sealed class RoulettePrototypePreview : IPreview
{
    private RevolverTable _table;

    /// <summary>Why it cannot run on this copy, found once and kept for the session, or null.</summary>
    private string _off;

    public string Id => "rouletteproto";
    public string Title => "THE OLD REVOLVER TABLE";
    public string Blurb => "The developers' early, unused revolver table: its characters and their animations.";

    public bool Available(out string why)
    {
        if (_off != null)
        {
            why = _off;
            return false;
        }
        try
        {
            if (RevolverTable.CanOpen(out why)) return true;
            why ??= "it cannot open now";
            return false;
        }
        catch (Exception e)
        {
            // A piece it needs missing from this game: it stays missing all session.
            _off = $"the game's pieces for it are not as this preview was checked on ({Short(e)})";
            why = _off;
            return false;
        }
    }

    public void Open(PreviewWindow window)
    {
        _table = RevolverTable.Make(window);
        string why = _table.Build();
        if (why == null) return;

        // Something it needs is not in this game: nothing is left made, and it says why.
        _table = null;
        _off = why;
        Plugin.Log.LogWarning($"[preview] rouletteproto: cannot run on this copy: {why}");
        window.Leave();
    }

    public void Close()
    {
        var table = _table;
        _table = null;
        if (table == null) return;
        try
        {
            if (table.Broken != null && _off == null)
            {
                _off = table.Broken;
                Plugin.Log.LogWarning($"[preview] rouletteproto: off for this session: {_off}");
            }
            table.Close();
        }
        catch (Exception e) { Plugin.Log.LogWarning($"[preview] rouletteproto: closing failed: {Short(e)}"); }
    }

    public void Frame() => _table?.Frame();

    public void Late() => _table?.Late();

    public string State()
    {
        if (_table != null) return _table.State();
        return _off != null ? $"off: {_off}" : "not open";
    }

    public string Drive(string line) => _table?.Drive(line);

    private static string Short(Exception e)
    {
        var inner = e is TypeInitializationException && e.InnerException != null ? e.InnerException : e;
        return $"{inner.GetType().Name}: {inner.Message}";
    }
}
