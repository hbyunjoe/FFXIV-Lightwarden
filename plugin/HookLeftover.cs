using System;

namespace Lightwarden;

internal enum HookLeftoverVerdict : byte { NotAJump, Ours, NotVerified }

internal static class HookLeftover
{
    public const int MaxDepth = 32;

    /// <summary>Reads count bytes at address into dst; false when that memory can't be read.</summary>
    public delegate bool Reader(long address, Span<byte> dst);

    /// <summary>A pointer jump at code.</summary>
    public static bool PointerJump(ReadOnlySpan<byte> code, long at, out int length, out long pointerAt)
    {
        length = 0; pointerAt = 0;
        if (code.Length >= 7 && code[0] == 0xFF && code[1] == 0x24 && code[2] == 0x25)
        { length = 7; pointerAt = BitConverter.ToInt32(code[3..7]); return true; }
        if (code.Length >= 6 && code[0] == 0xFF && code[1] == 0x25)
        { length = 6; pointerAt = at + 6 + BitConverter.ToInt32(code[2..6]); return true; }
        return false;
    }

    /// <summary>Where a jump at code goes.</summary>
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
        if (b[0] != 0xFF || !read(at, b)) return -1;
        if (PointerJump(b, at, out _, out var p)) return ReadPointer(read, p);
        if (read(at, b[..6]) && PointerJump(b[..6], at, out _, out p)) return ReadPointer(read, p);
        return -1;
    }

    private static long ReadPointer(Reader read, long at)
    {
        Span<byte> p = stackalloc byte[8];
        return at > 0 && read(at, p) ? BitConverter.ToInt64(p) : -1;
    }

    /// <summary>Fn: the hooked function's address; pristine.</summary>
    public static HookLeftoverVerdict Check(Reader read, long fn, ReadOnlySpan<byte> pristine, int hookLength, out int depth, out string why)
    {
        depth = 0; why = "";
        if (hookLength < 6 || hookLength > 32 || pristine.Length < hookLength) { why = "bad arguments"; return HookLeftoverVerdict.NotVerified; }
        Span<byte> head = stackalloc byte[32];
        if (!read(fn, head[..hookLength])) { why = "the function's start couldn't be read"; return HookLeftoverVerdict.NotVerified; }
        if (!PointerJump(head[..hookLength], fn, out var jl, out _)) return HookLeftoverVerdict.NotAJump;
        for (var i = jl; i < hookLength; i++)
            if (head[i] != 0x90) { why = $"byte {i} after the jump isn't a NOP"; return HookLeftoverVerdict.NotVerified; }
        var x = fn;
        var seen = new long[MaxDepth + 1];
        Span<byte> code = stackalloc byte[32];
        for (depth = 0; depth < MaxDepth; depth++)
        {
            if (!read(x, code[..7]) || !PointerJump(code[..7], x, out _, out var p1)) { why = $"link {depth + 1}: not a pointer jump"; return HookLeftoverVerdict.NotVerified; }
            var wrapper = ReadPointer(read, p1);
            if (wrapper <= 0) { why = $"link {depth + 1}: its pointer couldn't be read"; return HookLeftoverVerdict.NotVerified; }
            if (!read(wrapper, code[..7]) || !PointerJump(code[..7], wrapper, out _, out var p2))
            { why = $"link {depth + 1}: the hook's wrapper isn't a disabled one (a live hook, someone else's?)"; return HookLeftoverVerdict.NotVerified; }
            var stub = ReadPointer(read, p2);
            if (stub <= 0) { why = $"link {depth + 1}: the stub's pointer couldn't be read"; return HookLeftoverVerdict.NotVerified; }
            foreach (var s in seen[..depth]) if (s == stub) { why = "the chain loops"; return HookLeftoverVerdict.NotVerified; }
            seen[depth] = stub;
            if (!read(stub, code[..hookLength])) { why = $"link {depth + 1}: the stub couldn't be read"; return HookLeftoverVerdict.NotVerified; }
            if (code[..hookLength].SequenceEqual(pristine[..hookLength]))
            {
                var back = JumpTarget(read, stub + hookLength);
                if (back != fn + hookLength) { why = $"link {depth + 1}: the stub doesn't return to the function behind its first instructions"; return HookLeftoverVerdict.NotVerified; }
                depth++;
                return HookLeftoverVerdict.Ours;
            }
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
