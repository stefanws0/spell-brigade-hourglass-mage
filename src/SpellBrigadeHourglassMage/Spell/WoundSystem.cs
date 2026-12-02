namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
using SpellBrigadeHourglassMage.Game;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Temporal Wound (0.8.0), host side (enemy health is the host's): a Borrowed Time cog that hits an enemy STICKS in it
/// (<see cref="StuckCog"/>), records <see cref="BorrowedTimeSettings.WoundRecord"/> of ALL the damage that enemy takes
/// from any source for <see cref="BorrowedTimeSettings.WoundDuration"/> s, then pops: the recording as ONE hit of the
/// cast's element (through the game's own Hitbox.Hit with a PlayerSpellDamageInfo of that Horatio: crits, element,
/// popups, kill credit), a ring and sparks, the bell. One wound per enemy; another cog on it adds a second.
/// Dies early: the cog pops at once and the recording goes to the nearest enemy within TransferRadius (else it's lost);
/// with Overkill the cog jumps there instead and keeps recording. Inside Last Grain wounds don't run out; they pop when
/// the dial ends, rippling outwards. Lightning: every recorded hit sets off the vanilla Lightning ricochet from the
/// wounded enemy. Clients see the stuck cogs, pops and show flights through CogSync (0.9.22, visual only).
/// </summary>
internal static class WoundSystem
{
    internal sealed class Refs
    {
        public HealthContainer Health = null!;
        public Enemy? Enemy;
        public ElementColors Look = ElementLook.Gold;
        public ElementType Element;
        public StuckCog? Cog;
        public List<Renderer>? Body;
        public Vector3 LastPos;

        // 0.9.23: what the small hits and the pop go through (an Enemy's hitbox, or a statue's own)
        public Hitbox? Hitbox;

        // 0.9.23 option B: planted by a Lightning tick arc (it plants no more and never chains)
        public bool ArcCog;

        // 0.9.23: split generation (0 = the direct hit, 1 = sprang out of it, ...; -1 = Chain/Overkill/arc: never splits)
        public int SplitGen = -1;
        public float LastRicochet = -10f;

        // 0.9.3: what fed this wound in the last second (logged once a second when anything happened)
        public readonly Dictionary<string, int> TicksBy = new();

        // 0.9.6: the tick procs (TickProcs): their cooldowns and cap, the last tick's damage, what fired this second
        public readonly TickProcs.State Procs = new();
        public readonly Dictionary<string, int> ProcsBy = new();
        public float LastTick;
        public int Suppressed;
        public float LogAt;
    }

    /// <summary>
    /// 0.9.3: the SpellId every hit the wound itself makes carries (its small hits, the pop, the Lightning ricochet).
    /// The game passes the same info (or a shallow clone, which keeps the id) on to the element effects those hits set
    /// off, so their ricochet bounces carry it too: <see cref="DamageHook"/> never counts a tagged hit as a tick or as a
    /// cog hit, which breaks the loop where a wound's Lightning ricochet fed the other wounds, whose ricochets fed it.
    /// </summary>
    public static readonly Il2CppSystem.Guid WoundTag = Il2CppSystem.Guid.Parse("b0e7a11c-0b5e-4f1d-9c6e-7d1a2b3c4d5e");

    /// <summary>A hit made by the wound itself, tagged (<see cref="WoundTag"/>).</summary>
    private static PlayerSpellDamageInfo WoundInfo(ulong owner, IPlayerStats stats, float damage, ElementType element, bool rollCrit)
    {
        var info = new PlayerSpellDamageInfo(owner, Horatios.Host, stats) { Damage = damage, Element = element };
        info.SpellId = WoundTag;
        if (!rollCrit) info.CriticalChance = 0f; // the crit is already decided (or there is none): never rolled again
        return info;
    }

    public static PlayerSpellDamageInfo NewWoundInfo(ulong owner, IPlayerStats stats, float damage, ElementType element) =>
        WoundInfo(owner, stats, damage, element, rollCrit: false);

    /// <summary>Runs <paramref name="a"/> with <see cref="Paying"/> on (its hits never feed a wound).</summary>
    public static void WithPaying(Action a)
    {
        bool was = Paying;
        Paying = true;
        try
        {
            a();
        }
        finally
        {
            Paying = was;
        }
    }

    /// <summary>A tick's Earth crack: its later bursts there never feed a wound (like a pop's).</summary>
    public static void RememberWoundEarth(Vector3 at) => EarthPops.Add((at, Time.time));

    public static bool IsWoundHit(PlayerSpellDamageInfo? info) => info != null && info.SpellId == WoundTag;

    /// <summary>From the damage hook: a wound-originated proc landed on a wounded enemy and was not counted.</summary>
    public static void OnSuppressed(HealthContainer hc, string what)
    {
        var w = Book.Get(Key(hc));
        if (w == null) return;
        w.Payload.Suppressed++;
        SuppressedKinds.Add(what);
        LogFeed(w);
    }

    private static readonly HashSet<string> SuppressedKinds = new();
    private static int _loggedFeeds;

    private static void LogFeed(Wound<Refs> w)
    {
        float now = Time.time;
        if (now < w.Payload.LogAt) return;
        var p = w.Payload;
        if (p.TicksBy.Count == 0 && p.Suppressed == 0 && p.ProcsBy.Count == 0)
        {
            p.LogAt = now + 1f;
            return;
        }

        // One line per wounded enemy per second is about 600 lines in a ten-minute run: the first few always (so a
        // log shows the feed works), the rest only with VerboseLog.
        if (SpellConfig.VerboseLog.Value || _loggedFeeds++ < 10)
        {
            var parts = new List<string>();
            foreach (var kv in p.TicksBy) parts.Add($"{kv.Value} from {kv.Key}");
            var procs = new List<string>();
            foreach (var kv in p.ProcsBy) procs.Add($"{kv.Value} {kv.Key}");
            ModLog.Info($"Borrowed Time: wound on '{(p.Health != null ? p.Health.gameObject.name : "?")}' last second: +{Sum(p.TicksBy)} tick(s) " +
                        $"({(parts.Count > 0 ? string.Join(", ", parts) : "none")}), {p.Suppressed} wound proc(s) suppressed" +
                        $"{(SuppressedKinds.Count > 0 ? " (" + string.Join(", ", SuppressedKinds) + ")" : "")}; tick procs fired: {(procs.Count > 0 ? string.Join(", ", procs) : "none")}; now {w.Ticks} ticks.");
        }

        p.TicksBy.Clear();
        p.ProcsBy.Clear();
        p.Suppressed = 0;
        SuppressedKinds.Clear();
        p.LogAt = now + 1f;
    }

    private static int Sum(Dictionary<string, int> d)
    {
        int n = 0;
        foreach (var v in d.Values) n += v;
        return n;
    }

    private static readonly WoundBook<Refs> Book = new();

    /// <summary>Where and when a wound popped with Earth (the Elements mod's cracks burst there a moment later).</summary>
    public static readonly List<(Vector3 At, float Time)> EarthPops = new();

    /// <summary>A burst hit at <paramref name="p"/> now comes from a wound's Earth pop (within 4 m and 3 s of one).</summary>
    public static bool FromWoundEarth(Vector3 p)
    {
        float now = Time.time;
        EarthPops.RemoveAll(x => now - x.Time > 3f);
        foreach (var (at, _) in EarthPops)
        {
            var d = at - p;
            d.y = 0f;
            if (d.sqrMagnitude < 16f) return true;
        }

        return false;
    }
    private static BorrowedTimeSettings _s = new();
    private static int _loggedSticks, _loggedPops, _errors;
    private static bool _grainHooked;
    private static bool _loggedCrit;
    private static readonly HashSet<int> LoggedElements = new();
    private static long _casts;
    private static readonly Dictionary<ulong, long> CurrentCast = new();
    private static readonly HashSet<(long Cast, long Enemy)> Visited = new();

    /// <summary>A new cast of <paramref name="owner"/> (its bolts just left): a new visited set for its cogs.</summary>
    public static long NewCast(ulong owner)
    {
        long id = ++_casts;
        CurrentCast[owner] = id;
        if (Visited.Count > 8192) Visited.Clear();
        return id;
    }

    /// <summary>Has a cog of cast <paramref name="cast"/> already been in this enemy?</summary>
    public static bool WasVisited(long cast, HealthContainer hc) => Visited.Contains((cast, Key(hc)));

    public static long CastOf(ulong owner) => CurrentCast.TryGetValue(owner, out var c) ? c : NewCast(owner);

    /// <summary>True while the mod's own payout or ricochet is being dealt: that damage is never recorded again.</summary>
    public static bool Paying { get; private set; }

    public static bool IsHost { get; private set; }

    public static BorrowedTimeSettings Settings => _s;

    public static int Count => Book.Count;

    public static float LastPopAt = -10f;

    public static bool HasWound(HealthContainer hc) => Book.Has(Key(hc));

    public static long Key(HealthContainer hc) => hc.Pointer.ToInt64();

    public static void Tick(float now)
    {
        _s = SpellConfig.Settings();
        var nm = NetworkManager.Singleton;
        IsHost = Horatios.Active && nm != null && nm.IsServer && Horatios.Count > 0;
        if (!IsHost)
        {
            if (Book.Count > 0) ClearAll();
            return;
        }

        if (!_grainHooked)
        {
            _grainHooked = true;
            LastGrainSystem.LastGrainEnded += OnGrainEnded;
        }

        DotGuard.EndFrame();
        CogHitGuard.EndFrame();
        if (SpellConfig.DebugHotkey.Value && CtrlWoundKey()) DebugWoundNearest(now);

        // enemies that died before the pop: pop now (Overkill: the cog jumps on instead)
        List<long>? dead = null;
        foreach (var w in Book.All)
            if (!Alive(w.Payload.Health))
                (dead ??= new List<long>()).Add(w.Enemy);
            else if (w.Payload.Enemy != null)
                w.Payload.LastPos = w.Payload.Enemy.transform.position;
        if (dead != null)
            foreach (var e in dead)
            {
                var w = Book.Remove(e);
                if (w != null) Safe("early", () => DiedEarly(w, now));
            }

        // Last Grain: wounds inside a dial don't run out (they still record); they pop when it ends (OnGrainEnded)
        float dt = Time.deltaTime;
        foreach (var w in Book.All)
        {
            bool inside = LastGrainSystem.IsInAnyBubble(Pos(w.Payload));
            if (inside) w.Start += dt;
            w.Frozen = inside;
        }

        // the small hits while stuck (DotMode): through the game's own hit, never counted as ticks (Paying)
        if (_s.DotMode != WoundDotMode.PopOnly)
            foreach (var w in Book.All)
                if (now >= w.NextDot)
                {
                    w.NextDot = now + Math.Max(0.05f, _s.DotInterval);
                    if (now - w.Start < 0.05f) continue; // not on the frame it sticks
                    Safe("dot", () => Dot(w));
                }

        foreach (var w in Book.TakeDue(now)) Safe("pop", () => Pop(w, now));
    }

    /// <summary>Late in the frame: the stuck cogs spin, grow and follow their enemies (and Air's lift).</summary>
    public static void LateTick(float now)
    {
        if (!IsHost) return;
        float dt = Time.deltaTime;
        foreach (var w in Book.All)
        {
            var cog = w.Payload.Cog;
            if (cog == null) continue;
            // the self-test parks the cogs (they stop following their enemy) for the flicker frames
            cog.Update(VisualSelfTest.DebugFill ?? Math.Max(WoundMath.Fill(w, _s.Mode, _s.MaxTicks, _s.GrowAtFractionOfMaxHp), CogSize.Fill(w.Size, MaxSize(w.Owner))), now, dt,
                VisualSelfTest.ParkCogs ? null : Above(w.Payload, cog.HalfThickness));
        }
    }

    // ------------------------------------------------------------------ from the damage hook

    /// <summary>A Borrowed Time cog of <paramref name="owner"/> hit <paramref name="hc"/>: stick a wound (or extend it).</summary>
    public static void OnCogHit(HealthContainer hc, ulong owner, float now, ElementType element = ElementType.None, long cast = 0, int depth = 0, bool arcCog = false,
        bool directHit = false, int splitGen = -1, float scale = 1f)
    {
        if (directHit) splitGen = 0;
        if (!Alive(hc)) return;
        if (cast == 0) cast = CastOf(owner);
        Visited.Add((cast, Key(hc)));
        if (VisualSelfTest.DebugElement is { } forced) element = (ElementType)forced;
        var identity = Horatios.Get(owner);
        var (lifeNow, lifeBase) = Horatios.Stat(identity, StatType.LifeTime);
        float duration = BorrowedTimeMath.ScaleByStat(_s.WoundDuration, lifeNow, lifeBase);
        var enemy = FindEnemy(hc);
        var (w, isNew) = Book.Stick(Key(hc), owner, now, duration, _s.WoundMaxDuration, hc.MaxHealth, () => new Refs
        {
            Health = hc, Enemy = enemy, Hitbox = HitboxOf(hc, enemy), Element = element, Look = ElementColorsGame.For(element),
        });
        if (isNew)
        {
            // HitTicks: a tick is worth the cog's own hit (the host spell's damage now, with upgrades)
            w.TickDamage = identity?.stats != null ? identity.stats.GetSpellValue(Horatios.Host, StatType.Damage) : 0f;
            w.CastId = cast;
            w.Depth = depth;
            w.Scale = WoundVariants.ChainScale(depth, SpellConfig.ChainFalloff.Value);
            if (arcCog)
            {
                // option B: a small cog, no pop floor (depth past 0), never chains (depth at the max)
                w.Payload.ArcCog = true;
                w.Depth = Math.Max(1, SpellConfig.ChainMaxBounces.Value);
                w.Scale = SpellConfig.ArcCogScale.Value;
            }

            w.Payload.SplitGen = splitGen;
            if (splitGen > 0) w.Scale = WoundVariants.SplitScale(splitGen, SpellConfig.SplitScale.Value); // 0.5, 0.25, ...
            w.Scale *= scale; // 0.9.29: a Split red's child bolt plants a smaller cog (Wound.SplitBoltScale)
        }

        // 0.9.23 (Stefan: the cogs are the attack): a Borrowed Time hit on a cog grows it one size step
        if (!isNew)
        {
            int before = w.Size;
            w.Size = CogSize.Grow(w.Size, MaxSize(owner));
            if (w.Size > before)
            {
                w.Payload.Cog?.Hit();
                CogSync.HostTick(w.Payload.Enemy, w.Payload.Element, FillOf(w), dot: false); // 0.9.31: clients see it grow
            }
        }

        // 0.9.23: the thrown cog bounces on, enemy to enemy (each bounce a hit: a cog or a size step)
        // 0.9.29: a Split red's child bolt (scale < 1) doesn't throw the bounce: each child started a full bounce run, which
        // made Split worth x2.9 on its own
        if (directHit && scale >= 1f && SpellConfig.BounceCount.Value > 0) Safe("bounce", () => BounceOn(w, SpellConfig.BounceCount.Value, now));

        // 0.9.23 (Stefan): smaller cogs spring out of a fresh hit to the nearest enemies without a cog (off by default)
        int picks = WoundUpgrades.Stacks(owner, WoundVariants.ExtraCog);
        int splits = WoundVariants.Splits(isNew ? w.Payload.SplitGen : -1, isNew, SpellConfig.SplitOnHit.Value, picks, SpellConfig.SplitGenerationsMax.Value);
        if (splits > 0) Safe("split", () => SplitFrom(w, splits, now));

        var at = StickPoint(w.Payload);
        if (isNew)
        {
            w.Payload.LastPos = enemy != null ? enemy.transform.position : hc.transform.position;
            w.Payload.Cog = StuckCog.Create(null, at, w.Payload.Element, w.Payload.Look);
            // 0.9.20 (review: the stick had no impact): the vanilla Sawblade's hit sparks in the element's colour, at the
            // cog's size, and a punch on the cog (its +6 % pulse)
            BoltTrail.SparkBurst(at, w.Payload.Element, 12, SpellConfig.StuckSizeMin.Value); // round 3: at the cog's own radius the bits were 2 cm and didn't show
            // 0.9.21 (review: the stick burst barely read): plus the pop's own ring flash and sparks (BurstFx), small,
            // in the element's look
            BurstFx.Play(at, SpellConfig.StuckSizeMin.Value * 0.7f, false, w.Payload.Look, sparks: true);
            w.Payload.Cog?.Hit();
            CogSync.HostStick(w.Payload.Enemy, w.Payload.Element, at);
        }

        SpellSound.Stick(at);
        if (SpellConfig.VerboseLog.Value || _loggedSticks < 5 || isNew && LoggedElements.Add((int)element))
        {
            _loggedSticks++;
            ModLog.Info(FormattableString.Invariant(
                $"Borrowed Time: cog of client {owner} {(isNew ? "stuck in" : "extended on")} '{hc.gameObject.name}' ({w.Duration:0.#} s, element {element}, field {w.Payload.Look.Base}, swirl {w.Payload.Look.Swirl1})."));
        }
    }

    private static readonly Dictionary<(long Enemy, long Source), float> LastTick = new();

    /// <summary>
    /// From the damage hook: <paramref name="hc"/> lost <paramref name="lost"/> health from <paramref name="source"/>
    /// (not a damage-over-time tick). Each source adds at most one tick per 0.1 s.
    /// </summary>
    public static void OnDamage(HealthContainer hc, float lost, long source, string kind = "?", ulong? player = null)
    {
        var w = Book.Get(Key(hc));
        if (w == null) return;
        float t = Time.time;
        if (LastTick.TryGetValue((w.Enemy, source), out var last) && t - last < 0.1f) return;
        LastTick[(w.Enemy, source)] = t;
        if (LastTick.Count > 4096) LastTick.Clear();
        // 0.9.22 co-op: a teammate's hit adds Wound.OtherPlayerTickWeight of a tick (part ticks add up)
        float weight = CoopRules.TickWeight(player, w.Owner, SpellConfig.OtherPlayerTickWeight.Value);
        if (!Book.Record(w.Enemy, lost, _s.Mode, _s.WoundRecord, _s.MaxTicks, weight)) return;
        w.Payload.Cog?.Hit();
        CogSync.HostTick(w.Payload.Enemy, w.Payload.Element, FillOf(w), dot: false);
        w.Payload.TicksBy[kind] = (w.Payload.TicksBy.TryGetValue(kind, out var had) ? had : 0) + 1;
        LogFeed(w);
        if (SpellConfig.VerboseLog.Value)
            ModLog.Info(FormattableString.Invariant($"Borrowed Time: recorded {lost * _s.WoundRecord:0.#} of {lost:0.#} on '{hc.gameObject.name}' ({w.Recorded:0.#})."));
        // Lightning: every tick sets off the vanilla Lightning ricochet from this enemy (at most 4 a second)
        if (HasLightning(w.Payload.Element) && Time.time - w.Payload.LastRicochet > 0.25f)
        {
            w.Payload.LastRicochet = Time.time;
            Safe("ricochet", () => Ricochet(w, lost));
            VisualSelfTest.LastRicochetAt = Time.time;
        }
    }

    /// <summary>Dark (toggle): damage a corrupted, wounded enemy deals to other enemies is recorded into its own wound.</summary>
    public static void OnEnemyDealtDamage(ulong attackerObjectId, float lost)
    {
        if (!SpellConfig.DarkRecordsCorruptedDamage.Value || Book.Count == 0) return;
        foreach (var w in Book.All)
        {
            var e = w.Payload.Enemy;
            if (e == null || e.NetworkObjectId != attackerObjectId) continue;
            Book.Record(w.Enemy, lost, _s.Mode, _s.WoundRecord, _s.MaxTicks);
            w.Payload.Cog?.Hit();
            return;
        }
    }

    // ------------------------------------------------------------------ pop

    private static int _loggedDots;

    /// <summary>0.9.31: a cog's small hit now (also the ally cogs'): the DotMode's share of its tick damage, by size, run and element.</summary>
    public static float DotAmountOf<T>(Wound<T> w, ElementType element) =>
        WoundMath.DotDamage(_s.DotMode, w.TickDamage * w.Scale, _s.DotFraction, w.Ticks)
        * CogSize.TickMultiplier(w.Size, SpellConfig.TickDamagePerSize.Value) // 0.9.23: bigger cogs tick harder
        * LateScale() // and everything grows late in the run
        * ElementFactor(element); // per-element balance

    /// <summary>0.9.31: a cog's pop now (also the ally cogs'): its recording with the floor, by run and element.</summary>
    public static float PopAmountOf<T>(Wound<T> w, ElementType element, bool arcCog)
    {
        int floor = WoundMath.FloorAt(Math.Min(_s.MaxTicks, SpellConfig.PopMinTicks.Value), PartyLevel(),
            SpellConfig.PopFloorFullUntilLevel.Value, SpellConfig.PopFloorGoneAtLevel.Value);
        // 0.9.29: a Chain bounce's cog (not a Lightning arc's) keeps ChainPopFloor of the first pop's floor
        int bounceFloor = arcCog ? 0 : (int)Math.Round(floor * Math.Max(0f, SpellConfig.ChainPopFloor.Value), MidpointRounding.AwayFromZero);
        return WoundMath.PopAmount(w, _s.Mode, floor, bounceFloor) * WoundMath.PopShare(_s.DotMode) * SpellConfig.PopFactor.Value * LateScale() * ElementFactor(element);
    }

    /// <summary>0.9.31: how full a cog looks (ticks or recording, or its size), 0..1.</summary>
    public static float FillOf<T>(Wound<T> w) =>
        VisualSelfTest.DebugFill ?? Math.Max(WoundMath.Fill(w, _s.Mode, _s.MaxTicks, _s.GrowAtFractionOfMaxHp), CogSize.Fill(w.Size, MaxSize(w.Owner)));

    /// <summary>0.9.31: how long a fresh cog of <paramref name="owner"/> lasts (Wound.Duration by his LifeTime stat).</summary>
    public static float DurationFor(ulong owner)
    {
        var (lifeNow, lifeBase) = Horatios.Stat(Horatios.Get(owner), StatType.LifeTime);
        return BorrowedTimeMath.ScaleByStat(_s.WoundDuration, lifeNow, lifeBase);
    }

    /// <summary>0.9.31: a tick's worth for a fresh cog of <paramref name="owner"/> (the host spell's damage now).</summary>
    public static float TickDamageFor(ulong owner)
    {
        var identity = Horatios.Get(owner);
        return identity?.stats != null ? identity.stats.GetSpellValue(Horatios.Host, StatType.Damage) : 0f;
    }

    private static void Dot(Wound<Refs> w)
    {
        float dmg = DotAmountOf(w, w.Payload.Element);
        var hc = w.Payload.Health;
        var hb = w.Payload.Hitbox ?? HitboxOf(hc, w.Payload.Enemy);
        var id = Horatios.Get(w.Owner);
        if (dmg <= 0f || id?.Stats == null || !Alive(hc)) return;
        Paying = true;
        try
        {
            // 0.9.3 (balance): the small hits set off no element effect (Element None) and never roll a crit
            // 0.9.23: a bigger cog's small hits crit more (the player's crit chance + CritPerSize per step)
            var dotInfo = WoundInfo(w.Owner, id.Stats, dmg, ElementType.None, rollCrit: true);
            dotInfo.CriticalChance = CogSize.AddChance(dotInfo.CriticalChance, CogSize.CritBonus(w.Size, SpellConfig.CritPerSize.Value));
            Strike(hb, hc, dotInfo);
            w.Payload.LastTick = dmg;
            CogSync.HostTick(w.Payload.Enemy, w.Payload.Element, FillOf(w), dot: true);
            if (hc != null) SpellSound.Hit(hc.transform.position);
            // 0.9.6: and the tick's mini element effect, growing with the fill (TickProcs)
            if (SpellConfig.TickProcs.Value && Alive(hc)) TickProcs.Run(w, dmg, w.Owner, id.Stats, _s.MaxTicks, Time.time);
        }
        finally
        {
            Paying = false;
        }

        LogFeed(w);
        if (_loggedDots++ < 4)
            ModLog.Info(FormattableString.Invariant($"Borrowed Time: wound dot ({_s.DotMode}): {dmg:0.#} on '{hc.gameObject.name}' ({w.Ticks} ticks)."));
    }

    private static void Pop(Wound<Refs> w, float now)
    {
        var refs = w.Payload;
        var at = Pos(refs);
        Payout(w, refs.Health, refs.Enemy, at);
        refs.Cog?.Pop();
        Effects(w, at);
        WoundUpgrades.OnPop(w.Owner);
        int fan = WoundVariants.ChainTargets(WoundUpgrades.Has(w.Owner, WoundVariants.Chain), w.Depth, SpellConfig.ChainMaxBounces.Value, SpellConfig.ChainFanOut.Value);
        if (fan > 0) ChainOn(w, at, now, fan);
    }

    private static void DiedEarly(Wound<Refs> w, float now)
    {
        var refs = w.Payload;
        var from = refs.LastPos;
        // Overkill: the cog jumps to the nearest enemy within 4 m, keeps what it recorded, its timer starts again
        if (WoundVariants.CarriesOnDeath(WoundUpgrades.Has(w.Owner, WoundVariants.Overkill), WoundUpgrades.Has(w.Owner, WoundVariants.Chain), SpellConfig.ChainCarriesOnDeath.Value))
        {
            var (h, e) = Nearest(from, WoundVariants.OverkillRange, except: w.Enemy, skipWounded: true, cast: w.CastId);
            if (h != null)
            {
                var (nw, _) = Book.Stick(Key(h), w.Owner, now, w.Duration, _s.WoundMaxDuration, h.MaxHealth, () => new Refs
                {
                    Health = h, Enemy = e, Hitbox = HitboxOf(h, e), Element = refs.Element, Look = refs.Look, Cog = refs.Cog, ArcCog = refs.ArcCog,
                    LastPos = e != null ? e.transform.position : h.transform.position,
                });
                nw.Recorded += w.Recorded;
                nw.Ticks = Math.Min(_s.MaxTicks, nw.Ticks + w.Ticks);
                nw.TickDamage = Math.Max(nw.TickDamage, w.TickDamage);
                nw.Start = now;
                nw.CastId = w.CastId; // the same cast (and visited set); an Overkill jump isn't a bounce
                nw.Depth = w.Depth;
                nw.Scale = w.Scale;
                Visited.Add((w.CastId, Key(h)));
                refs.Cog?.Reparent(null, StickPoint(nw.Payload));
                WoundUpgrades.ExtraCogs.FlyVisual(from + Vector3.up * 0.8f, h); // the jump, for show
                CogSync.HostFlight(from + Vector3.up * 0.8f, h, 1);
                VisualSelfTest.LastOverkillAt = Time.time;
                ModLog.Info(FormattableString.Invariant($"Borrowed Time: Overkill: the cog jumped to '{h.gameObject.name}' carrying {WoundMath.Payout(w, _s.Mode):0}."));
                return;
            }
        }

        // no Overkill (or nobody near): pop at once, the recording to the nearest enemy within TransferRadius
        refs.Cog?.Pop();
        Effects(w, from);
        var (t, te) = Nearest(from, _s.TransferRadius, except: w.Enemy, skipWounded: false, cast: 0);
        if (t != null) Payout(w, t, te, from);
        else if (WoundMath.Payout(w, _s.Mode) > 0f && _loggedPops < 8)
        {
            _loggedPops++;
            ModLog.Info(FormattableString.Invariant($"Borrowed Time: a wounded enemy died with {WoundMath.Payout(w, _s.Mode):0} to pay and nobody within {_s.TransferRadius:0.#} m: lost."));
        }
    }

    /// <summary>The recording as one hit of the cast's element on <paramref name="target"/>.</summary>
    private static void Payout(Wound<Refs> w, HealthContainer target, Enemy? targetEnemy, Vector3 at)
    {
        float amount = PopAmountOf(w, w.Payload.Element, w.Payload.ArcCog);
        if (amount <= 0f || !Alive(target)) return;
        _pops++;
        _popTicks += w.Ticks;
        _popPaid += amount;
        var identity = Horatios.Get(w.Owner);
        var playerStats = identity?.Stats;
        var hb = HitboxOf(target, targetEnemy ?? FindEnemy(target));
        if (playerStats == null) return;
        Paying = true;
        try
        {
            var info = WoundInfo(w.Owner, playerStats, amount, w.Payload.Element, rollCrit: true);
            // 0.9.23: the pop rolls its crit (the player's chance + CritPerSize per size step): the game's crit number and bonus
            info.CriticalChance = CogSize.AddChance(info.CriticalChance, CogSize.CritBonus(w.Size, SpellConfig.CritPerSize.Value));
            if (SpellConfig.PopRollsCrit)
            {
                // the game's Hit rolls it
            }
            else if (SpellConfig.PayoutAsCrit.Value)
            {
                // a certain crit, its damage bonus cancelled: the game's crit number, the same amount
                // the game's values are percentages (0.8.1 log: CriticalChance 26, CriticalDamage 182): a 100 % chance,
                // and the amount divided by the crit multiplier so the total stays the same
                float critMult = info.CriticalDamage > 10f ? info.CriticalDamage / 100f : info.CriticalDamage;
                if (!_loggedCrit)
                {
                    _loggedCrit = true;
                    ModLog.Info(FormattableString.Invariant($"Borrowed Time: payout crit: the cast's CriticalChance {info.CriticalChance:0.###}, CriticalDamage {critMult:0.###}."));
                }

                info.CriticalChance = info.CriticalChance > 1.5f || info.CriticalDamage > 10f ? 100f : 1f;
                if (critMult > 1.0001f) info.Damage = amount / critMult;
            }
            else info.CriticalChance = 0f; // a plain number: no second roll on top of the recorded hits

            Strike(hb, target, info);
        }
        finally
        {
            Paying = false;
        }

        // 0.9.23 (Stefan): the explosion is the red upgrade (Explosion, 207): no area hit without it
        if (SpellConfig.PopBurstFactor.Value > 0f && WoundUpgrades.Has(w.Owner, WoundVariants.ExtraCog))
            Safe("pop burst", () => PopBurst(w, target, at, amount * SpellConfig.PopBurstFactor.Value, playerStats));

        LastPopAt = Time.time;
        if (ModPairs.HasEarth((int)w.Payload.Element)) EarthPops.Add((at, Time.time)); // 0.9.23: Earth pairs too
        if (SpellConfig.VerboseLog.Value || _loggedPops < 8)
        {
            _loggedPops++;
            ModLog.Info(FormattableString.Invariant(
                $"Borrowed Time: wound of client {w.Owner} popped: {amount:0.#} ({_s.Mode}: {w.Ticks} ticks / {w.Recorded:0} recorded) as one {w.Payload.Element} hit on '{target.gameObject.name}'."));
        }
    }

    private static int _loggedBursts;
    public static int BurstHits, BurstTicks;

    /// <summary>
    /// 0.9.22: the pop's area burst (like the Orb's impact): every other live enemy within Wound.PopBurstRadius takes
    /// <paramref name="damage"/> as one tagged hit of the cast's element (Paying: the damage hook neither sticks a cog nor
    /// counts a tick from it, and no proc chains), and a wounded one gains 1 tick directly. Pops only come from timers,
    /// so a burst never sets off another pop.
    /// </summary>
    private static void PopBurst(Wound<Refs> w, HealthContainer target, Vector3 at, float damage, IPlayerStats stats)
    {
        if (damage <= 0f) return;
        float r = CogSize.Radius(w.Size, SpellConfig.PopBurstRadius.Value, SpellConfig.RadiusPerSize.Value); // 0.9.23: bigger cog, wider pop
        var hits = new List<(Hitbox? Hb, HealthContainer H)>();
        foreach (var (h, e, _) in Around(at, r))
        {
            if (h.Pointer == target.Pointer || !Alive(h)) continue;
            if (e != null && !e.gameObject.activeInHierarchy) continue;
            hits.Add((HitboxOf(h, e), h)); // 0.9.23: statues and structures too
        }

        if (hits.Count == 0) return;
        Paying = true;
        try
        {
            foreach (var (hb, h) in hits)
            {
                // 0.9.23: a neighbour with a cog banks the blast into it (a size step, the blast's worth in ticks)
                var nw = SpellConfig.ExplosionBanks.Value ? Book.Get(Key(h)) : null;
                if (nw != null)
                {
                    nw.Size = CogSize.Grow(nw.Size, MaxSize(nw.Owner));
                    nw.Ticks = Math.Min(_s.MaxTicks, nw.Ticks + CogSize.BankedTicks(damage, nw.TickDamage * nw.Scale, _s.MaxTicks));
                    nw.Payload.Cog?.Hit();
                    BurstHits++;
                    BurstTicks++;
                    continue;
                }

                var info = WoundInfo(w.Owner, stats, damage, w.Payload.Element, rollCrit: false);
                Strike(hb, h, info);
                BurstHits++;
                if (Book.Record(Key(h), damage, _s.Mode, _s.WoundRecord, _s.MaxTicks))
                {
                    BurstTicks++;
                    Book.Get(Key(h))?.Payload.Cog?.Hit();
                }
            }
        }
        finally
        {
            Paying = false;
        }

        if (_loggedBursts++ < 4)
            ModLog.Info(FormattableString.Invariant($"Borrowed Time: pop burst: {damage:0} to {hits.Count} enemy(ies) within {r:0.#} m ({w.Payload.Element})."));
    }

    /// <summary>0.9.28 (Stefan: the whole screen jittered with Split x3 + Explosion): one pop shake per 0.6 s at most.</summary>
    public static readonly ShakeGate PopShakes = new(0.6f);

    private static void Effects(Wound<Refs> w, Vector3 at)
    {
        float r = w.Payload.Cog != null ? w.Payload.Cog.Radius : SpellConfig.StuckSizeMax.Value / 2f;
        bool streaks = BoltTrail.SparkBurst(at + Vector3.up * 0.4f, w.Payload.Element, 14, r);
        BurstFx.Play(at, 1f, WoundMath.Payout(w, _s.Mode) > 0f, w.Payload.Look, sparks: !streaks);
        SpellSound.Pop(at);
        CogSync.HostPop(w.Payload.Enemy, w.Payload.Element, at, r, WoundMath.Payout(w, _s.Mode) > 0f, SpellConfig.PopShake.Value && w.Ticks >= 7);
        if (SpellConfig.PopShake.Value && w.Ticks >= 7 && PopShakes.TryShake(Time.unscaledTime))
        {
            try
            {
                var cs = Singleton<CameraShaker>.Instance;
                if (cs != null) cs.StartScreenShake(0.15f, 25f, 0.12f, at);
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("bt-popshake", $"Borrowed Time: screen shake unavailable ({ex.Message}).");
            }
        }
    }

    /// <summary>
    /// Chain: the popped cog bounces on to the nearest enemy no cog of this cast has been in yet, and records there at
    /// Falloff x the last one's share. No target: the chain ends. Up to Chain.MaxBounces bounces.
    /// </summary>
    private static int _loggedChain;

    /// <summary>
    /// Chain: the popped cog bounces on to the <paramref name="fan"/> nearest enemies (0.9.23: 2, was 1) that have no
    /// cog and that no cog of this cast has been in, each recording at Falloff x the last one's share.
    /// </summary>
    private static void ChainOn(Wound<Refs> w, Vector3 at, float now, int fan)
    {
        int made = 0;
        for (int i = 0; i < fan; i++)
        {
            var (h, _) = ChainTarget(at, w.Enemy, w.CastId);
            if (h == null) break;
            WoundUpgrades.ExtraCogs.FlyVisual(at + Vector3.up * 0.8f, h); // the bounce, for show
            CogSync.HostFlight(at + Vector3.up * 0.8f, h, 0);
            ArrivalStrike(w, h, w.Depth + 1); // 0.9.29
            if (!Alive(h))
            {
                Visited.Add((w.CastId, Key(h)));
                made++;
                continue;
            }

            OnCogHit(h, w.Owner, now, w.Payload.Element, w.CastId, w.Depth + 1); // marks it visited and wounded
            var nw = Book.Get(Key(h));
            if (nw != null && nw.Depth > 0 && SpellConfig.ChainFuse.Value > 0f) nw.Duration = Math.Min(nw.Duration, SpellConfig.ChainFuse.Value); // 0.9.29: short fuse
            if (nw != null && nw.Depth == w.Depth + 1) nw.Scale *= OwnScale(w); // 0.9.29: a small (split) cog bounces on small
            made++;
            VisualSelfTest.LastBounceAt = Time.time;
            VisualSelfTest.LastBounceDepth = w.Depth + 1;
            if (_loggedChain++ < 40)
                ModLog.Info(FormattableString.Invariant(
                    $"Borrowed Time: Chain: cast {w.CastId} bounce depth {w.Depth + 1} -> '{h.gameObject.name}', records x{WoundVariants.ChainScale(w.Depth + 1, SpellConfig.ChainFalloff.Value):0.###} (popped {WoundMath.Payout(w, _s.Mode):0.#})."));
        }

        if (made == 0 && _loggedChain++ < 40) ModLog.Info($"Borrowed Time: Chain: cast {w.CastId} ends at depth {w.Depth} (no enemy left to bounce to).");
    }

    /// <summary>0.9.29 Split homing: enemies within <paramref name="range"/> of <paramref name="at"/> without a cog, minus <paramref name="taken"/>.</summary>
    public static List<(float X, float Z, long Key)> FreeTargets(Vector3 at, float range, HashSet<long> taken)
    {
        var list = new List<(float, float, long)>();
        foreach (var (h, e, _) in Around(at, range))
        {
            long k = Key(h);
            if (e == null || Book.Has(k) || taken.Contains(k)) continue;
            var p = e.transform.position;
            list.Add((p.x, p.z, k));
        }

        return list;
    }

    public static int ChainStrikes;

    /// <summary>
    /// 0.9.29: a cog's own size share apart from its Chain falloff (a Split child's SplitBoltScale): its bounces carry it
    /// on, so a split bolt's small cog no longer starts full-size bounce cogs (Split + Chain measured x2.8 together).
    /// </summary>
    private static float OwnScale(Wound<Refs> w)
    {
        float chain = WoundVariants.ChainScale(w.Depth, SpellConfig.ChainFalloff.Value);
        return chain > 0f ? Math.Clamp(w.Scale / chain, 0f, 1f) : 1f;
    }

    /// <summary>0.9.29: a Chain bounce's target (<see cref="WoundTarget.ChainScore"/>): no cog, not yet in this cast.</summary>
    private static (HealthContainer? h, Enemy? e) ChainTarget(Vector3 at, long except, long cast)
    {
        if (!SpellConfig.ChainSeekHealthy.Value) return Nearest(at, WoundVariants.ChainRange, except, skipWounded: true, cast: cast);
        HealthContainer? best = null;
        Enemy? bestE = null;
        float bestS = float.MaxValue;
        foreach (var (h, e, d) in Around(at, WoundVariants.ChainRange))
        {
            long k = Key(h);
            if (k == except || Book.Has(k) || Visited.Contains((cast, k))) continue;
            float s = WoundTarget.ChainScore(true, d, e != null, h.CurrentHealth, h.MaxHealth, 0.15f);
            if (s >= bestS) continue;
            bestS = s;
            best = h;
            bestE = e;
        }

        return (best, bestE);
    }

    /// <summary>0.9.29: a Chain bounce's hit on arrival (Chain.ArrivalStrike x the bolt's damage x its Falloff scale).</summary>
    private static void ArrivalStrike(Wound<Refs> w, HealthContainer h, int depth)
    {
        float k = SpellConfig.ChainArrivalStrike.Value;
        var id = Horatios.Get(w.Owner);
        if (k <= 0f || id?.Stats == null || !Alive(h)) return;
        float dmg = id.stats.GetSpellValue(Horatios.Host, StatType.Damage) * k * WoundVariants.ChainScale(depth, SpellConfig.ChainFalloff.Value) * OwnScale(w)
                    * LateScale() * ElementFactor(w.Payload.Element);
        if (dmg <= 0f) return;
        Paying = true;
        try
        {
            Strike(HitboxOf(h, FindEnemy(h)), h, WoundInfo(w.Owner, id.Stats, dmg, w.Payload.Element, rollCrit: true));
            ChainStrikes++;
        }
        finally
        {
            Paying = false;
        }
    }

    /// <summary>0.9.23: the biggest size <paramref name="owner"/>'s cogs may grow to (SizeMax, +2 per "+2 Max Size" pick).</summary>
    public static int MaxSize(ulong owner) =>
        CogSize.Max(SpellConfig.SizeMax.Value, 0, 0, 0); // 0.9.23 (Stefan): sizes 1-5; the red is Explosion, not a bigger max

    private static string? _elText;
    private static Dictionary<int, float> _elMap = new();

    /// <summary>0.9.23: the per-element balance factor (Wound.ElementDamageScale).</summary>
    public static float ElementFactor(ElementType e)
    {
        if (SpellConfig.ElementDamageScale.Value != _elText)
        {
            _elText = SpellConfig.ElementDamageScale.Value;
            _elMap = ElementScale.Parse(_elText);
        }

        return ElementScale.For(_elMap, (int)e);
    }

    private static int _lateLevel = -1;
    private static float _lateScale = 1f, _lateAt = -10f;

    /// <summary>0.9.23: the late-run damage scale at the current party level (looked up once a second).</summary>
    public static float LateScale()
    {
        float t = Time.unscaledTime;
        if (t - _lateAt < 1f) return _lateScale;
        _lateAt = t;
        int lvl = PartyLevel();
        if (lvl != _lateLevel)
        {
            _lateLevel = lvl;
            _lateScale = CogSize.LevelScale(lvl, SpellConfig.LateScaleFrom.Value, SpellConfig.LateScalePerLevel.Value, SpellConfig.LateScaleMax.Value);
        }

        return _lateScale;
    }

    private static int _loggedBounces;
    public static int BouncesMade;

    /// <summary>0.9.23: the cog flies on from <paramref name="w"/>'s enemy to the nearest enemy this cast hasn't hit (enemies first).</summary>
    private static void BounceOn(Wound<Refs> w, int left, float now)
    {
        if (left <= 0) return;
        var (h, _) = Nearest(Pos(w.Payload), WoundVariants.ChainRange, except: w.Enemy, skipWounded: false, cast: w.CastId);
        if (h == null) return;
        Visited.Add((w.CastId, Key(h)));
        var from = Pos(w.Payload) + Vector3.up * 0.8f;
        WoundUpgrades.ExtraCogs.ThrowBounce(w.Owner, from, h, w.Payload.Element, w.CastId, left);
        CogSync.HostFlight(from, h, 0);
        BouncesMade++;
        if (_loggedBounces++ < 4) ModLog.Info($"Borrowed Time: bounce from '{w.Payload.Health.gameObject.name}' to '{h.gameObject.name}' ({left} left, cast {w.CastId}).");
    }

    /// <summary>0.9.23: a bounce arrived: its hit (BounceDamageFactor x the cog's damage, the element's effect), then a cog or a size step, then on.</summary>
    public static void OnBounceArrive(HealthContainer hc, ulong owner, ElementType element, long cast, int left, float now)
    {
        if (!Alive(hc)) return;
        var id = Horatios.Get(owner);
        if (id?.Stats != null && SpellConfig.BounceDamageFactor.Value > 0f)
        {
            float dmg = id.stats.GetSpellValue(Horatios.Host, StatType.Damage) * SpellConfig.BounceDamageFactor.Value * LateScale() * ElementFactor(element);
            Paying = true;
            try
            {
                Strike(HitboxOf(hc, FindEnemy(hc)), hc, WoundInfo(owner, id.Stats, dmg, element, rollCrit: true));
            }
            finally
            {
                Paying = false;
            }
        }

        if (!Alive(hc)) return;
        OnCogHit(hc, owner, now, element, cast);
        var w = Book.Get(Key(hc));
        if (w != null && left - 1 > 0) Safe("bounce", () => BounceOn(w, left - 1, now));
    }

    private static int _loggedSplits;
    public static int SplitsMade;

    /// <summary>0.9.23: <paramref name="count"/> smaller cogs fly from <paramref name="w"/>'s enemy to the nearest enemies without a cog (enemies first).</summary>
    private static void SplitFrom(Wound<Refs> w, int count, float now)
    {
        var from = Pos(w.Payload) + Vector3.up * 0.8f;
        int made = 0;
        for (int i = 0; i < count; i++)
        {
            var (h, _) = Nearest(Pos(w.Payload), WoundVariants.ChainRange, except: w.Enemy, skipWounded: true, cast: w.CastId);
            if (h == null) break;
            Visited.Add((w.CastId, Key(h))); // claimed now, so the next split picks another enemy
            WoundUpgrades.ExtraCogs.ThrowSplit(w.Owner, from, h, w.Payload.Element, w.CastId, i, w.Payload.SplitGen + 1);
            CogSync.HostFlight(from, h, 2);
            made++;
        }

        SplitsMade += made;
        if (_loggedSplits++ < 4 || SpellConfig.VerboseLog.Value) ModLog.Info($"Borrowed Time: {made} cog(s) sprang out of '{w.Payload.Health.gameObject.name}' (cast {w.CastId}).");
    }

    /// <summary>0.9.23 option B: a Lightning tick arc reached <paramref name="hc"/>: plant a small cog there (see <see cref="WoundVariants.ArcPlants"/>).</summary>
    public static void OnArcBounce(Wound<Refs> source, HealthContainer hc, float now)
    {
        // 0.9.23: a tick arc plants a cog, or grows the one there (not from an arc-planted cog: no spreading loop)
        if (!SpellConfig.LightningArcCogs.Value || source.Payload.ArcCog || !Alive(hc)) return;
        OnCogHit(hc, source.Owner, now, source.Payload.Element, source.CastId, 0, arcCog: true);
    }

    // ------------------------------------------------------------------ elements

    private static bool HasLightning(ElementType e) => ModPairs.HasLightning((int)e); // 0.9.23: Lightning + Earth/Air too

    /// <summary>The vanilla Lightning effect (its ricochet) run from the wounded enemy, as a Lightning hit would.</summary>
    private static void Ricochet(Wound<Refs> w, float damage)
    {
        var hc = w.Payload.Health;
        var exec = hc != null ? hc.ElementEffectExecutor : null;
        var identity = Horatios.Get(w.Owner);
        if (exec == null || identity?.Stats == null) return;
        Paying = true;
        try
        {
            var info = WoundInfo(w.Owner, identity.Stats, damage, w.Payload.Element, rollCrit: false);
            exec.Execute(damage, info, hc);
        }
        finally
        {
            Paying = false;
        }
    }

    // ------------------------------------------------------------------ Last Grain

    private static void OnGrainEnded(ulong owner, Vector3 center)
    {
        if (!IsHost) return;
        float now = Time.time, r = LastGrainSystem.Radius;
        int n = 0;
        foreach (var w in Book.All)
        {
            var d = Pos(w.Payload) - center;
            d.y = 0f;
            if (d.magnitude > r + 0.5f) continue;
            w.Frozen = false;
            w.Start = now + WoundMath.Stagger(d.magnitude, r) - w.Duration;
            n++;
        }

        if (n > 0) ModLog.Info($"Borrowed Time: Last Grain ended: {n} wound(s) pop as a ripple (0-60 ms).");
    }

    // ------------------------------------------------------------------ helpers

    private static Vector3 Pos(Refs r) => r.Enemy != null ? r.Enemy.transform.position : r.LastPos;

    /// <summary>0.9.22 cog sync: the enemy behind a health container (for its NetworkObjectId).</summary>
    public static Enemy? EnemyOf(HealthContainer hc) => FindEnemy(hc);

    /// <summary>0.9.22 cog sync: every stuck cog as it is now (enemy id, element, fill, where it floats and its offset).</summary>
    public static void Snapshot(List<CogEvent> into)
    {
        if (!IsHost) return;
        foreach (var w in Book.All)
        {
            var e = w.Payload.Enemy;
            var cog = w.Payload.Cog;
            if (e == null || cog == null) continue;
            var at = cog.Position;
            var off = at - e.transform.position;
            float fill = FillOf(w);
            into.Add(new CogEvent
            {
                Kind = CogEventKind.State, Enemy = CogSync.NetId(e), Element = (ushort)(int)w.Payload.Element, Fill = CogEvent.FillByte(fill),
                OffX = off.x, OffY = off.y, OffZ = off.z, X = at.x, Y = at.y, Z = at.z,
            });
        }
    }

    /// <summary>
    /// Where the cog floats (0.8.2, Stefan: fully ABOVE the enemy): over the top of its visible model (mesh and skinned
    /// renderers under visualsRoot, so it follows Air's lift and stands clear of tall enemies), its bottom
    /// <see cref="SpellConfig.CogGap"/> above it.
    /// </summary>
    private static Vector3 Above(Refs r, float radius)
    {
        var body = Body(r);
        if (body != null)
        {
            Bounds b = default;
            bool any = false;
            foreach (var rd in body)
            {
                if (rd == null || !rd.enabled || !rd.gameObject.activeInHierarchy) continue;
                if (!any)
                {
                    b = rd.bounds;
                    any = true;
                }
                else b.Encapsulate(rd.bounds);
            }

            if (any) return new Vector3(b.center.x, b.max.y + SpellConfig.CogGap.Value + radius, b.center.z);
        }

        return Pos(r) + Vector3.up * (1.8f + SpellConfig.CogGap.Value + radius);
    }

    /// <summary>Where a cog first appears: above the enemy (see <see cref="Above"/>).</summary>
    private static Vector3 StickPoint(Refs r) => Above(r, StuckCog.FreshHalfThickness);

    /// <summary>Where the 0.8.1 cog stuck: 60 % up the visible model, pushed into the body (kept for reference).</summary>
    private static Vector3 InBody(Refs r)
    {
        var body = Body(r);
        Vector3 c;
        if (body != null)
        {
            Bounds b = default;
            bool any = false;
            foreach (var rd in body)
            {
                if (rd == null || !rd.enabled) continue;
                if (!any)
                {
                    b = rd.bounds;
                    any = true;
                }
                else b.Encapsulate(rd.bounds);
            }

            c = any ? new Vector3(b.center.x, b.min.y + 0.6f * b.size.y, b.center.z) : Pos(r) + Vector3.up * 0.6f;
            var cam = Camera.main;
            if (any && cam != null)
            {
                var toCam = -cam.transform.forward;
                toCam.y = 0f;
                // on the side facing the camera, pushed ~30 % into the body so its back half is hidden (stuck in)
                c += toCam.normalized * Mathf.Min(b.extents.x, b.extents.z) * 0.7f;
            }
        }
        else c = Pos(r) + Vector3.up * 0.6f;

        return c;
    }

    private static List<Renderer>? Body(Refs r)
    {
        if (r.Body != null) return r.Body.Count > 0 ? r.Body : null;
        r.Body = new List<Renderer>();
        try
        {
            // 0.9.23: a statue has no Enemy: its own model under the health container's object
            var root = r.Enemy != null ? (r.Enemy.visualsRoot != null ? r.Enemy.visualsRoot : r.Enemy.transform) : r.Health != null ? r.Health.transform : null;
            if (root == null) return null;
            foreach (var rd in root.GetComponentsInChildren<Renderer>(false))
            {
                if (rd == null) continue;
                if (rd.TryCast<MeshRenderer>() == null && rd.TryCast<SkinnedMeshRenderer>() == null) continue;
                r.Body.Add(rd);
            }
        }
        catch (Exception ex)
        {
            ModLog.WarnOnce("bt-body", $"Borrowed Time: couldn't read an enemy's model bounds ({ex.Message}).");
        }

        return r.Body.Count > 0 ? r.Body : null;
    }

    /// <summary>
    /// The live targets within <paramref name="range"/>: every enemy and (0.9.23) every objective statue (a
    /// PetrifiedEnemy: health and a hitbox but no Enemy), so Chain, Overkill, the transfer and the pop burst reach statues
    /// as vanilla area damage does. A statue's Enemy is null.
    /// </summary>
    private static IEnumerable<(HealthContainer h, Enemy? e, float d)> Around(Vector3 at, float range)
    {
        var enemies = new List<(HealthContainer H, Enemy? E)>();
        var all = Enemy.AllEnemies;
        if (all != null)
            foreach (var e in all)
            {
                var hb = e != null ? e.hitbox : null;
                var h = hb != null ? hb.HealthContainer?.TryCast<HealthContainer>() : null;
                if (h != null) enemies.Add((h, e));
            }

        var statues = new List<(HealthContainer H, Enemy? E)>();
        foreach (var h in Statues.Live()) statues.Add((h, null));
        foreach (var (t, d) in WoundTarget.Around(enemies, statues, t => Key(t.H),
                     t => { var p = t.E != null ? t.E.transform.position : t.H.transform.position; return (p.x, p.z); },
                     t => t.H != null && !t.H.WasCollected && t.H.CurrentHealth > 0f, at.x, at.z, range))
            yield return (t.H, t.E, d);
    }

    private static (HealthContainer? h, Enemy? e) Nearest(Vector3 at, float range, long except, bool skipWounded, long cast)
    {
        HealthContainer? best = null;
        Enemy? bestE = null;
        float bestD = float.MaxValue;
        foreach (var (h, e, d0) in Around(at, range))
        {
            long k = Key(h);
            float d = WoundTarget.Preference(d0, e != null); // 0.9.23: enemies before statues and structures
            if (k == except || skipWounded && Book.Has(k) || cast != 0 && Visited.Contains((cast, k)) || d >= bestD) continue;
            bestD = d;
            best = h;
            bestE = e;
        }

        return (best, bestE);
    }

    /// <summary>The (<paramref name="skip"/>+1)-th nearest enemy within <paramref name="range"/> no cog of <paramref name="cast"/> has been in.</summary>
    public static HealthContainer? NearestFor(Vector3 from, float range, long cast, int skip)
    {
        var list = new List<(float d, HealthContainer h)>();
        foreach (var (h, e, d) in Around(from, range))
            if (!Visited.Contains((cast, Key(h))))
                list.Add((WoundTarget.Preference(d, e != null), h)); // 0.9.23: enemies first
        list.Sort((a, b) => a.d.CompareTo(b.d));
        return list.Count > skip ? list[skip].h : list.Count > 0 ? list[list.Count - 1].h : null;
    }

    private static int _loggedStatue, _loggedStrike;

    /// <summary>
    /// 0.9.23: a wound's hit: through the target's hitbox (the game's own hit: element, crits, popups, kill credit),
    /// else, for a structure with no hitbox, straight off its health. A target destroyed meanwhile is skipped.
    /// </summary>
    private static void Strike(Hitbox? hb, HealthContainer? hc, PlayerSpellDamageInfo info)
    {
        if (hb != null && !hb.WasCollected)
        {
            hb.Hit(info);
            return;
        }

        if (!Alive(hc)) return;
        hc!.RemoveHealth(info.Damage, info, false);
        if (_loggedStrike++ < 3) ModLog.Info($"Borrowed Time: '{hc.gameObject.name}' has no hitbox (a structure); its wound takes the health off directly.");
    }

    /// <summary>
    /// 0.9.23: the objective statues (PetrifiedEnemy) and breakable structures standing now, by their health
    /// containers. Looked up at most once a second, taking turns (statues, then structures): a lookup by type walks
    /// every object in the level. Callers check each one is still alive.
    /// </summary>
    private static class Statues
    {
        private static readonly List<HealthContainer> Found = new();
        private static readonly List<HealthContainer> Petrified = new();
        private static readonly List<HealthContainer> Props = new();
        private static float _next = -1f;
        private static int _logged;
        private static bool _propsTurn;
        private static bool _first = true;

        public static List<HealthContainer> Live()
        {
            float now = Time.unscaledTime;
            if (now < _next) return Found;
            _next = now + 1f;
            if (StructureRegistry.Hooked) return FromRegistry();
            try
            {
                if (_first || !_propsTurn)
                {
                    Petrified.Clear();
                    foreach (var o in UnityEngine.Object.FindObjectsOfType(Il2CppInterop.Runtime.Il2CppType.Of<PetrifiedEnemy>()))
                    {
                        var p = o != null ? o.TryCast<PetrifiedEnemy>() : null;
                        if (p == null || !p.isActiveAndEnabled) continue;
                        var h = p.GetComponent<HealthContainer>() ?? p.GetComponentInChildren<HealthContainer>();
                        if (h != null && h.CurrentHealth > 0f) Petrified.Add(h);
                    }
                }

                // 0.9.23 (Stefan): scroll boxes and other breakable structures
                if (_first || _propsTurn)
                {
                    Props.Clear();
                    foreach (var o in UnityEngine.Object.FindObjectsOfType(Il2CppInterop.Runtime.Il2CppType.Of<BreakableProp>()))
                    {
                        var p = o != null ? o.TryCast<BreakableProp>() : null;
                        if (p == null || !p.isActiveAndEnabled) continue;
                        var h = p.GetComponent<HealthContainer>() ?? p.GetComponentInParent<HealthContainer>() ?? p.GetComponentInChildren<HealthContainer>();
                        if (h != null && h.CurrentHealth > 0f) Props.Add(h);
                    }
                }

                _first = false;
                _propsTurn = !_propsTurn;
                Found.Clear();
                Found.AddRange(Petrified);
                foreach (var h in Props)
                    if (!Found.Contains(h)) Found.Add(h);
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("bt-statues", $"Borrowed Time: couldn't look for objective statues ({ex.Message}); Chain/Overkill/the burst skip them.");
            }

            if (Found.Count > 0 && _logged++ < 2) ModLog.Info($"Borrowed Time: {Found.Count} objective statue(s) and structure(s) standing: Chain, Overkill and the pop burst can reach them (enemies first).");
            return Found;
        }

        /// <summary>0.9.32: the same list from the ones tracked as they switched on (no search by type).</summary>
        private static List<HealthContainer> FromRegistry()
        {
            try
            {
                Found.Clear();
                bool dead = false;
                // statues first, then structures (as the search found them)
                for (int pass = 0; pass < 2; pass++)
                    foreach (var e in StructureRegistry.All)
                    {
                        if (e.Petrified != (pass == 0)) continue;
                        var o = e.Owner;
                        if (o == null)
                        {
                            dead = true;
                            continue;
                        }

                        if (!o.isActiveAndEnabled) continue;
                        if (e.Health == null)
                            e.Health = e.Petrified
                                ? o.GetComponent<HealthContainer>() ?? o.GetComponentInChildren<HealthContainer>()
                                : o.GetComponent<HealthContainer>() ?? o.GetComponentInParent<HealthContainer>() ?? o.GetComponentInChildren<HealthContainer>();
                        var h = e.Health;
                        if (h != null && h.CurrentHealth > 0f && !Found.Contains(h)) Found.Add(h);
                    }

                if (dead) StructureRegistry.Prune();
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("bt-statues", $"Borrowed Time: couldn't list the objective statues ({ex.Message}); Chain/Overkill/the burst skip them.");
            }

            if (Found.Count > 0 && _logged++ < 2) ModLog.Info($"Borrowed Time: {Found.Count} objective statue(s) and structure(s) standing: Chain, Overkill and the pop burst can reach them (enemies first).");
            return Found;
        }
    }

    /// <summary>0.9.23: the hitbox a wound hits through: the Enemy's, else a statue's own (see <see cref="WoundTarget"/>).</summary>
    private static Hitbox? HitboxOf(HealthContainer? hc, Enemy? enemy)
    {
        if (enemy != null && enemy.hitbox != null) return enemy.hitbox;
        if (hc == null) return null;
        try
        {
            var hb = WoundTarget.Pick(null, hc.GetComponent<Hitbox>(), hc.GetComponentInParent<Hitbox>(), hc.GetComponentInChildren<Hitbox>());
            if (hb != null && _loggedStatue++ < 3)
                ModLog.Info($"Borrowed Time: '{hc.gameObject.name}' has no Enemy (an objective statue?); its wound hits through its own hitbox.");
            return hb;
        }
        catch (Exception ex)
        {
            ModLog.WarnOnce("bt-hitbox", $"Borrowed Time: couldn't find a hitbox on '{hc.gameObject.name}' ({ex.Message}).");
            return null;
        }
    }

    private static Enemy? FindEnemy(HealthContainer hc)
    {
        var all = Enemy.AllEnemies;
        if (all == null) return null;
        foreach (var e in all)
        {
            var hb = e != null ? e.hitbox : null;
            var h = hb != null ? hb.HealthContainer : null;
            if (h != null && h.Pointer == hc.Pointer) return e;
        }

        return null;
    }

    private static bool Alive(HealthContainer? hc)
    {
        try
        {
            return hc != null && !hc.WasCollected && hc.gameObject.activeInHierarchy && hc.CurrentHealth > 0f;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Ctrl+K (Spell.DebugWoundKey) / self-test: sticks a wound on the 6 enemies nearest to the local Horatio.</summary>
    /// <summary>
    /// Self-test: corrupts an enemy with the game's own Dark effect (ElementEffectExecutor with DarkDouble, as a Dark hit
    /// would): the <paramref name="skip"/>+1-th nearest to Horatio, a wounded one if <paramref name="wounded"/>.
    /// </summary>
    public static string DebugCorrupt(int skip, bool wounded)
    {
        var me = Horatios.LocalHoratio;
        var body = me != null ? me.currentGameplayPlayer : null;
        var stats = Horatios.Get(me != null ? me.OwnerClientId : 0UL)?.Stats;
        if (me == null || body == null || stats == null) return "nobody (no Horatio)";
        var list = new List<(float d, HealthContainer h)>();
        foreach (var (h, _, d) in Around(body.transform.position, 60f))
            if (!wounded || Book.Has(Key(h)))
                list.Add((d, h));
        list.Sort((a, b) => a.d.CompareTo(b.d));
        if (list.Count <= skip) return "nobody (no such enemy)";
        var hc = list[skip].h;
        var exec = hc.ElementEffectExecutor;
        if (exec == null) return "nobody (no element executor)";
        Paying = true;
        try
        {
            for (int i = 0; i < 4; i++)
            {
                var info = new PlayerSpellDamageInfo(me.OwnerClientId, Horatios.Host, stats) { Damage = hc.MaxHealth, Element = ElementType.DarkDouble };
                info.SpellId = WoundTag;
                exec.Execute(hc.MaxHealth, info, hc);
            }
        }
        finally
        {
            Paying = false;
        }

        return $"'{hc.gameObject.name}'";
    }

    public static int DebugWoundNearest(float now, int count = 6, bool direct = false)
    {
        var me = Horatios.LocalHoratio;
        var body = me != null ? me.currentGameplayPlayer : null;
        if (me == null || body == null)
        {
            ModLog.Info("Borrowed Time debug: the wound hotkey needs you to be the host, playing Horatio, alive in a run.");
            return 0;
        }

        if (direct) NewCast(me.OwnerClientId); // 0.9.23: a fresh cast, as a real throw (its splits find unvisited enemies)
        var list = new List<(float d, HealthContainer h)>();
        foreach (var (h, e, d) in Around(body.transform.position, 60f)) list.Add((WoundTarget.Preference(d, e != null), h)); // enemies first
        list.Sort((a, b) => a.d.CompareTo(b.d));
        int n = 0;
        foreach (var (_, h) in list)
        {
            if (n++ >= count) break;
            OnCogHit(h, me.OwnerClientId, now, me.stats != null ? me.stats.GetElement(Horatios.Host) : ElementType.None, directHit: direct);
        }

        ModLog.Info($"Borrowed Time debug: wounds on {Math.Min(count, list.Count)} enemies ({Book.Count} live).");
        return Math.Min(count, list.Count);
    }

    /// <summary>
    /// Self-test: wounds on the <paramref name="count"/> enemies nearest Horatio that are inside the camera view
    /// (viewport 0.1-0.9 both ways), so the shots see them; the nearest anywhere when too few are in view.
    /// </summary>
    public static int DebugWoundVisible(float now, int count)
    {
        var me = Horatios.LocalHoratio;
        var body = me != null ? me.currentGameplayPlayer : null;
        var cam = Camera.main;
        if (me == null || body == null || cam == null) return DebugWoundNearest(now, count);
        var list = new List<(float d, HealthContainer h)>();
        foreach (var (h, e, d) in Around(body.transform.position, 40f))
        {
            var vp = cam.WorldToViewportPoint(h.transform.position + Vector3.up);
            if (vp.z <= 0f || vp.x < 0.1f || vp.x > 0.9f || vp.y < 0.1f || vp.y > 0.9f) continue;
            list.Add((d, h));
        }

        if (list.Count < count) return DebugWoundNearest(now, count);
        list.Sort((a, b) => a.d.CompareTo(b.d));
        var element = me.stats != null ? me.stats.GetElement(Horatios.Host) : ElementType.None;
        for (int i = 0; i < count; i++) OnCogHit(list[i].h, me.OwnerClientId, now, element);
        ModLog.Info($"Borrowed Time debug: wounds on the {count} nearest enemies in view ({list.Count} in view).");
        return count;
    }

    /// <summary>Self-test: every wound gone at once (cogs vanish, nothing pops or pays).</summary>
    /// <summary>The run's party level (0 when it can't be read: the floor then counts it as early).</summary>
    public static int PartyLevel()
    {
        try
        {
            var plm = NetworkSingleton<PartyLevelManager>.Instance;
            return plm != null ? plm.GetLevel() : 0;
        }
        catch (Exception)
        {
            return 0;
        }
    }

    private static int _pops, _popTicks;
    private static float _popPaid;

    /// <summary>0.9.17 Soak: how many pops, their average counted ticks and payout so far.</summary>
    /// <summary>0.9.23 matrix self-test: the pop counters back to 0 (each element measured on its own).</summary>
    public static void DebugResetPopStats()
    {
        _pops = 0;
        _popTicks = 0;
        _popPaid = 0;
        BurstHits = BurstTicks = SplitsMade = BouncesMade = 0;
    }

    public static string DebugPopStats() => _pops == 0
        ? "no pops"
        : FormattableString.Invariant($"{_pops} pops, {(float)_popTicks / _pops:0.0} ticks counted on average, {_popPaid / _pops:0} paid on average, {BurstHits} burst hits, {BurstTicks} burst ticks, {SplitsMade} split cogs, {BouncesMade} bounces, party level {PartyLevel()}");

    /// <summary>0.9.17 self-test: the centre and radius of the live cog with the most ticks (null: none).</summary>
    public static (Vector3 Centre, float Radius)? DebugFullestCog()
    {
        StuckCog? best = null;
        int most = -1;
        foreach (var w in Book.All)
            if (w.Payload.Cog != null && w.Ticks > most)
            {
                most = w.Ticks;
                best = w.Payload.Cog;
            }

        return best != null ? (best.Centre, best.Radius) : null;
    }

    /// <summary>
    /// 0.9.23 self-test: a cog on the nearest structure (a scroll box or other breakable, not a statue), full ticks.
    /// Returns its health container (null: none in range) and its health before.
    /// </summary>
    public static (HealthContainer? H, float Before, string Name) DebugWoundStructure(float now, Vector3 near)
    {
        var me = Horatios.LocalHoratio;
        if (me == null) return (null, 0f, "no Horatio");
        HealthContainer? best = null;
        float bestD = 40f * 40f;
        foreach (var h in Statues.Live())
        {
            if (h == null || h.GetComponentInParent<PetrifiedEnemy>() != null) continue;
            float d = (h.transform.position - near).sqrMagnitude;
            if (d < bestD)
            {
                bestD = d;
                best = h;
            }
        }

        if (best == null) return (null, 0f, "no structure within 40 m");
        float before = best.CurrentHealth;
        OnCogHit(best, me.OwnerClientId, now);
        var w = Book.Get(Key(best));
        if (w != null) w.Ticks = _s.MaxTicks;
        return (best, before, best.gameObject.name);
    }

    public static void DebugClearWounds()
    {
        foreach (var w in Book.All) w.Payload.Cog?.Vanish();
        Book.Clear();
    }

    /// <summary>Self-test: the live wounds get these tick counts in turn (0 / 50 / 100 % fill and so on).</summary>
    public static void DebugSetTicks(params int[] ticks)
    {
        int i = 0;
        foreach (var w in Book.All)
        {
            if (i >= ticks.Length) break;
            w.Ticks = Math.Min(_s.MaxTicks, ticks[i++]);
        }
    }

    public static int MaxTicks => _s.MaxTicks;

    /// <summary>Self-test: gives the live wounds different tick counts (a pack at different fills, for the clutter check).</summary>
    public static void DebugVaryTicks()
    {
        int i = 0;
        foreach (var w in Book.All) w.Ticks = Math.Min(_s.MaxTicks, i++ * 3);
    }

    /// <summary>Self-test: the first wound's enemy is killed through the game's own hit.</summary>
    public static string DebugKillWounded()
    {
        foreach (var w in Book.All)
        {
            var hb = w.Payload.Hitbox ?? HitboxOf(w.Payload.Health, w.Payload.Enemy);
            var id = Horatios.Get(w.Owner);
            if (hb == null || id == null) continue;
            hb.Hit(new PlayerSpellDamageInfo(w.Owner, Horatios.Host, id.Stats) { Damage = w.Payload.Health.CurrentHealth + 1000f });
            return $"'{w.Payload.Health.gameObject.name}'";
        }

        return "none wounded";
    }

    private static bool CtrlWoundKey()
    {
        var k = Keyboard.current;
        if (k == null || !(k.leftCtrlKey.isPressed || k.rightCtrlKey.isPressed)) return false;
        if (!Enum.TryParse(WoundHotkey.Migrate(SpellConfig.DebugWoundKey.Value), true, out UnityEngine.InputSystem.Key key) || key == UnityEngine.InputSystem.Key.None) return false;
        var c = k[key];
        return c != null && c.wasPressedThisFrame;
    }

    public static void ClearAll()
    {
        foreach (var w in Book.Clear()) w.Payload.Cog?.Vanish();
    }

    private static void Safe(string what, Action a)
    {
        try
        {
            a();
        }
        catch (Exception ex)
        {
            _errors++;
            ModLog.ErrorThrottled("bt:" + what, ex, Time.unscaledTime);
        }
    }
}
