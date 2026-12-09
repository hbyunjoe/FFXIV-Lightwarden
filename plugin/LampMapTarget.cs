using System;
using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.Game.Object;

namespace Lightwarden;

// (plugin 1.48) the target of the lamps' character maps (lamp_map.hpp): a sphere round the player, which each mapped lamp's map is
// aimed at.
// (plugin 1.189) The centre is the player's own middle (0.9 m up), no longer the middle of everyone near: in a crowd that middle moved
// with every step anyone took, each map was aimed afresh and the lamps near the sphere's edge went in and out of it (a lamp inside
// the sphere can't be mapped), so characters' shadows blinked (his report of Dec 2, the Limsa aetheryte).
// (1.207.3) The radius is steady: Max. Until 1.207.3 it reached the furthest drawn character within 4 m of the player plus a body's
// half height (1 m alone, 4 m once anyone came within 3 m), out in about a fifth of a second and in over about two. Every map's view,
// near side and cut follow the radius (lamp_map.hpp aim, through the group's radius), so as passers-by came and went a lantern 3.9 m
// away had its view about ten times wider or narrower and its cut 2.5 m further or nearer, while nothing switched a map on or off.
// Inside a map's view the map decides a lamp's character shadows and outside it the screen search does, which reaches only "Looked
// for within"; so a long shadow on the ground went from the map's to the search's stripes, or to nothing, and back (his audit of
// Dec 8, the Lower Decks aetheryte at night, standing still). Now the maps stand still while the player does. The cost: alone, the
// maps spread over 4 m round the player instead of 1 m, as they already did in any crowd (at 1024 about 1-2 cm a map texel at the
// player for the nearest lamps, a few mm before).
public static unsafe class LampMapTarget
{
    public const float Max = 4f;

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
        sphere = new Vector4(player.X, player.Y + 0.9f, player.Z, Max);
        return true;
    }
}
