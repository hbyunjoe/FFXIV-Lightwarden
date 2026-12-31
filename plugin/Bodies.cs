using System.Collections.Generic;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.Interop;
using SceneObjectType = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.ObjectType;

namespace Lightwarden;

internal static unsafe class Bodies
{
    private const int GposeActor = 201, Each = 8;
    private static readonly List<int> places = new(256);
    private static int frame, looked = -Each;
    private static nint you, copy;

    /// <summary>Each frame update.</summary>
    public static void Frame() => frame++;

    /// <summary>The places, from low to high (another zone, GPose begun or ended: looked up at once).</summary>
    public static List<int> Places(System.Span<Pointer<GameObject>> objects)
    {
        nint y = objects.Length > 0 ? (nint)objects[0].Value : 0, c = objects.Length > GposeActor ? (nint)objects[GposeActor].Value : 0;
        if (frame - looked < Each && places.Count > 0 && y == you && c == copy) return places;
        looked = frame; you = y; copy = c;
        places.Clear();
        for (var i = 0; i < objects.Length; i++)
        {
            var go = objects[i].Value;
            if (go == null) continue;
            if (i != 0 && i != GposeActor && (go->DrawObject == null || go->DrawObject->Object.GetObjectType() != SceneObjectType.CharacterBase)) continue;
            places.Add(i);
        }
        return places;
    }
}
