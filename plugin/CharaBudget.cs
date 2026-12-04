using System.Numerics;

namespace Lightwarden;

// (plugin 1.52, add-on 1.52) the character budget's choice: which characters keep the extra draws of the four features that draw
// characters again (gear reflections, older gear's metal, real thickness, the lamps' character maps; the add-on's chara_budget.hpp).
// No Dalamud here (CharaBudgetPlugin.cs gathers the characters; tests/budget152 runs this class in a console program).
//
// The player first, always; then the nearest others, by distance from the player (in three dimensions), up to the budget. What counts
// as a character is the caller's choice (Cand.Counts): player characters, NPCs, retainers and enemies count; minions, pets, the
// chocobo companion and other objects don't (they keep a slot free for a person; a mount is part of its rider's draw). A character
// in last frame's list keeps its place against a newcomer until the newcomer is Hold metres nearer (no flicker when two stand at
// about the same distance). Ties: the nearer by plain distance, then the lower id. Each listed character's extra radius in the
// add-on's match: its speed x SlackTime (a moving character's bones and the plugin's position are a frame or so apart).
//
// (plugin 1.105, add-on 1.104) What doesn't count can now be listed all the same, as its owner's: a minion, a pet, the chocobo
// companion (Cand.Owner: the Id of the character it belongs to) takes an entry of its own with its owner's rank, so that the add-on
// knows its draws wherever it runs to. The player's own come right after the player, always; the others' after all the characters,
// in their owners' order, while entries are left (12 in all). Each entry has a rank (a character's place among the characters, the
// player 0), a size (metres its model reaches beyond a person's: a large creature, a rider's mount; the add-on's loose match) and a
// tag (1-255, its own for as long as it is listed: what the add-on remembers a draw's owner by).
public sealed class CharaBudget
{
    public const int Max = 12;
    public const float Hold = 1.0f;
    public const float SlackTime = 0.15f;
    public const float SlackMax = 25f;
    public const float Teleport = 30f;   // metres in one update: a teleport, not a speed

    public struct Cand
    {
        public ulong Id;          // stable while the character is there (the caller's: the object's address and entity id mixed)
        public Vector3 Pos;       // its model's root, the world
        public bool Player;       // the player (one at most)
        public bool Counts;       // counts as a character (see above)
        public ulong Owner;       // (1.105) of one that doesn't count: the Id of the character it belongs to (0: nobody's, never listed)
        public float Size;        // (1.105) metres its model reaches beyond a person's (0 for a person)
    }
    public struct Pick { public ulong Id; public Vector3 Pos; public float Slack; public bool Player; public int Rank; public float Size; public byte Tag; }
    public const int OwnMost = 3;   // the player's own minion, pet and chocobo listed at most

    public readonly Pick[] Picked = new Pick[Max];
    public int Count { get; private set; }
    public bool HasPlayer { get; private set; }
    public int Considered { get; private set; }   // characters that counted this time (the player included)
    public int Characters { get; private set; }   // (1.105) characters among the Count entries (the rest: their minions, pets, chocobos)

    private readonly Dictionary<ulong, Vector3> lastPos = new();
    private readonly HashSet<ulong> lastIn = new();
    private readonly List<(float score, float dist, ulong id, int at)> order = new();
    private readonly Dictionary<ulong, Vector3> nextPos = new();
    private readonly HashSet<ulong> seen = new();
    private readonly Dictionary<ulong, byte> tags = new(), nextTags = new();   // (1.105) the listed entries' tags
    private readonly bool[] tagUsed = new bool[256];
    private byte tagNext = 1;
    private readonly List<(float dist, ulong id, int at)> own = new();

    /// <summary>A new zone (or the budget turned off): nothing is remembered.</summary>
    public void Reset() { lastPos.Clear(); lastIn.Clear(); tags.Clear(); Count = 0; HasPlayer = false; Considered = 0; Characters = 0; }

