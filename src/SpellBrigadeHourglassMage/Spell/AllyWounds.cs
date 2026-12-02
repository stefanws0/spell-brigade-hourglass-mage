namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using SpellBrigadeHourglassMage.Game;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// 0.9.31 (Stefan): friendly-fire cogs. With friendly fire on, a Borrowed Time bolt that hurts a teammate sticks a cog
/// in them exactly like in an enemy: it records (every teammate spell hit on them is a tick, a teammate's other than the
/// cog's owner at Wound.OtherPlayerTickWeight), deals its small hits by Wound.DotMode, grows with Borrowed Time hits and
/// pops at its time for the same amount an enemy's would. Only real friendly-fire damage plants one: with friendly fire
/// off (the game deals no damage to teammates), or with the bolt's "heals instead" red (it heals, deals none), nothing
/// is planted. Never on Horatio himself.
/// <para>
/// Player health is the owner's: each game watches only its own player (<see cref="AllyHitHook"/>) and reports a hit to
/// the host; the host runs the cogs (this class) and sends each small hit and pop back to that player's game, which
/// deals it through its own hitbox as one tagged hit of the cog's owner (the game's friendly-fire multiplier, armour,
/// dodge). Clients see the cogs through <see cref="CogSync"/> (the player's network id in place of an enemy's). The
/// cog's red upgrades (Chain, Explosion, Overkill, Haste) and the element tick procs stay enemy-only.
/// </para>
/// </summary>
internal static class AllyWounds
{
    internal sealed class Refs
    {
        public GameplayPlayer Player = null!;
        public ulong Client;
        public StuckCog? Cog;
        public ElementType Element;
        public ElementColors Look;
    }

    private static readonly WoundBook<Refs> Book = new();
    private static readonly Dictionary<(ulong Target, ulong Source), float> LastTick = new();
    private static int _logged;

    /// <summary>How high above a player's feet the cog floats (plus the cog gap).</summary>
    private const float Height = 2.2f;

    public static int Count => Book.Count;

    public static int Planted, Pops;

    // ------------------------------------------------------------------ host

    /// <summary>The host: <paramref name="target"/>'s game says a teammate's spell took <paramref name="lost"/> health off them.</summary>
    public static void OnHit(ulong target, ulong source, float lost, ElementType element, bool bolt, float now)
    {
        if (!WoundSystem.IsHost || !SpellConfig.AllyCog.Value || target == source || !(lost > 0f)) return;
        var player = FindPlayer(target);
        var hc = player != null ? player.HealthContainer : null;
        if (player == null || hc == null || hc.CurrentHealth <= 0f) return;
        var s = WoundSystem.Settings;
        long key = (long)target;
        bool had = Book.Has(key);
        if (bolt)
        {
            var (w, isNew) = Book.Stick(key, source, now, WoundSystem.DurationFor(source), s.WoundMaxDuration, hc.MaxHealth, () => new Refs
            {
                Player = player, Client = target, Element = element, Look = ElementColorsGame.For(element),
            });
            var at = Above(player);
            if (isNew)
            {
                Planted++;
                w.TickDamage = WoundSystem.TickDamageFor(source);
                w.Payload.Cog = StuckCog.Create(null, at, element, w.Payload.Look);
                BoltTrail.SparkBurst(at, element, 12, SpellConfig.StuckSizeMin.Value);
                BurstFx.Play(at, SpellConfig.StuckSizeMin.Value * 0.7f, false, w.Payload.Look, sparks: true);
                w.Payload.Cog?.Hit();
                CogSync.HostStickAt(CogSync.NetId(player), element, at);
                ModLog.Info(FormattableString.Invariant(
                    $"Borrowed Time: friendly fire: a cog of client {source} stuck in player {target} ({lost:0} health lost, {w.Duration:0.#} s, element {element})."));
            }
            else
            {
                int before = w.Size;
                w.Size = CogSize.Grow(w.Size, WoundSystem.MaxSize(w.Owner));
                if (w.Size > before)
                {
                    w.Payload.Cog?.Hit();
                    CogSync.HostTickAt(CogSync.NetId(player), w.Payload.Element, WoundSystem.FillOf(w), dot: false);
                }
            }

            SpellSound.Stick(at);
        }

        if (!had) return; // the hit that plants a cog isn't recorded by it (as on enemies)
        var wound = Book.Get(key);
        if (wound == null) return;
        if (LastTick.TryGetValue((target, source), out var last) && now - last < 0.1f) return;
        LastTick[(target, source)] = now;
        if (LastTick.Count > 256) LastTick.Clear();
        float weight = CoopRules.TickWeight(source, wound.Owner, SpellConfig.OtherPlayerTickWeight.Value);
        if (!Book.Record(key, lost, s.Mode, s.WoundRecord, s.MaxTicks, weight)) return;
        wound.Payload.Cog?.Hit();
        CogSync.HostTickAt(CogSync.NetId(player), wound.Payload.Element, WoundSystem.FillOf(wound), dot: false);
    }

