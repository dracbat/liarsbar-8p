using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// Easy Anti-Cheat in the game switches the mod off before it touches anything.
///
/// The game already carries Epic's online library and code of its own for Easy Anti-Cheat, not in
/// use. An anti-cheat that arrives with a later update may take any change to the game for
/// cheating, and a mod that patched the game then would put every player who has it at risk. So at
/// every start, before the first patch, this looks for what Easy Anti-Cheat puts in a game's folder
/// once it is part of the game: a folder of its own, the launcher that starts the game through it,
/// and its setup. Any one of them, and the mod loads the way FULLY LOADED OFF loads
/// (<c>Plugin.LoadOff</c>): the switch on the main menu and nothing else, no patch, no lobby key, no
/// update check, whatever the setting says. The main menu says why in one line, and the switch
/// stays at OFF (<see cref="FullyLoadedSwitch"/>).
///
/// It only reads the game folder: nothing of Easy Anti-Cheat's or Epic's is loaded, called or
/// patched. Epic's own pieces are not signs: its library, which every copy of the game has today in
/// the game's Plugins folder, and its bootstrapper (EOSBootstrapper.exe), which a game ships for
/// Epic's overlay with or without Easy Anti-Cheat. Neither does anything about anybody's game by
/// itself, and a sign that is wrong would switch every player off with no way back but a reinstall.
///
/// The installers refuse to install into a game folder with any of the same signs in it.
///
/// <b>Developer test switch.</b> <c>LIARSBAR8P_EAC_TEST=1</c>, beside the harness's own
/// <c>LIARSBAR8P_DEV</c>, starts as if a sign were there, so the switched-off start can be tested
/// without putting anything into the game folder.
/// </summary>
internal static class EacTripwire
{
    // Every word a player sees from this class. FULLY LOADED stays as it is.
    private const string Message = "Easy Anti-Cheat is now part of Liar's Bar.\n" +
                                   "FULLY LOADED has switched itself off so nothing is flagged. Watch the mod's page for news.";

    /// <summary>A folder Easy Anti-Cheat brings, in the game's own folder.</summary>
    private const string Folder = "EasyAntiCheat";

    /// <summary>Files it brings there: the protected launcher and its setup. Any file named like the folder counts too.</summary>
    private static readonly string[] Files = { "start_protected_game.exe", "EasyAntiCheat_EOS_Setup.exe" };

    private const string TestVariable = "LIARSBAR8P_EAC_TEST";

    private const float LineHeight = 58f;
    private const float LineSize = 18f;

    private static ModCanvas.Line _line;

    /// <summary>Easy Anti-Cheat is part of the game: this start is the switch and nothing else.</summary>
    internal static bool Tripped { get; private set; }

    /// <summary>
    /// From <c>Plugin.Load</c>, before anything is patched. Looks once, logs what it found by name
    /// only (never a path, which holds the player's user name), and never throws.
    /// </summary>
    internal static bool Found()
    {
        try
        {
            if (Dev.FromHarness && Environment.GetEnvironmentVariable(TestVariable) == "1")
            {
                Tripped = true;
                Plugin.Log.LogWarning($"[eac] developer test ({TestVariable}=1): starting as if Easy Anti-Cheat were part of the game - " +
                                      "only the switch is on");
                return true;
            }

            var signs = Signs(BepInEx.Paths.GameRootPath);
            if (signs.Count == 0)
            {
                Plugin.Log.LogInfo($"[eac] no Easy Anti-Cheat in the game folder (looked for the {Folder} folder, " +
                                   $"{string.Join(", ", Files)} and {Folder}* files)");
                return false;
            }

            Tripped = true;
            Plugin.Log.LogWarning($"[eac] Easy Anti-Cheat is part of the game ({string.Join(", ", signs)}) - " +
                                  $"{Plugin.DisplayName} has switched itself off: only the switch is on");
            return true;
        }
        catch (Exception e)
        {
            // Not able to look is not a sign: the folder is the game's, and the game is running from it.
            Plugin.Log.LogWarning($"[eac] could not look for Easy Anti-Cheat in the game folder ({e.GetType().Name})");
            return false;
        }
    }

    /// <summary>The signs in this folder, by name.</summary>
    private static List<string> Signs(string root)
    {
        var found = new List<string>();
        if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) return found;

        if (Directory.Exists(Path.Combine(root, Folder))) found.Add(Folder + "/");
        foreach (string name in Files)
            if (File.Exists(Path.Combine(root, name))) found.Add(name);
        foreach (string file in Directory.GetFiles(root, Folder + "*"))
        {
            string name = Path.GetFileName(file);
            if (!found.Contains(name)) found.Add(name);
        }
        return found;
    }

    /// <summary>
    /// From <see cref="ModTicker"/>, switched off. The reason on the main menu, in the game's type at
    /// the top of the screen where the tag would be, and nowhere else.
    /// </summary>
    internal static void Tick()
    {
        if (!Tripped || !ModCanvas.Build()) return;

        _line ??= ModCanvas.NewLine("eac", new Vector2(0.5f, 1f), LineHeight, LineSize, ModCanvas.Cream, rule: true);
        _line.Set(FullyLoadedSwitch.AtMenu ? Words.T(Message) : null);
    }
}