    /// <summary>Chooses up to n characters (1..Max), the player first. dt: seconds since the last call (0 or less: no speeds).
    /// Returns how many were chosen (none without a player).</summary>
    public int Choose(IReadOnlyList<Cand> cands, int n, float dt)
    {
        n = Math.Clamp(n, 1, Max);
        Count = 0; HasPlayer = false; Considered = 0; Characters = 0;
        order.Clear(); nextPos.Clear();
        var player = -1;
        for (var i = 0; i < cands.Count; i++)
        {
            var c = cands[i];
            if (!Finite(c.Pos) || nextPos.ContainsKey(c.Id)) continue;
            nextPos[c.Id] = c.Pos;
            if (c.Player) { if (player < 0) player = i; continue; }
        }
        if (player < 0)
        {
            Swap();
            lastIn.Clear(); tags.Clear();
            return 0;
        }
        var p = cands[player].Pos;
        Considered = 1;
        seen.Clear(); seen.Add(cands[player].Id);
        for (var i = 0; i < cands.Count; i++)
        {
            var c = cands[i];
            if (i == player || !c.Counts || c.Player || !Finite(c.Pos) || !seen.Add(c.Id)) continue;
            Considered++;
            var d = Vector3.Distance(c.Pos, p);
            order.Add((d - (lastIn.Contains(c.Id) ? Hold : 0f), d, c.Id, i));
        }
        order.Sort((a, b) => a.score != b.score ? a.score.CompareTo(b.score) : a.dist != b.dist ? a.dist.CompareTo(b.dist) : a.id.CompareTo(b.id));
        Picked[Count++] = Make(cands[player], dt, 0);
        HasPlayer = true;
        // (1.105) the player's own minion, pet and chocobo, the nearest first
        Owned(cands, cands[player].Id, 0, dt, OwnMost);
        // the other characters (fewer than n when the player's own took their places)
        var rank = 1;
        var firstOther = Count;
        for (var k = 0; k < order.Count && rank < n && Count < Max; k++) Picked[Count++] = Make(cands[order[k].at], dt, rank++);
        Characters = rank;
        var lastOther = Count;
        lastIn.Clear();
        lastIn.Add(Picked[0].Id);
        for (var k = firstOther; k < lastOther; k++) lastIn.Add(Picked[k].Id);
        // (1.105) the others' minions, pets and chocobos, in their owners' order, while entries are left
        for (var k = firstOther; k < lastOther && Count < Max; k++) Owned(cands, Picked[k].Id, Picked[k].Rank, dt, Max);
        Tag();
        Swap();
        return Count;
    }

    // (1.105) the entries of what belongs to one listed character (it doesn't count, its Owner is that character), the nearest first
    private void Owned(IReadOnlyList<Cand> cands, ulong owner, int rank, float dt, int most)
    {
        own.Clear();
        Vector3 at = default;
        for (var k = 0; k < Count; k++) if (Picked[k].Id == owner) at = Picked[k].Pos;
        for (var i = 0; i < cands.Count; i++)
        {
            var c = cands[i];
            if (c.Counts || c.Player || c.Owner != owner || owner == 0 || !Finite(c.Pos)) continue;
            if (nextPos.TryGetValue(c.Id, out var first) && first != c.Pos) continue;   // (a duplicate id: the first one's)
            var dup = false;
            for (var k = 0; k < Count; k++) dup |= Picked[k].Id == c.Id;
            foreach (var o in own) dup |= o.id == c.Id;
            if (!dup) own.Add((Vector3.Distance(c.Pos, at), c.Id, i));
        }
        own.Sort((a, b) => a.dist != b.dist ? a.dist.CompareTo(b.dist) : a.id.CompareTo(b.id));
        for (var k = 0; k < own.Count && k < most && Count < Max; k++) Picked[Count++] = Make(cands[own[k].at], dt, rank);
    }

    // (1.105) each entry's tag: the one it had while it stays listed; a new entry's the next free one (round the 255, so that a tag just
    // let go isn't given to another at once)
    private void Tag()
    {
        nextTags.Clear();
        Array.Clear(tagUsed);
        for (var k = 0; k < Count; k++)
            if (tags.TryGetValue(Picked[k].Id, out var t) && !tagUsed[t]) { Picked[k].Tag = t; tagUsed[t] = true; nextTags[Picked[k].Id] = t; }
        for (var k = 0; k < Count; k++)
        {
            if (Picked[k].Tag != 0) continue;
            for (var tries = 0; tries < 255 && (tagNext == 0 || tagUsed[tagNext]); tries++) tagNext = (byte)(tagNext == 255 ? 1 : tagNext + 1);
            if (tagNext == 0) tagNext = 1;
            Picked[k].Tag = tagNext; tagUsed[tagNext] = true; nextTags[Picked[k].Id] = tagNext;
            tagNext = (byte)(tagNext == 255 ? 1 : tagNext + 1);
        }
        tags.Clear();
        foreach (var kv in nextTags) tags[kv.Key] = kv.Value;
    }

    private Pick Make(Cand c, float dt, int rank)
    {
        var slack = 0f;
        if (dt > 0f && lastPos.TryGetValue(c.Id, out var was))
        {
            var moved = Vector3.Distance(c.Pos, was);
            if (moved < Teleport) slack = Math.Clamp(moved / dt * SlackTime, 0f, SlackMax);
        }
        return new Pick { Id = c.Id, Pos = c.Pos, Slack = slack, Player = c.Player, Rank = rank, Size = float.IsFinite(c.Size) ? Math.Clamp(c.Size, 0f, 15f) : 0f };
    }

    private void Swap()
    {
        lastPos.Clear();
        foreach (var kv in nextPos) lastPos[kv.Key] = kv.Value;
    }

    private static bool Finite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z) && MathF.Abs(v.X) < 1e5f && MathF.Abs(v.Y) < 1e5f && MathF.Abs(v.Z) < 1e5f;
}