    public static void Tick(float now)
    {
        if (!WoundSystem.IsHost || !SpellConfig.AllyCog.Value)
        {
            if (Book.Count > 0) Clear();
            return;
        }

        if (Book.Count == 0) return;
        var s = WoundSystem.Settings;

        // a teammate who is down or gone: the cog just goes (nothing to pay)
        List<long>? gone = null;
        foreach (var w in Book.All)
        {
            var p = w.Payload.Player;
            var hc = p != null && !p.WasCollected ? p.HealthContainer : null;
            if (hc == null || hc.CurrentHealth <= 0f || FindPlayer(w.Payload.Client) == null) (gone ??= new List<long>()).Add(w.Enemy);
        }

        if (gone != null)
            foreach (var k in gone)
            {
                var w = Book.Remove(k);
                if (w == null) continue;
                var at = w.Payload.Cog != null ? w.Payload.Cog.Position : Vector3.zero;
                w.Payload.Cog?.Pop();
                CogSync.HostPopAt(w.Payload.Player != null && !w.Payload.Player.WasCollected ? CogSync.NetId(w.Payload.Player) : ulong.MaxValue,
                    w.Payload.Element, at, 0.5f, false, false);
            }

        // Last Grain: inside a dial the timer waits (as on enemies)
        float dt = Time.deltaTime;
        foreach (var w in Book.All)
        {
            bool inside = LastGrainSystem.IsInAnyBubble(w.Payload.Player.transform.position);
            if (inside) w.Start += dt;
            w.Frozen = inside;
        }

        // the small hits while stuck
        if (s.DotMode != WoundDotMode.PopOnly)
            foreach (var w in Book.All)
                if (now >= w.NextDot)
                {
                    w.NextDot = now + Math.Max(0.05f, s.DotInterval);
                    if (now - w.Start < 0.05f) continue;
                    float dmg = WoundSystem.DotAmountOf(w, w.Payload.Element);
                    if (dmg <= 0f) continue;
                    // as on enemies: the small hits carry no element and crit more on a bigger cog
                    CogSync.SendAllyStrike(w.Payload.Client, w.Owner, dmg, ElementType.None, false, CogSize.CritBonus(w.Size, SpellConfig.CritPerSize.Value));
                    CogSync.HostTickAt(CogSync.NetId(w.Payload.Player), w.Payload.Element, WoundSystem.FillOf(w), dot: true);
                    if (w.Payload.Player != null) SpellSound.Hit(w.Payload.Player.transform.position);
                }

        foreach (var w in Book.TakeDue(now)) Pop(w);
    }

