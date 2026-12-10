using System;
using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.Game.Object;

namespace Lightwarden;

public static unsafe class LampMapTarget
{
    public const float Max = 4f;

    public static bool Find(out Vector4 sphere)
    {
        sphere = Vector4.Zero;
        var mgr = GameObjectManager.Instance();
        if (mgr == null) return false;
        var objects = mgr->Objects.IndexSorted;
        if (objects.Length == 0 || objects[0].Value == null) return false;
        var player = objects[0].Value->Position;
        if (!float.IsFinite(player.X) || !float.IsFinite(player.Y) || !float.IsFinite(player.Z)) return false;
        sphere = new Vector4(player.X, player.Y + 0.9f, player.Z, Max);
        return true;
    }
}
