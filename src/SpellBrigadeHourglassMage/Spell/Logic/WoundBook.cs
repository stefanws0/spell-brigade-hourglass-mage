namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;

/// <summary>One cog stuck in one enemy.</summary>
public sealed class Wound<T>
{
    public long Enemy;
    public ulong Owner;
    public float Start;
    public float Duration;
    public float Recorded;
    public float MaxHealth;

    /// <summary>HitTicks: hits counted so far, and the cog's own damage per tick (its hit damage when it stuck).</summary>
    public int Ticks;
    public float TickDamage;

    /// <summary>0.9.23: the cog's size step (1 .. max): every Borrowed Time hit on it grows it one step.</summary>
    public int Size = 1;

    /// <summary>HitTicks, 0.9.22 co-op: part ticks from teammates' hits (Wound.OtherPlayerTickWeight), whole ones move to Ticks.</summary>
    public float TickCredit;

    /// <summary>When its next damage-over-time hit is due.</summary>
    public float NextDot;

    /// <summary>Scales the record share (a Chain bounce records 0.75x of the one before it).</summary>
    public float Scale = 1f;

    /// <summary>The cast this cog came from (one visited set per cast) and how many Chain bounces deep it is.</summary>
    public long CastId;
    public int Depth;

    /// <summary>Inside a Last Grain dial: the timer is paused (Start slides along), it still records.</summary>
    public bool Frozen;

    public T Payload = default!;

    public float DueAt => Start + Duration;
}

/// <summary>
/// Every live wound, host side. Rules (Temporal Wound spec): ONE wound per enemy (whoever threw the first cog); a new
/// cog on a wounded enemy adds a second (up to the max) instead of sticking another; a wound records a share of ALL
/// damage its enemy takes; it is due when its time runs out, unless it is frozen.
/// </summary>
public sealed class WoundBook<T>
{
    private readonly Dictionary<long, Wound<T>> _wounds = new();

    public int Count => _wounds.Count;

    public IEnumerable<Wound<T>> All => _wounds.Values;

    public bool Has(long enemy) => _wounds.ContainsKey(enemy);

    public Wound<T>? Get(long enemy) => _wounds.TryGetValue(enemy, out var w) ? w : null;

    /// <summary>Sticks a new wound, or extends the one already there. Returns the wound and whether it is new.</summary>
    public (Wound<T> Wound, bool New) Stick(long enemy, ulong owner, float now, float duration, float maxDuration, float maxHealth, Func<T> payload)
    {
        if (_wounds.TryGetValue(enemy, out var w))
        {
            w.Duration = WoundMath.Extend(w.Duration, maxDuration);
            return (w, false);
        }

        w = new Wound<T>
        {
            Enemy = enemy, Owner = owner, Start = now, Duration = Math.Max(0.05f, duration), MaxHealth = maxHealth,
            Payload = payload(),
        };
        _wounds[enemy] = w;
        return (w, true);
    }

    /// <summary>Records <paramref name="share"/> of <paramref name="damage"/> on the enemy's wound (PercentOfDamage). False = no wound.</summary>
    public bool Record(long enemy, float damage, float share) => Record(enemy, damage, WoundMode.PercentOfDamage, share, 0);

    /// <summary>Records a hit on the enemy's wound by the mode's rule. False = no wound (or nothing to count).</summary>
    public bool Record(long enemy, float damage, WoundMode mode, float share, int maxTicks) => Record(enemy, damage, mode, share, maxTicks, 1f);