    private static void Pop(Wound<Refs> w)
    {
        var refs = w.Payload;
        float amount = WoundSystem.PopAmountOf(w, refs.Element, arcCog: false);
        var at = refs.Cog != null ? refs.Cog.Position : Above(refs.Player);
        float radius = refs.Cog?.Radius ?? 0.5f;
        refs.Cog?.Pop();
        bool streaks = BoltTrail.SparkBurst(at + Vector3.up * 0.4f, refs.Element, 14, radius);
        BurstFx.Play(at, 1f, amount > 0f, refs.Look, sparks: !streaks);
        SpellSound.Pop(at);
        CogSync.HostPopAt(CogSync.NetId(refs.Player), refs.Element, at, radius, amount > 0f, false);
        Pops++;
        if (amount > 0f) CogSync.SendAllyStrike(refs.Client, w.Owner, amount, refs.Element, true, CogSize.CritBonus(w.Size, SpellConfig.CritPerSize.Value));
        if (_logged++ < 8)
            ModLog.Info(FormattableString.Invariant(
                $"Borrowed Time: friendly fire: the cog in player {refs.Client} popped for {amount:0.#} ({w.Ticks} ticks / {w.Recorded:0} recorded)."));
    }

    /// <summary>Late in the frame (host): the cogs spin, grow and follow their teammates.</summary>
    public static void LateTick(float now)
    {
        if (Book.Count == 0) return;
        float dt = Time.deltaTime;
        foreach (var w in Book.All)
        {
            var p = w.Payload.Player;
            if (w.Payload.Cog == null || p == null || p.WasCollected) continue;
            w.Payload.Cog.Update(WoundSystem.FillOf(w), now, dt, Above(p));
        }
    }

    /// <summary>The cog sync's state: each teammate's cog (the player's network id in the enemy field).</summary>
    public static void Snapshot(List<CogEvent> into)
    {
        if (!WoundSystem.IsHost) return;
        foreach (var w in Book.All)
        {
            var p = w.Payload.Player;
            var cog = w.Payload.Cog;
            if (cog == null || p == null || p.WasCollected) continue;
            var at = cog.Position;
            var off = at - p.transform.position;
            into.Add(new CogEvent
            {
                Kind = CogEventKind.State, Enemy = CogSync.NetId(p), Element = (ushort)(int)w.Payload.Element, Fill = CogEvent.FillByte(WoundSystem.FillOf(w)),
                OffX = off.x, OffY = off.y, OffZ = off.z, X = at.x, Y = at.y, Z = at.z,
            });
        }
    }

    public static void Clear()
    {
        foreach (var w in Book.Clear()) w.Payload.Cog?.Vanish();
        LastTick.Clear();
    }

    // ------------------------------------------------------------------ the hit player's own game

    /// <summary>
    /// The cog's small hit or pop on THIS game's own player: one hit of the cog's owner, tagged as the cog's own (never
    /// counted again), through the player's hitbox, so the game's friendly-fire rules, armour and dodge apply.
    /// </summary>
    public static void ApplyStrike(ulong target, ulong owner, float damage, ElementType element, bool pop, float critBonus)
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || target != nm.LocalClientId || damage <= 0f) return;
        var p = FindPlayer(target);
        var hc = p != null ? p.HealthContainer : null;
        if (p == null || hc == null || hc.CurrentHealth <= 0f) return;
        var hb = p.GetComponentInChildren<Hitbox>();
        if (hb == null)
        {
            ModLog.WarnOnce("bt-ally-hitbox", "Borrowed Time: this player has no hitbox; ally cogs can't hit it.");
            return;
        }

        var stats = Horatios.Get(owner)?.Stats;
        var info = stats != null ? new PlayerSpellDamageInfo(owner, Horatios.Host, stats) : new PlayerSpellDamageInfo(owner, Horatios.Host);
        info.Damage = damage;
        info.Element = element;
        info.SpellId = WoundSystem.WoundTag;
        info.CriticalChance = CogSize.AddChance(info.CriticalChance, critBonus);
        float before = hc.CurrentHealth;
        hb.Hit(info);
        if (_logged++ < 8)
            ModLog.Info(FormattableString.Invariant(
                $"Borrowed Time: friendly fire: a cog of client {owner} {(pop ? "popped" : "ticked")} on this player: {damage:0.#} sent, {before - hc.CurrentHealth:0.#} lost."));
    }

    // ------------------------------------------------------------------ helpers

    private static GameplayPlayer? FindPlayer(ulong client)
    {
        var mgr = GameplayPlayerManager.Instance;
        if (mgr == null || mgr.AlivePlayers == null) return null;
        var alive = mgr.AlivePlayers;
        for (int i = 0, n = alive.Count; i < n; i++)
        {
            var p = alive[i];
            if (p != null && !p.WasCollected && p.OwnerClientId == client) return p;
        }

        return null;
    }

    private static Vector3 Above(GameplayPlayer p) => p.transform.position + Vector3.up * (Height + SpellConfig.CogGap.Value);
}

