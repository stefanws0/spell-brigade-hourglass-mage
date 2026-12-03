namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
using SpellBrigadeHourglassMage.Game;

/// <summary>
/// The Horatios in the current run (refreshed every frame) and Borrowed Time's stats on each of them. Borrowed Time
/// is the host spell (<see cref="SpellConfig.HostSpell"/>) in a Horatio's hands: Horatio starts with it, so the store
/// never sells it to him as a new spell, and "host spell + owner is a Horatio" identifies its hits on every peer.
/// </summary>
internal static class Horatios
{
    private static readonly Dictionary<ulong, GameplayPlayerIdentity> ByClient = new();
    private static readonly HashSet<IntPtr> Tuned = new();
    private static int _loggedTune;

    public static SpellType Host { get; private set; } = SpellType.Orb;

    /// <summary>False when Borrowed Time is off in the config (Horatio then keeps Eugenie's spell).</summary>
    public static bool Active { get; private set; }

    public static int Count => ByClient.Count;

    public static GameplayPlayerIdentity? LocalHoratio { get; private set; }

    /// <summary>0.9.23: this machine's last run was played as Horatio (kept after the run, for the end screen).</summary>
    public static bool LastRunHoratio { get; private set; }

    public static void Init()
    {
        Active = SpellConfig.Enabled.Value;
        var host = SpellConfig.HostSpell.Value;
        if (host != SpellType.Orb && host != SpellType.Rifle)
        {
            ModLog.Warn($"BorrowedTime.HostSpell {host} isn't a projectile spell; using Orb.");
            host = SpellType.Orb;
        }

        Host = host;
    }

    public static bool IsHoratio(ulong clientId) => ByClient.ContainsKey(clientId);

    public static GameplayPlayerIdentity? Get(ulong clientId) => ByClient.TryGetValue(clientId, out var i) ? i : null;

    /// <summary>
    /// 0.8.20: the local player when they play Horatio in any skin, Borrowed Time or not (the skin tour and the self-test
    /// auto-run look for it). <see cref="LocalHoratio"/> and <see cref="IsHoratio"/> only count the Horatios that hold
    /// Borrowed Time: the prestige skin starts with the Fist and is left out of everything Borrowed Time does.
    /// </summary>
    public static GameplayPlayerIdentity? LocalAny { get; private set; }

    public static void Tick()
    {
        ByClient.Clear();
        LocalHoratio = null;
        LocalAny = null;
        var mgr = GameplayPlayerManager.Instance;
        if (mgr == null || mgr.Identities == null) return;
        // 0.9.32 (perf): index loops (a foreach over the game's list makes a game-side enumerator every frame)
        var ids = mgr.Identities;
        bool localKnown = false;
        for (int i = 0, n = ids.Count; i < n; i++)
        {
            var identity = ids[i];
            if (identity == null) continue;
            if (identity.IsOwner) localKnown = true;
            if (!CharacterSetup.IsOurs(identity.Character)) continue;
            if (identity.IsOwner) LocalAny = identity;
            if (!Active || !Core.SkinUnlocks.HoldsBorrowedTime(SkinOf(identity))) continue;
            ByClient[identity.OwnerClientId] = identity;
            if (identity.IsOwner) LocalHoratio = identity;
            Tune(identity);
        }

        if (!Active) return;
        // the local player is known: remember whether it is Horatio (only a run as someone else clears it)
        if (localKnown) LastRunHoratio = LocalHoratio != null;
        if (ByClient.Count > 0) Warmup.Once(); // 0.9.32: the first bolt's hitch, paid while the mission loads in
    }

    private static int SkinOf(GameplayPlayerIdentity identity)
    {
        var skin = identity.SkinResource;
        return skin != null ? (int)skin.SkinId : Core.Ids.SkinId;
    }

    /// <summary>
    /// Sets the base values of the host spell's stats on this Horatio only (each player has their own SpellAttributes,
    /// built when the spell is equipped; every peer does the same). Upgrades stay modifiers on top, as for any spell.
    /// </summary>
    private static void Tune(GameplayPlayerIdentity identity)
    {
        var attr = Attributes(identity);
        if (attr == null || Tuned.Contains(attr.Pointer)) return;
        if (Tuned.Count > 256) Tuned.Clear();
        Tuned.Add(attr.Pointer);
        var s = SpellConfig.Settings();
        var log = new List<string>();
        foreach (var stat in attr.Stats)
        {
            if (stat == null) continue;
            float before = stat.baseValue, after = before;
            switch (stat.StatType)
            {
                case StatType.FireRate: after = BorrowedTimeMath.FireRateFor(s.Cooldown); break;
                case StatType.Damage: after = before * s.BoltDamageFactor; break;
                case StatType.Projectiles: after = s.Bolts; break;
                default: continue;
            }

            stat.baseValue = after;
            log.Add(FormattableString.Invariant($"{stat.StatType} {before:0.###} -> {after:0.###}"));
        }

        if (_loggedTune++ < 8)
            ModLog.Info($"Borrowed Time: tuned {Host} for client {identity.OwnerClientId}: {string.Join(", ", log)}.");
    }

    public static SpellAttributes? Attributes(GameplayPlayerIdentity? identity)
    {
        var stats = identity?.stats;
        var dict = stats?.attributeForSpells;
        if (dict == null || !dict.ContainsKey(Host)) return null;
        return dict[Host];
    }

    /// <summary>The spell's stat now (with upgrades) and its base value, for scaling the clock by Lifetime and Size.</summary>
    public static (float Now, float Base) Stat(GameplayPlayerIdentity? identity, StatType type)
    {
        var attr = Attributes(identity);
        if (attr == null) return (1f, 1f);
        var stat = attr.GetStat(type);
        if (stat == null) return (1f, 1f);
        float now = identity!.stats.GetSpellValue(Host, type);
        return (now, stat.baseValue);
    }
}
