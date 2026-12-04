using System;
using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using CharacterBase = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.CharacterBase;
using SceneObjectType = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.ObjectType;

namespace Lightwarden;

// (plugin 1.48) the target of the lamps' character maps (lamp_map.hpp): a sphere round the player and the characters near them, which
// each mapped lamp's map is aimed at. The player (object 0) and every drawn character within Near metres of them; its radius reaches
// each of them plus a body's half height, at most Max.
// (plugin 1.189) The centre is the player's own middle (0.9 m up), no longer the middle of everyone near: in a crowd that middle moved
// with every step anyone took, each map was aimed afresh and the lamps near the sphere's edge went in and out of it (a lamp inside
// the sphere can't be mapped), so characters' shadows blinked (his report of Dec 2, the Limsa aetheryte). The radius is eased: out
// in about a fifth of a second, in over about two seconds, so one passer-by doesn't pump it.
public static unsafe class LampMapTarget
{
    public const float Near = 4f, Body = 1.0f, Max = 4f;
    private static float easedR;
    private static long easedTick;
    private static Vector3 easedAt;

    // false: no player (a loading screen): no target
    public static bool Find(out Vector4 sphere)
    {
        sphere = Vector4.Zero;
        var mgr = GameObjectManager.Instance();
        if (mgr == null) return false;
        var objects = mgr->Objects.IndexSorted;
        if (objects.Length == 0 || objects[0].Value == null) return false;
        var player = objects[0].Value->Position;
        if (!float.IsFinite(player.X) || !float.IsFinite(player.Y) || !float.IsFinite(player.Z)) return false;
        Span<Vector3> at = stackalloc Vector3[16];
        var n = 0;
        at[n++] = player;
        for (var i = 1; i < objects.Length && n < at.Length; i++)
        {
            var go = objects[i].Value;
            if (go == null) continue;
            var draw = go->DrawObject;
            if (draw == null) continue;
            if (((int)go->RenderFlags & (int)VisibilityFlags.Model) != 0) continue;
            if (draw->Object.GetObjectType() != SceneObjectType.CharacterBase) continue;
            Vector3 p = draw->Object.Position;
            if (!float.IsFinite(p.X) || !float.IsFinite(p.Y) || !float.IsFinite(p.Z)) continue;
            if (Vector3.Distance(p, player) > Near) continue;
            at[n++] = p;
        }
        var me = at[0];   // (the player's place as a System.Numerics vector)
        var c = me + new Vector3(0f, 0.9f, 0f);
        var r = Body;
        for (var i = 1; i < n; i++) r = MathF.Max(r, Vector3.Distance(at[i], me) + Body);
        r = MathF.Min(r, Max);
        // eased by the clock; afresh after a pause or a jump of the player's (a teleport, a new zone)
        var now = Environment.TickCount64;
        var dt = (now - easedTick) / 1000f;
        if (easedTick == 0 || !(dt >= 0f && dt < 1f) || !(easedR >= Body && easedR <= Max) || Vector3.Distance(me, easedAt) > 10f) easedR = r;
        else easedR += (r - easedR) * (1f - MathF.Exp(-dt / (r > easedR ? 0.2f : 2f)));
        easedTick = now; easedAt = me;
        sphere = new Vector4(c, Math.Clamp(easedR, Body, Max));
        return true;
    }
}