    /// <summary>
    /// As above, a hit worth <paramref name="weight"/> of a tick (0.9.22 co-op: a teammate's hit counts
    /// Wound.OtherPlayerTickWeight). HitTicks: part ticks add up, true only when a whole tick lands. PercentOfDamage:
    /// the recorded share is scaled by the weight.
    /// </summary>
    public bool Record(long enemy, float damage, WoundMode mode, float share, int maxTicks, float weight)
    {
        if (!_wounds.TryGetValue(enemy, out var w)) return false;
        if (damage <= 0f || float.IsNaN(damage) || float.IsInfinity(damage)) return false;
        if (float.IsNaN(weight) || weight <= 0f) return false;
        weight = Math.Min(1f, weight);
        if (mode == WoundMode.HitTicks)
        {
            int cap = Math.Max(1, maxTicks);
            if (w.Ticks >= cap) return weight >= 1f; // full: an owner's hit still counts as a hit (procs), part ticks don't
            w.TickCredit += weight;
            int whole = (int)Math.Floor(w.TickCredit + 1e-4f);
            if (whole <= 0) return false;
            w.TickCredit = Math.Max(0f, w.TickCredit - whole);
            w.Ticks = Math.Min(cap, w.Ticks + whole);
        }
        else w.Recorded = WoundMath.Record(w.Recorded, damage, share * w.Scale * weight);
        return true;
    }

    /// <summary>Removes and returns the wounds whose time is up (frozen ones wait), earliest first.</summary>
    public List<Wound<T>> TakeDue(float now)
    {
        var due = new List<Wound<T>>();
        foreach (var w in _wounds.Values)
            if (!w.Frozen && now >= w.DueAt)
                due.Add(w);
        due.Sort((a, b) => a.DueAt.CompareTo(b.DueAt));
        foreach (var w in due) _wounds.Remove(w.Enemy);
        return due;
    }

    public Wound<T>? Remove(long enemy)
    {
        if (!_wounds.TryGetValue(enemy, out var w)) return null;
        _wounds.Remove(enemy);
        return w;
    }

    public List<Wound<T>> Clear()
    {
        var all = new List<Wound<T>>(_wounds.Values);
        _wounds.Clear();
        return all;
    }
}

/// <summary>Borrowed Time's red upgrades for Temporal Wound (ids the game's SpellVariant enum doesn't use).</summary>
public static class WoundVariants
{
    public const int Overkill = 204;
    public const int Chain = 205;
    public const int Haste = 206;
    public const int ExtraCog = 207;

    public const float OverkillRange = 4f;
    public const float ChainRange = 6f;
    public const float HasteDuration = 3f;
    public const float HasteSoloDuration = 1.5f;
    public const float HasteCastSpeed = 1.25f;
    public const float HasteReach = 12f;
    public const float ExtraFan = 12f; // degrees

    public static readonly int[] Ours = { Overkill, Chain, Haste, ExtraCog };

    public static string Name(int v) => v switch
    {
        Overkill => "Overkill",
        Chain => "Chain",
        Haste => "Haste",
        ExtraCog => "Explosion",
        _ => "?",
    };

    public static string Description(int v) => v switch
    {
        Overkill => "When a wounded enemy dies early, its cog jumps to the nearest enemy within 4 m, keeping what it recorded; its timer starts again.",
        Chain => "When a wound pops, its cog splits on to the 2 nearest enemies without a cog (60% as much each), up to 2 times; when a wounded enemy dies early, its cog moves on to the nearest one, keeping its ticks.",
        Haste => "Each cast also throws a cog at a teammate: +25% cast speed for 3 s. Solo: each pop hastes you through your next cast.",
        ExtraCog => "A popping cog explodes, hitting the enemies around it; the bigger the cog, the wider the blast.",
        _ => "",
    };

    /// <summary>
    /// 0.9.29 (Stefan could pick Overkill again and again: the game doesn't hold our runtime cards to their RepeatAmount):
    /// a red is offered only while its picks are below its maximum.
    /// </summary>
    public static bool Offerable(int picks, int maxStacks) => picks < maxStacks;

    /// <summary>How often a red upgrade can be picked: +1 Split up to <paramref name="splitMax"/> (0.9.23), the rest once.</summary>
    public static int MaxStacks(int v, int splitMax = 3) => 1; // 0.9.23: Explosion (was +1 Split, +1 cog) is one pick too

