using System;
using System.Collections.Generic;
using HarmonyLib;

namespace LiarsBar8P;

/// <summary>
/// The lobby's own idea of a full table, which the game's 19 Dec 2026 update (build 27511429)
/// compiled into its code.
///
/// The lobby asks how many a table holds in three places: when the lobby loads and whenever a
/// mode tab is clicked (<c>ChangeGameMode</c>, <c>ApplyLobbyCapacity</c>), for Mirror's connection
/// limit and the Steam member limit, and every frame (<c>Update</c>), for whether the host's
/// START may show: more players than that and START goes dark. Up to build 26646979 all three
/// called <c>CustomNetworkManager.LobbyMaxPlayers</c>, which <see cref="CapPatches"/> raises. Build
/// 27511429 builds that answer into each of them as "the Arena ? 10 : 4" and never calls the getter
/// at all. Left alone, a table of five or more can never start, and every lobby load and mode tab
/// puts Mirror's limit back to four, so a fifth person is turned away before
/// <see cref="JoinFix"/> can raise it.
///
/// The 4 is an operand inside compiled code, so it is rewritten in memory, the way
/// <see cref="TurnOrderFix"/> rewrites the turn order's seat number. Each of the three methods must
/// hold this sequence exactly once:
///
///     cmp dword ptr [reg+disp32], 7   ; the game's mode is the Arena?
///     mov r32, 10                     ; the Arena's limit, left alone
///     mov r32, 4                      ; a table's limit: the operand rewritten
///     cmovne r32, r32
///
/// and the operand must still say 4 (or what this copy wrote there itself). It becomes the table
/// size this install allows, <see cref="Limits.LobbySeats"/>. All three or none: with only some,
/// START would light for a table Mirror then refuses to fill, or the other way round. A method
/// without the sequence is a failed piece of the core (<see cref="Missed"/>), which holds every
/// table to four, and then the code is exactly as shipped.
///
/// A method that still calls the getter instead (build 26646979's shape) needs nothing written:
/// <see cref="CapPatches"/> raises the getter's answer. So this version keeps eight seats on that
/// build too.
///
/// Nothing here is a Harmony patch on those three. Harmony's patches on <c>LobbyController.Update</c>
/// elsewhere in the mod hook only that method's first bytes, and the operand is far inside it; the
/// code is found through IL2CPP's own method table (<see cref="NativeCode.OriginalCodePointer"/>),
/// which no patch changes. The one patch here is on <c>LobbyController.Start</c>: each lobby that
/// opens puts the operand in step with <see cref="Limits.LobbySeats"/> again, which is four once a
/// piece of the core has failed during the session.
/// </summary>
[HarmonyPatch]
internal static class LobbyCap
{
    /// <summary>
    /// The three methods, and how far into each to look. On build 27511429 they are 0xB2, 0x288 and
    /// 0x2BAE bytes long, with the sequence at +0x36, +0x126 and +0x2A6C. Each window stops well short
    /// of the next method that holds the same sequence (ChangeGameMode starts 0x5A0 after
    /// ApplyLobbyCapacity), so a match counted twice means the code has changed shape.
    /// Update has room to spare, since it is the longest and grows with the game: on build 27652223
    /// its sequence lies 8 bytes further in, and no method after it holds another.
    /// ApplyLobbyCapacity has no caller in the game's code in either build: it is rewritten while it
    /// is there, and a game that drops it altogether has lost nothing (Optional).
    /// </summary>
    private static readonly (string Method, int Args, int Scan, bool Optional)[] Sites =
    {
        ("ApplyLobbyCapacity", 0, 1024, true),
        ("ChangeGameMode", 1, 2048, false),
        ("Update", 0, 16384, false),
    };

    private const int Arena = 10;
    private const string Getter = "get_LobbyMaxPlayers";

    /// <summary>The write itself, by its label in the health table when it fails.</summary>
    private const string Write = "the write";

    private static readonly List<IntPtr> _operands = new();
    private static readonly List<string> _missed = new();
    private static bool _resolved;
    private static int _written = Limits.VanillaPlayers;

    /// <summary>
    /// Every method left as shipped, by its label in the health table. <c>Plugin.Load</c> counts each
    /// as a failed piece of the core (<see cref="FeatureHealth"/>), which holds tables to four.
    /// </summary>
    internal static IReadOnlyList<string> Missed => _missed;

    /// <summary>A method's name in the health table, and for the developer test switch (LIARSBAR8P_FAIL).</summary>
    internal static string Label(string method) => "the lobby's table size: " + method;

