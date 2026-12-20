using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime;

namespace LiarsBar8P;

/// <summary>
/// Whether this copy of the game still has the parts of the developers' slot machine the preview
/// uses, looked up by name in the game itself: the class, then each method by its name and its
/// number of arguments. Nothing of theirs runs for it (no class of theirs is started, so none of
/// their code is touched before the player opens the preview), and each answer is kept for the
/// session, so asking once a second costs nothing.
///
/// The rules are the preview: without them it is unavailable, and the log says which name is gone
/// (<see cref="Ready"/>). Each other part (the sign, the paytable, the countdown, the lever's sounds)
/// is asked for as the preview opens (<see cref="Missing"/>), and one that is gone is left out alone.
///
/// A game update that renames something is first caught by the hub's check of the game's version;
/// this is the second line, for a build where the names moved anyway.
/// </summary>
internal static class LuckProbe
{
    private const string Assembly = "Assembly-CSharp.dll";
    private const string Space = "Town.Slots";

    /// <summary>The rules: the reels' stops, a pull, the line it shows, what it pays, the tease, the gamble.</summary>
    private static readonly (string Method, int Args)[] Rules =
    {
        ("Roll", 0), ("RollGamble", 0), ("Unpack", 2), ("Line", 1), ("Pays", 2), ("Teases", 1),
        ("SymbolAt", 2), ("StopAngle", 1), ("Report", 0),
    };

    private static readonly Dictionary<string, string> _said = new(StringComparer.Ordinal);
    private static string _rules;
    private static bool _rulesAsked;

    /// <summary>The rules are all there; if not, why, in English for the log.</summary>
    internal static bool Ready(out string why)
    {
        if (!_rulesAsked)
        {
            _rulesAsked = true;
            _rules = Missing("SlotsRules", Rules) ?? Missing("SlotSymbol");
        }
        why = _rules;
        return why == null;
    }

    /// <summary>
    /// What of this class of the slot machine's is missing from the game (the class, or one of these
    /// methods), or null when it is all there. Never throws: a lookup that fails counts as missing.
    /// </summary>
    internal static string Missing(string type, params (string Method, int Args)[] methods)
    {
        string key = type + ":" + string.Join(",", Array.ConvertAll(methods ?? Array.Empty<(string, int)>(), m => m.Method + "/" + m.Args));
        if (_said.TryGetValue(key, out string kept)) return kept;

        string why;
        try
        {
            IntPtr klass = IL2CPP.GetIl2CppClass(Assembly, Space, type);
            why = klass == IntPtr.Zero ? $"the game has no {Space}.{type}" : null;
            if (why == null && methods != null)
                foreach (var (method, args) in methods)
                    if (IL2CPP.il2cpp_class_get_method_from_name(klass, method, args) == IntPtr.Zero)
                    {
                        why = $"the game's {type} has no {method} of {args} argument(s)";
                        break;
                    }
        }
        catch (Exception e) { why = $"the game's {type} could not be looked up ({e.GetType().Name}: {e.Message})"; }

        _said[key] = why;
        return why;
    }
}
