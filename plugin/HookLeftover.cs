using System;

namespace Lightwarden;

// (V) task V (1.69.1), new file: a hook left behind by an earlier copy of this plugin (a rebuild while the game runs), recognised
// exactly, so the new copy can hook through it instead of refusing. Pure code (the console test compiles it as it is).
//
// What Dalamud 15.0.4.0 leaves (its source, tag 15.0.4.0, commit 51b4552):
// - Hook<T>.CreateBackend (Dalamud/Hooking/Hook.cs, 239-253) makes a ReloadedHook<T> unless the environment asks for SafetyHook; the
//   backend a plugin passes to IGameInteropProvider.HookFromAddress is ignored (GameInteropProviderPluginScoped.cs 76-83, 113-121).
// - ReloadedHook<T>.Dispose (Internal/ReloadedHook.cs 55-67) only calls Disable; the function's first bytes are never put back while the
//   game runs (HookManager's Unhookers restore them only when Dalamud itself shuts down: Internal/HookManager.cs 83-92, 171-177).
// - goatcorp.Reloaded.Hooks 4.2.2 (Hook.cs, CreateHook / Activate / Disable): the function's first whole instructions covering a jump
//   are replaced by "jmp qword ptr [p]" (FF 24 25 disp32, p a pointer in a buffer below 2 GB; Utilities.AssembleAbsoluteJump) and NOPs
//   to the end of those instructions; p points to the hook's wrapper. Disable writes "jmp qword ptr [q]" over the wrapper's first bytes,
//   q pointing to the original-function stub: those first instructions (re-encoded for the stub's place; ours have no address in them,
//   so the same bytes) and then "jmp fn + length" (E9, or E9 to a jump through a pointer when too far: AssembleRelativeJump). The buffers
//   are never freed. So after an unload: fn -> wrapper (disabled) -> stub -> the game's own first instructions -> back into fn.
// - A new hook on such a function (Reloaded again) takes the leftover jump as "the original" (its length 7, nothing in it to relocate:
//   FunctionPatcher ignores "jmp [abs]"), so after n reloads the chain is n wrappers deep, each stub starting with the jump before it.
//
// Check walks that chain and accepts it only when every link is exactly this: the function's start a pointer jump and NOPs to the end
// of the hook's length; each wrapper a pointer jump (disabled); each stub either the earlier leftover jump (and NOPs) or, at the end of
// the chain, the function's own first bytes from the game's unhooked copy, byte for byte, followed by a jump back into the function at
// its hook's length. Anything else (another plugin's live hook, a different stub, a wrong return, a loop, more than MaxDepth links, an
// unreadable address) is not ours: the caller refuses as before. All reads go through the caller's reader (ReadProcessMemory: a bad
// address fails, never faults).
internal enum HookLeftoverVerdict : byte { NotAJump, Ours, NotVerified }

internal static class HookLeftover
{
    public const int MaxDepth = 32;

    /// <summary>Reads count bytes at address into dst; false when that memory can't be read.</summary>
    public delegate bool Reader(long address, Span<byte> dst);

    /// <summary>A pointer jump at code: "jmp qword ptr [disp32]" (FF 24 25, 7 bytes) or "jmp qword ptr [rip+rel32]" (FF 25, 6 bytes); its
    /// length and the address of its pointer. False for anything else.</summary>
    public static bool PointerJump(ReadOnlySpan<byte> code, long at, out int length, out long pointerAt)
    {
        length = 0; pointerAt = 0;
        if (code.Length >= 7 && code[0] == 0xFF && code[1] == 0x24 && code[2] == 0x25)
        { length = 7; pointerAt = BitConverter.ToInt32(code[3..7]); return true; }
        if (code.Length >= 6 && code[0] == 0xFF && code[1] == 0x25)
        { length = 6; pointerAt = at + 6 + BitConverter.ToInt32(code[2..6]); return true; }
        return false;
    }

    /// <summary>Where a jump at code goes: E9 rel32 (and, when its target is itself a pointer jump, where that one goes: Reloaded's
    /// proxied far jump), or a pointer jump. -1: not a jump (or unreadable).</summary>
    public static long JumpTarget(Reader read, long at)
    {
        Span<byte> b = stackalloc byte[7];
        if (!read(at, b[..5])) return -1;
        if (b[0] == 0xE9)
        {
            var t = at + 5 + BitConverter.ToInt32(b[1..5]);
            Span<byte> c = stackalloc byte[7];
            if (read(t, c) && PointerJump(c, t, out _, out var pp)) { var q = ReadPointer(read, pp); return q > 0 ? q : t; }
            return t;
        }
        if (b[0] != 0xFF || !read(at, b)) return -1;   // (only as many bytes as the jump has)
        if (PointerJump(b, at, out _, out var p)) return ReadPointer(read, p);
        if (read(at, b[..6]) && PointerJump(b[..6], at, out _, out p)) return ReadPointer(read, p);
        return -1;
    }