/// <summary>
/// 0.9.31: on each game, the owner end of its own player's damage (PlayerHealthContainer.RemoveHealthOnOwner): health
/// lost to a teammate's spell is reported to the host for the ally cogs (<see cref="AllyRules"/>). Prefix keeps the
/// health before, postfix measures what was actually lost (after the cheat-death save, armour, friendly-fire rules).
/// </summary>
internal static class AllyHitHook
{
    private const string Label = "PlayerHealthContainer.RemoveHealthOnOwner(float, DamageInfo) [ally cogs]";
    private static readonly Dictionary<ulong, float> LastRecord = new();
    private static int _logged;

    public static bool Installed { get; private set; }

    public static void Install(Harmony harmony)
    {
        try
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            var m = typeof(PlayerHealthContainer).GetMethod(nameof(PlayerHealthContainer.RemoveHealthOnOwner), flags, null,
                new[] { typeof(float), typeof(DamageInfo) }, null);
            if (m == null || !NativeCode.CanPatch(m, Label, out var why))
            {
                ModLog.Warn($"Borrowed Time: not patching {Label}; no friendly-fire cogs.");
                return;
            }

            harmony.Patch(m,
                prefix: new HarmonyMethod(AccessTools.Method(typeof(AllyHitHook), nameof(Prefix))),
                postfix: new HarmonyMethod(AccessTools.Method(typeof(AllyHitHook), nameof(Postfix))));
            Installed = true;
            ModLog.Info($"Borrowed Time: friendly-fire cog hook on {Label} ({why}).");
        }
        catch (Exception ex)
        {
            ModLog.Warn($"Borrowed Time: could not patch {Label} ({ex.Message}); no friendly-fire cogs.");
        }
    }

    private static void Prefix(PlayerHealthContainer __instance, out float __state)
    {
        __state = -1f;
        try
        {
            if (__instance != null && SpellConfig.AllyCog.Value && Horatios.Count > 0) __state = __instance.CurrentHealth;
        }
        catch
        {
            __state = -1f;
        }
    }

    // Harmony binds by name: RemoveHealthOnOwner(float amount, DamageInfo damageSource)
    private static void Postfix(PlayerHealthContainer __instance, DamageInfo damageSource, float __state)
    {
        if (__state < 0f || __instance == null || damageSource == null) return;
        try
        {
            float lost = __state - __instance.CurrentHealth;
            if (!(lost > 0f)) return;
            var info = damageSource.TryCast<PlayerDamageInfo>();
            if (info == null) return;
            var spell = damageSource.TryCast<PlayerSpellDamageInfo>();
            ulong source = info.OwnerClientId;
            ulong target = __instance.OwnerClientId;
            bool hostSpell = spell != null && spell.Spell == Horatios.Host;
            var kind = AllyRules.Classify(true, source, target, hostSpell, Horatios.IsHoratio(source), WoundSystem.IsWoundHit(spell), lost);
            if (_logged++ < 5)
                ModLog.Info(FormattableString.Invariant(
                    $"Borrowed Time: friendly fire on this player: {lost:0.#} from client {source} ({(spell != null ? spell.Spell.ToString() : "no spell")}) -> {kind}."));
            if (kind == AllyRules.HitKind.None) return;
            float now = Time.time;
            if (kind == AllyRules.HitKind.Record)
            {
                // a record without a bolt only matters when a cog is there; at most 10 a second per source
                if (LastRecord.TryGetValue(source, out var last) && now - last < 0.1f) return;
                LastRecord[source] = now;
            }

            CogSync.SendAllyHit(target, source, lost, info.Element, kind == AllyRules.HitKind.Bolt);
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-ally-hook", ex, Time.realtimeSinceStartup, 30f);
        }
    }
}
