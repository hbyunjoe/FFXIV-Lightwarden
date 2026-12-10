using System;
using System.Reflection;
using System.Runtime.InteropServices;

namespace Lightwarden;

internal sealed class CsCheck
{
    public required string Id;
    public required string TypeName;
    public required Func<Type> TypeOf;
    public required string Field;
    public required int Offset;
    public required ulong Features;
    public bool Ok = true;
    public bool Checked;
    public string Status = "not checked";

    public void Evaluate()
    {
        Checked = false;
        Ok = true;
        Type Type;
        try { Type = TypeOf(); }
        catch (Exception ex)
        {
            Ok = false;
            Status = $"ClientStructs has no {TypeName} now (renamed or removed: {ex.GetType().Name}); the features using it are off";
            return;
        }
        try
        {
            int have;
            if (Field.Length == 0)
            {
                var size = Type.StructLayoutAttribute?.Size ?? 0;
                if (size <= 0) { Status = $"can't check: ClientStructs gives no size for {Type.Name}"; return; }
                have = size;
            }
            else
            {
                var f = Type.GetField(Field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (f == null) { Status = $"can't check: ClientStructs has no {Type.Name}.{Field} now"; return; }
                var a = f.GetCustomAttribute<FieldOffsetAttribute>();
                if (a == null) { Status = $"can't check: {Type.Name}.{Field} has no fixed offset"; return; }
                have = a.Value;
            }
            Checked = true;
            Ok = have == Offset;
            Status = Ok ? $"agrees (0x{Offset:X})" : $"ClientStructs now has 0x{have:X}, Lightwarden 0x{Offset:X}";
        }
        catch (Exception ex) { Ok = true; Checked = false; Status = "can't check: " + ex.Message; }
    }

    private string ShortType => TypeName[(TypeName.LastIndexOf('.') + 1)..];
    public string Name => Field.Length == 0 ? $"size of {ShortType}" : $"{ShortType}.{Field}";
}

/// <summary>(plugin 1.23) ClientStructs' own resolved address for what a code probe finds (Dalamud resolves ClientStructs' signatures at its start).</summary>
internal sealed class AddressCheck
{
    public required string Probe;
    public required string Name;
    public required Func<nint> Get;
    public string Status = "not checked";
}