    private static long ReadPointer(Reader read, long at)
    {
        Span<byte> p = stackalloc byte[8];
        return at > 0 && read(at, p) ? BitConverter.ToInt64(p) : -1;
    }

    /// <summary>fn: the hooked function's address; pristine: its first bytes in the game's unhooked copy (at least hookLength); hookLength:
    /// the whole instructions of its prologue that cover Reloaded's 7-byte jump (10 for the feet's).
    /// depth: the earlier copies' hooks found in the chain.</summary>
    public static HookLeftoverVerdict Check(Reader read, long fn, ReadOnlySpan<byte> pristine, int hookLength, out int depth, out string why)
    {
        depth = 0; why = "";
        if (hookLength < 6 || hookLength > 32 || pristine.Length < hookLength) { why = "bad arguments"; return HookLeftoverVerdict.NotVerified; }
        Span<byte> head = stackalloc byte[32];
        if (!read(fn, head[..hookLength])) { why = "the function's start couldn't be read"; return HookLeftoverVerdict.NotVerified; }
        if (!PointerJump(head[..hookLength], fn, out var jl, out _)) return HookLeftoverVerdict.NotAJump;
        for (var i = jl; i < hookLength; i++)
            if (head[i] != 0x90) { why = $"byte {i} after the jump isn't a NOP"; return HookLeftoverVerdict.NotVerified; }
        var x = fn;          // the code that starts with a leftover jump (the function, then each stub)
        var seen = new long[MaxDepth + 1];
        Span<byte> code = stackalloc byte[32];
        for (depth = 0; depth < MaxDepth; depth++)
        {
            // x: a pointer jump to a wrapper
            if (!read(x, code[..7]) || !PointerJump(code[..7], x, out _, out var p1)) { why = $"link {depth + 1}: not a pointer jump"; return HookLeftoverVerdict.NotVerified; }
            var wrapper = ReadPointer(read, p1);
            if (wrapper <= 0) { why = $"link {depth + 1}: its pointer couldn't be read"; return HookLeftoverVerdict.NotVerified; }
            // the wrapper: disabled, so itself a pointer jump to the original-function stub
            if (!read(wrapper, code[..7]) || !PointerJump(code[..7], wrapper, out _, out var p2))
            { why = $"link {depth + 1}: the hook's wrapper isn't a disabled one (a live hook, someone else's?)"; return HookLeftoverVerdict.NotVerified; }
            var stub = ReadPointer(read, p2);
            if (stub <= 0) { why = $"link {depth + 1}: the stub's pointer couldn't be read"; return HookLeftoverVerdict.NotVerified; }
            foreach (var s in seen[..depth]) if (s == stub) { why = "the chain loops"; return HookLeftoverVerdict.NotVerified; }
            seen[depth] = stub;
            if (!read(stub, code[..hookLength])) { why = $"link {depth + 1}: the stub couldn't be read"; return HookLeftoverVerdict.NotVerified; }
            if (code[..hookLength].SequenceEqual(pristine[..hookLength]))
            {
                // the end of the chain: the game's own first instructions, then back into the function behind them
                var back = JumpTarget(read, stub + hookLength);
                if (back != fn + hookLength) { why = $"link {depth + 1}: the stub doesn't return to the function behind its first instructions"; return HookLeftoverVerdict.NotVerified; }
                depth++;
                return HookLeftoverVerdict.Ours;
            }
            // an earlier copy's hook under this one: the stub starts with that leftover jump (NOPs may follow), then returns into the
            // function within its hook's length (never reached: the jump goes first)
            if (!PointerJump(code[..hookLength], stub, out var sl, out _)) { why = $"link {depth + 1}: the stub holds neither the game's own bytes nor an earlier hook's jump"; return HookLeftoverVerdict.NotVerified; }
            var k = sl;
            while (k < hookLength && code[k] == 0x90) k++;
            var ret = JumpTarget(read, stub + k);
            if (ret < fn + sl || ret > fn + hookLength) { why = $"link {depth + 1}: the stub's return isn't into the function"; return HookLeftoverVerdict.NotVerified; }
            x = stub;
        }
        why = $"more than {MaxDepth} hooks deep";
        return HookLeftoverVerdict.NotVerified;
    }
}
