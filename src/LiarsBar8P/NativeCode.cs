using System;
using System.Runtime.InteropServices;
using HarmonyLib;
using Il2CppInterop.Common;

namespace LiarsBar8P;

/// <summary>
/// Reading and rewriting constants inside the game's compiled code.
///
/// The game is IL2CPP: some of its player limits are immediate operands baked into
/// machine code, with no field, property or call a Harmony patch could reach. Two of
/// them matter - the deck size in the deal, and the seat number the turn order wraps at.
///
/// Every write here is guarded the same way: locate the exact instruction sequence,
/// confirm the operand still holds the value the game shipped with, write, and restore
/// the original page protection. A pattern that does not match is reported and skipped,
/// so a game update makes a fix stop applying rather than corrupt anything.
/// </summary>
internal static class NativeCode
{
    private const uint PAGE_EXECUTE_READWRITE = 0x40;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool VirtualProtect(IntPtr address, UIntPtr size, uint newProtect, out uint oldProtect);

    /// <summary>Address of a game method's compiled code, via its IL2CPP MethodInfo.</summary>
    internal static IntPtr CodePointer(Type declaring, string method)
    {
        try
        {
            var mi = AccessTools.Method(declaring, method);
            if (mi == null) return IntPtr.Zero;

            var field = Il2CppInteropUtils.GetIl2CppMethodInfoPointerFieldForGeneratedMethod(mi);
            if (field == null) return IntPtr.Zero;

            var methodInfo = (IntPtr)field.GetValue(null);
            if (methodInfo == IntPtr.Zero) return IntPtr.Zero;

            // An Il2CppMethodInfo begins with the pointer to the compiled code.
            return Marshal.ReadIntPtr(methodInfo);
        }
        catch (Exception e)
        {
            Plugin.Log.LogError($"[native] could not resolve {declaring.Name}.{method}: {e.Message}");
            return IntPtr.Zero;
        }
    }

    /// <summary>
    /// The address of a game method's compiled code as IL2CPP's own method table holds it, looked up by
    /// name and argument count. Harmony's patches hook a method's code at its first bytes and never
    /// change that entry, so this is where the method's code really is even after something has
    /// patched it: what a rewrite deep inside a patched method must read (<see cref="LobbyCap"/>).
    /// Zero when the class or the method is not found.
    /// </summary>
    internal static IntPtr OriginalCodePointer(Type declaring, string method, int args)
    {
        try
        {
            var store = typeof(Il2CppInterop.Runtime.Il2CppClassPointerStore<>).MakeGenericType(declaring);
            IntPtr klass = ClassPointer(store);
            if (klass == IntPtr.Zero)
            {
                System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(declaring.TypeHandle);
                klass = ClassPointer(store);
            }
            if (klass == IntPtr.Zero) return IntPtr.Zero;

            IntPtr info = Il2CppInterop.Runtime.IL2CPP.il2cpp_class_get_method_from_name(klass, method, args);
            return info == IntPtr.Zero ? IntPtr.Zero : Marshal.ReadIntPtr(info);
        }
        catch (Exception e)
        {
            Plugin.Log.LogError($"[native] could not look up {declaring.Name}.{method} in the game's method table: {e.Message}");
            return IntPtr.Zero;
        }
    }

    private static IntPtr ClassPointer(Type store)
    {
        const System.Reflection.BindingFlags Static = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static;
        var field = store.GetField("NativeClassPtr", Static);
        if (field != null) return (IntPtr)field.GetValue(null);
        var property = store.GetProperty("NativeClassPtr", Static);
        return property != null ? (IntPtr)property.GetValue(null) : IntPtr.Zero;
    }

    /// <summary>
    /// The game has one method of this name, found the way <see cref="CodePointer"/> finds it. When
    /// that gives no code, this tells a method whose code is not ready yet (true) from one a game
    /// update renamed, removed or gave a second of the same name (false).
    /// </summary>
    internal static bool Has(Type declaring, string method)
    {
        try { return AccessTools.Method(declaring, method) != null; }
        catch { return false; }
    }

    internal static bool TryReadByte(IntPtr code, int offset, out byte value)
    {
        try { value = Marshal.ReadByte(code, offset); return true; }
        catch { value = 0; return false; }
    }

    internal static bool TryReadInt32(IntPtr code, int offset, out int value)
    {
        try { value = Marshal.ReadInt32(code, offset); return true; }
        catch { value = 0; return false; }
    }

    /// <summary>Write over executable code, restoring the original protection afterwards.</summary>
    internal static bool Write(IntPtr site, int size, Action write)
    {
        try
        {
            if (!VirtualProtect(site, (UIntPtr)size, PAGE_EXECUTE_READWRITE, out uint old)) return false;
            write();
            VirtualProtect(site, (UIntPtr)size, old, out _);
            return true;
        }
        catch (Exception e)
        {
            Plugin.Log.LogError($"[native] write failed: {e.Message}");
            return false;
        }
    }

    internal static bool WriteByte(IntPtr site, byte value) =>
        Write(site, 1, () => Marshal.WriteByte(site, value));

    internal static bool WriteInt32(IntPtr site, int value) =>
        Write(site, 4, () => Marshal.WriteInt32(site, value));
}