    /// <summary>The table size the lobby's code holds now, for the log and the test driver.</summary>
    internal static int Written => _written;

    /// <summary>
    /// From <c>Plugin.Load</c>: find the three operands and write the table size. Everything it cannot
    /// find or write is named in <see cref="Missed"/>, a failed piece of the core: there is no "try
    /// again later", because IL2CPP has every method's code ready once it has been looked up.
    /// </summary>
    internal static void Install()
    {
        if (_resolved) { Sync("at load"); return; }

        // A game that still calls the getter from a method needs nothing written there: CapPatches
        // raises the getter's answer. That is build 26646979's shape, so this version plays there too.
        IntPtr getter = NativeCode.OriginalCodePointer(typeof(CustomNetworkManager), Getter, 0);

        var found = new List<IntPtr>();
        int asks = 0;
        foreach (var (method, args, scan, optional) in Sites)
        {
            if (FeatureHealth.FailsOnPurpose(Feature.None, Label(method)))
            {
                Plugin.Log.LogWarning($"[lobbycap] {method}: left as shipped on purpose for a developer test (LIARSBAR8P_FAIL)");
                Miss(method);
                continue;
            }

            // IL2CPP sets a class's methods up when they are looked up, so a method that is there with
            // these arguments always has its code by now: no answer means it changed or went.
            var code = NativeCode.OriginalCodePointer(typeof(LobbyController), method, args);
            if (code == IntPtr.Zero)
            {
                bool named = NativeCode.Has(typeof(LobbyController), method);
                if (!named && optional)
                {
                    Plugin.Log.LogInfo($"[lobbycap] {method}: not in this game any more - nothing there to rewrite");
                    continue;
                }
                Plugin.Log.LogWarning(named
                    ? $"[lobbycap] {method}: no longer takes {args} argument(s), or could not be looked up - left as shipped"
                    : $"[lobbycap] {method}: the lobby has no method of that name any more - left as shipped");
                Miss(method);
                continue;
            }

            // For the record only: where the interop's own pointer goes, should a patch ever move it.
            var viaInterop = NativeCode.CodePointer(typeof(LobbyController), method);
            if (viaInterop != IntPtr.Zero && viaInterop != code)
                Plugin.Log.LogInfo($"[lobbycap] {method}: the interop points elsewhere than the game's method table - the method table's code is read");

            // Distinct operands, not match positions: a cmp with a 41 prefix matches at two offsets.
            var operands = new HashSet<long>();
            for (int i = 0; i < scan; i++)
            {
                int at = Operand(code, i);
                if (at >= 0) operands.Add((long)code + at);
            }
            int hits = operands.Count;
            IntPtr operand = IntPtr.Zero;
            foreach (long a in operands) { operand = (IntPtr)a; break; }

            if (hits == 0 && getter != IntPtr.Zero && Calls(code, scan, getter))
            {
                asks++;
                continue;
            }
            if (hits != 1)
            {
                Plugin.Log.LogWarning($"[lobbycap] {method}: expected the table size once, found it {hits} time(s) - left as shipped");
                Miss(method);
                continue;
            }
            if (!NativeCode.TryReadInt32(operand, 0, out int now) || (now != Limits.VanillaPlayers && now != _written))
            {
                Plugin.Log.LogWarning($"[lobbycap] {method}: the table size reads {now}, not {Limits.VanillaPlayers} - left as shipped");
                Miss(method);
                continue;
            }
            found.Add(operand);
        }

        _resolved = true;
        if (_missed.Count > 0)
        {
            Plugin.Log.LogWarning($"[lobbycap] {_missed.Count} of {Sites.Length} places not found - the lobby keeps the game's four, so tables are held to four");
            return;
        }
        if (asks > 0)
            Plugin.Log.LogInfo($"[lobbycap] {asks} of {Sites.Length} places still ask CustomNetworkManager.LobbyMaxPlayers, which the player caps raise");

        _operands.AddRange(found);
        if (!Sync("at load")) Miss(Write);
    }

    /// <summary>Whether a direct call (E8 rel32) to <paramref name="target"/> sits in the first <paramref name="scan"/> bytes.</summary>
    private static bool Calls(IntPtr code, int scan, IntPtr target)
    {
        for (int i = 0; i + 5 <= scan; i++)
        {
            if (Byte(code, i) != 0xE8 || !NativeCode.TryReadInt32(code, i + 1, out int rel)) continue;
            if (code + i + 5 + rel == target) return true;
        }
        return false;
    }

