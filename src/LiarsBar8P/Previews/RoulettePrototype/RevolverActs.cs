using UnityEngine;

namespace LiarsBar8P;

/// <summary>What a player of the old revolver table did, as the list in the preview's window offers it.</summary>
internal enum RevolverMove { Aim, Fire, Click, Reload, PutDown, Cover, Arm, Die, Again }

/// <summary>
/// One line of the list: its words (English, shown through Words.T), the driver's name for it, what it does, the seat it aims at
/// (for <see cref="RevolverMove.Aim"/>) and its number key, if it has one.
/// </summary>
internal readonly struct RevolverAct
{
    internal readonly string Label;
    internal readonly string Key;
    internal readonly RevolverMove Move;
    internal readonly int Seat;
    internal readonly KeyCode Number;

    internal RevolverAct(string label, string key, RevolverMove move, int seat, KeyCode number)
    {
        Label = label;
        Key = key;
        Move = move;
        Seat = seat;
        Number = number;
    }

    /// <summary>The number on its line ("1" to "9", "0"), or "" for a line with none.</summary>
    internal string NumberWords =>
        Number >= KeyCode.Alpha0 && Number <= KeyCode.Alpha9 ? ((int)(Number - KeyCode.Alpha0)).ToString() : "";
}

/// <summary>
/// The table's moves, in the developers' own terms. Their code (the table player's component, read
/// in the dumps of build 27511429) drives the character's animator with nine values, and the moves
/// below set them the way it did, with its own waits:
///
///   - The seat aimed at is <c>Direction</c>: 0 the player's own head, 1 the seat across, 2 the seat
///     to the left, 3 the seat to the right; <c>HaveGun</c> is the turn (the gun is out).
///   - A shot: holding the button cocks the gun after half a second (<c>Hold</c>); letting go fires
///     (<c>Hold</c> off, <c>Fire</c> on) or clicks on an empty chamber (<c>Hold</c> off only), and
///     <c>Fire</c> goes off a second later.
///   - A reload is <c>Reloading</c> for 3.8 s; putting the gun down is <c>DropGun</c> for 2 s, then
///     the turn passes (<c>HaveGun</c> off).
///   - Covering (<c>Covering</c>) is what a player did while another aimed at them: shot while
///     covering, they lost the arm instead of their life (<c>ArmCut</c>), and 2.8 s later played on
///     one-handed (the one-handed layer at full weight).
///   - Death is <c>DEAD</c> with the death layer at full weight.
///
/// So each move reaches its animation through the developers' own transitions, not by jumping to a
/// state, and looks as their game would have played it. What their code did beyond the animator is
/// left out: the bullets, the turn, the network, and the arm and head it took off with their blood.
/// </summary>
internal static class RevolverActs
{
    internal static readonly RevolverAct[] All =
    {
        new(RevolverWords.AimSelf, "aimself", RevolverMove.Aim, 0, KeyCode.Alpha1),
        new(RevolverWords.AimLeft, "aimleft", RevolverMove.Aim, 2, KeyCode.Alpha2),
        new(RevolverWords.AimAcross, "aimacross", RevolverMove.Aim, 1, KeyCode.Alpha3),
        new(RevolverWords.AimRight, "aimright", RevolverMove.Aim, 3, KeyCode.Alpha4),
        new(RevolverWords.Fire, "fire", RevolverMove.Fire, 0, KeyCode.Alpha5),
        new(RevolverWords.Click, "click", RevolverMove.Click, 0, KeyCode.Alpha6),
        new(RevolverWords.Reload, "reload", RevolverMove.Reload, 0, KeyCode.Alpha7),
        new(RevolverWords.PutDown, "putdown", RevolverMove.PutDown, 0, KeyCode.Alpha8),
        new(RevolverWords.Cover, "cover", RevolverMove.Cover, 0, KeyCode.Alpha9),
        new(RevolverWords.Arm, "arm", RevolverMove.Arm, 0, KeyCode.Alpha0),
        new(RevolverWords.Die, "die", RevolverMove.Die, 0, KeyCode.None),
        new(RevolverWords.Again, "again", RevolverMove.Again, 0, KeyCode.Backspace),
    };

    // ------------------------------------------------------------------ the developers' waits (seconds)

    /// <summary>From pressing the trigger to the gun cocked (their Canfire).</summary>
    internal const float CockTime = 0.5f;

    /// <summary>From the shot to <c>Fire</c> going off again (their FireEnd).</summary>
    internal const float FireTime = 1f;

    /// <summary>A reload (their ReloadTime).</summary>
    internal const float ReloadTime = 3.8f;

    /// <summary>The gun going down until the turn passes (their DropGunEnd).</summary>
    internal const float PutDownTime = 2f;

    /// <summary>From losing the arm to playing on one-handed (their WaitForLayerDown).</summary>
    internal const float OneHandTime = 2.8f;

    /// <summary>
    /// The preview's own: time for an aim to blend in before the next step, and for a guard to come
    /// up before the arm is hit (two of the animator's quarter-second blends, and some room).
    /// </summary>
    internal const float AimFirst = 0.35f;
    internal const float CoverFirst = 0.8f;

    /// <summary>The line whose driver name or number this is, or -1.</summary>
    internal static int Find(string word)
    {
        if (string.IsNullOrEmpty(word)) return -1;
        if (int.TryParse(word, out int n) && n >= 1 && n <= All.Length) return n - 1;
        for (int i = 0; i < All.Length; i++)
            if (All[i].Key == word) return i;
        return -1;
    }
}