    /// <summary>
    /// 0.9.23 (Stefan: "2 cogs springing out of the enemy hit"): how many smaller cogs spring out of a fresh direct
    /// hit (a bolt or the +1 cog). Split cogs, Chain bounces, Overkill jumps and arc cogs never split (loop guard).
    /// </summary>
    public static int SplitCount(bool directHit, bool isNew, int splitOnHit) => directHit && isNew ? System.Math.Max(0, splitOnHit) : 0;

    /// <summary>
    /// 0.9.23 (+1 Split): how many cogs spring out of a fresh cog of split generation <paramref name="gen"/> (0 = the
    /// direct hit, -1 = a Chain bounce, Overkill jump or arc cog: never). The base game has 1 generation (a hit splits
    /// into <paramref name="splitOnHit"/>); each +1 Split pick adds one, up to <paramref name="maxPicks"/>.
    /// </summary>
    public static int Splits(int gen, bool isNew, int splitOnHit, int picks, int maxPicks) =>
        isNew && gen >= 0 && gen < Generations(picks, maxPicks) ? System.Math.Max(0, splitOnHit) : 0;

    public static int Generations(int picks, int maxPicks) => 1 + System.Math.Max(0, System.Math.Min(picks, System.Math.Max(0, maxPicks)));

    /// <summary>The most cogs one hit can become: 1 + n + n^2 + ... over the generations (2 splits, 3 picks: 31).</summary>
    public static int CogsPerHit(int splitOnHit, int generations)
    {
        int total = 1, level = 1;
        for (int g = 0; g < generations; g++)
        {
            level *= System.Math.Max(0, splitOnHit);
            total += level;
        }

        return total;
    }

    /// <summary>What a cog of split generation <paramref name="gen"/> pays: <paramref name="perGen"/>^gen.</summary>
    public static float SplitScale(int gen, float perGen) => (float)System.Math.Pow(System.Math.Max(0f, perGen), System.Math.Max(0, gen));

    /// <summary>0.9.23: how many cogs one cast's Chain can make at most: 1 + f + f^2 + ... over <paramref name="maxBounces"/> levels.</summary>
    public static int ChainCogsPerCast(int fanOut, int maxBounces)
    {
        int total = 1, level = 1;
        for (int d = 0; d < Math.Max(0, maxBounces); d++)
        {
            level *= Math.Max(1, fanOut);
            total += level;
        }

        return total;
    }

    /// <summary>0.9.23: whether a cog bounces on from a pop <paramref name="depth"/> deep (and to how many enemies).</summary>
    public static int ChainTargets(bool hasChain, int depth, int maxBounces, int fanOut) =>
        hasChain && depth < maxBounces ? Math.Max(1, fanOut) : 0;

    /// <summary>0.9.23: a wounded enemy that dies early hands its cog on (Overkill, or Chain with ChainCarriesOnDeath).</summary>
    public static bool CarriesOnDeath(bool hasOverkill, bool hasChain, bool chainCarries) => hasOverkill || hasChain && chainCarries;

    /// <summary>
    /// 0.9.23 (option B, Wound.LightningArcCogs): a Lightning tick arc plants a small cog on an enemy it jumps to, if
    /// that has none; never from a cog that was itself planted by an arc (no spreading loop).
    /// </summary>
    public static bool ArcPlants(bool enabled, bool sourceIsArcCog, bool targetWounded) => enabled && !sourceIsArcCog && !targetWounded;

    /// <summary>The record scale of a cog <paramref name="depth"/> Chain bounces deep.</summary>
    public static float ChainScale(int depth, float falloff) => (float)Math.Pow(Math.Max(0f, falloff), Math.Max(0, depth));
}

/// <summary>0.9.29: the Borrowed Time debug key (Ctrl+key: wound the 6 nearest). It was Ctrl+B, which the Health Bars mod also uses.</summary>
public static class WoundHotkey
{
    public const string Default = "K";
    public const string Old = "B";

    /// <summary>The key to use for a configured value: empty or the old Ctrl+B clash become the default.</summary>
    public static string Migrate(string? configured)
    {
        var k = configured?.Trim() ?? "";
        return k.Length == 0 || string.Equals(k, Old, System.StringComparison.OrdinalIgnoreCase) ? Default : k;
    }
}