    /// <summary>
    /// Every lobby that opens: the operands in step with <see cref="Limits.LobbySeats"/>, or found now if
    /// the load was too early. A late failure is told to <see cref="FeatureHealth"/> at once, which holds
    /// tables to four from then on.
    /// </summary>
    [HarmonyPrefix]
    [HarmonyPatch(typeof(LobbyController), nameof(LobbyController.Start))]
    private static void LobbyOpens()
    {
        try
        {
            if (!_resolved)
            {
                int before = _missed.Count;
                Install();
                for (int k = before; k < _missed.Count; k++) FeatureHealth.Report(Feature.Seats, _missed[k], false);
                return;
            }
            if (!Sync("as a lobby opens")) FeatureHealth.Report(Feature.Seats, Label(Write), false);
        }
        catch (Exception e) { Plugin.Log.LogError($"[lobbycap] {e.Message}"); }
    }

    /// <summary>Write the table size this install allows into all three, if it is not there already.</summary>
    /// <returns>False when a write failed: the lobby is put back to what it held, and that is a failed piece of the core.</returns>
    private static bool Sync(string when)
    {
        if (_operands.Count == 0) return true;
        int want = Limits.LobbySeats;
        if (want == _written) return true;
        if (want < Limits.VanillaPlayers || want > 64)
        {
            Plugin.Log.LogWarning($"[lobbycap] a table of {want} is out of range - the lobby keeps {_written}");
            return true;
        }

        int was = _written;
        for (int k = 0; k < _operands.Count; k++)
        {
            if (NativeCode.WriteInt32(_operands[k], want)) continue;

            // Put back the ones already written rather than leave the three disagreeing.
            for (int j = 0; j < k; j++) NativeCode.WriteInt32(_operands[j], was);
            Plugin.Log.LogError($"[lobbycap] could not write the table size {when} - the lobby keeps {was}");
            return false;
        }
        _written = want;
        Plugin.Log.LogInfo($"[lobbycap] the lobby's table size {was} -> {want} {when} (START, Mirror's limit and the Steam limit; the Arena keeps its {Arena})");
        return true;
    }

    /// <summary>
    /// If the sequence starts at <paramref name="i"/>, the offset of the table size's operand from
    /// <paramref name="code"/>; otherwise -1.
    /// </summary>
    private static int Operand(IntPtr code, int i)
    {
        int p = i;

        // cmp dword ptr [reg+disp32], 7: 83 /7, mod 10, no SIB. An extended base register has 41 first.
        if (Byte(code, p) == 0x41) p++;
        if (Byte(code, p) != 0x83) return -1;
        int modrm = Byte(code, p + 1);
        if (modrm < 0xB8 || modrm > 0xBF || modrm == 0xBC) return -1;
        if (Byte(code, p + 6) != 0x07) return -1;
        p += 7;

        // mov r32, 10
        int ten = MoveImmediate(code, p, out int tenValue);
        if (ten < 0 || tenValue != Arena) return -1;
        p += ten;

        // mov r32, 4: the operand is its last four bytes.
        int four = MoveImmediate(code, p, out int fourValue);
        if (four < 0 || (fourValue != Limits.VanillaPlayers && fourValue != _written)) return -1;
        int operand = p + four - 4;
        p += four;

        // cmovne r32, r32: 0F 45 /r with a register ModRM, after an optional REX prefix.
        int b = Byte(code, p);
        if (b >= 0x40 && b <= 0x4F) b = Byte(code, ++p);
        if (b != 0x0F || Byte(code, p + 1) != 0x45 || Byte(code, p + 2) < 0xC0) return -1;

        return operand;
    }

    /// <summary>"mov r32, imm32" at <paramref name="p"/>: its length (5, or 6 with 41 first) and value, or -1.</summary>
    private static int MoveImmediate(IntPtr code, int p, out int value)
    {
        value = 0;
        int len = 5;
        if (Byte(code, p) == 0x41) { p++; len = 6; }
        int op = Byte(code, p);
        if (op < 0xB8 || op > 0xBF) return -1;
        return NativeCode.TryReadInt32(code, p + 1, out value) ? len : -1;
    }

    private static int Byte(IntPtr code, int offset) => NativeCode.TryReadByte(code, offset, out byte b) ? b : -1;

    private static void Miss(string method)
    {
        string label = Label(method);
        if (!_missed.Contains(label)) _missed.Add(label);
    }
}
