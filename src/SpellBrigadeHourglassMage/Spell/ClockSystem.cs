namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
using SpellBrigadeHourglassMage.Game;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Borrowed Time's clocks, on the host only (enemy health is the host's): pins a clock when a Horatio's bolt hits
/// (<see cref="DamageHook"/>), banks the damage the enemy takes, and bursts it at 12 through the game's own
/// <c>Hitbox.Hit</c> with a <c>PlayerSpellDamageInfo</c> of that Horatio (crits, element, popups, kill credit).
/// Clients don't see the clocks yet (step 1); their damage still feeds the bank on the host.
/// </summary>
internal static class ClockSystem
{
    internal sealed class Refs
    {
        public EnemyHealthContainer Health = null!;
        public Enemy? Enemy;
        public PocketWatch? Visual;
        public ElementColors Look = ElementLook.Gold;
        public List<Renderer>? Body; // the enemy's visible meshes under visualsRoot, found once
        public Vector3 LastPos;      // where the enemy was last seen (Inheritance looks around it when it dies)
    }

    private static readonly ClockBook<Refs> Book = new();
    private static BorrowedTimeSettings _s = new();
    private static int _loggedPins, _loggedBursts, _errors;
    private static long _castIds;
    private static bool _grainHooked;
    private static readonly HashSet<(long Cast, long Enemy)> Chained = new();

    /// <summary>True while the mod's own burst damage is being dealt: that damage never banks and never pins.</summary>
    public static bool Bursting { get; private set; }

    /// <summary>This peer is the host, read once per frame (the damage hook runs often).</summary>
    public static bool IsHost { get; private set; }

    public static BorrowedTimeSettings Settings => _s;

    public static int Count => Book.Count;

    public static bool HasClock(EnemyHealthContainer hc) => Book.HasEnemy(Key(hc));

    public static long Key(EnemyHealthContainer hc) => hc.Pointer.ToInt64();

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

        if (SpellConfig.DebugHotkey.Value && CtrlB()) DebugPinNearest(now);
        if (!_grainHooked)
        {
            _grainHooked = true;
            LastGrainSystem.LastGrainEnded += OnGrainEnded;
        }

        // enemies that died or were despawned before 12: their clocks go, or with Inheritance jump to the nearest
        // unclocked enemy within 4 m (time left and bank kept)
        List<long>? dead = null;
        foreach (var c in Book.All)
            if (!Alive(c.Payload.Health))
                (dead ??= new List<long>()).Add(c.Enemy);
            else if (c.Payload.Enemy != null)
                c.Payload.LastPos = c.Payload.Enemy.transform.position;
        if (dead != null)
            foreach (var e in dead)
                foreach (var c in Book.RemoveEnemy(e))
                    if (!Inherit(c, now))
                        c.Payload.Visual?.Vanish();

        // step 2: clocks inside a Last Grain dial freeze (the hand stops, the bank keeps filling); they all come due
        // when the dial ends (OnGrainEnded), rippling outwards
        float dt = Time.deltaTime;
        foreach (var c in Book.All)
        {
            var pos = c.Payload.Enemy != null ? c.Payload.Enemy.transform.position : c.Payload.LastPos;
            bool inside = LastGrainSystem.IsInAnyBubble(pos);
            if (inside) c.Start += dt; // time paused
            c.Frozen = inside;
        }

        foreach (var c in Book.TakeDue(now))
        {
            try
            {
                Burst(c);
            }
            catch (Exception ex)
            {
                Fail("burst", ex);
            }
        }

    }

    /// <summary>
    /// Late in the frame (BorrowedTimeRunner.LateUpdate): places the watches over the enemies' visible models, after
    /// the enemies' own Update and animation moved them (Air's lift moves visualsRoot in LateUpdate too; reading the
    /// renderer bounds here follows it, at worst a frame behind).
    /// </summary>
    public static void LateTick(float now)
    {
        if (!IsHost || !SpellConfig.ShowClocks.Value) return;
        foreach (var c in Book.All)
        {
            var hc = c.Payload.Health;
            if (hc == null) continue;
            c.Payload.Visual ??= PocketWatch.Create(c.Payload.Look);
            c.Payload.Visual?.Show(TopOf(c.Payload), BorrowedTimeMath.Progress(now, c.Start, c.Duration),
                VisualSelfTest.DebugFill ?? BorrowedTimeMath.Fill(c.Bank, hc.CurrentHealth), now);
        }
    }

    /// <summary>Self-test: pins a clock on the enemy whose visible model is tallest; returns its name and height.</summary>
    public static string DebugPinTallest(float now)
    {
        var me = Horatios.LocalHoratio;
        if (me == null || Enemy.AllEnemies == null) return "none (not in a run)";
        EnemyHealthContainer? best = null;
        float bestH = 0f;
        string name = "none";
        foreach (var e in Enemy.AllEnemies)
        {
            var hb = e != null ? e.hitbox : null;
            var h = hb != null ? hb.HealthContainer?.TryCast<EnemyHealthContainer>() : null;
            if (h == null || h.CurrentHealth <= 0f) continue;
            var r = new Refs { Health = h, Enemy = e };
            var body = Body(r);
            if (body == null) continue;
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var rd in body)
            {
                if (rd == null || !rd.enabled) continue;
                var b = rd.bounds;
                lo = Math.Min(lo, b.min.y);
                hi = Math.Max(hi, b.max.y);
            }

            if (hi - lo > bestH)
            {
                bestH = hi - lo;
                best = h;
                name = e!.gameObject.name;
            }
        }

        if (best != null) OnBoltHit(best, me.OwnerClientId, now);
        return FormattableString.Invariant($"'{name}', model {bestH:0.00} m tall");
    }

    public static float LastBurstAt = -10f;
    public static int FrozenCount
    {
        get
        {
            int n = 0;
            foreach (var c in Book.All)
                if (c.Frozen)
                    n++;
            return n;
        }
    }

    /// <summary>Self-test: the average progress (0-1) of the live clocks.</summary>
    public static float DebugProgress()
    {
        float sum = 0f;
        int n = 0;
        foreach (var c in Book.All)
        {
            sum += BorrowedTimeMath.Progress(Time.time, c.Start, c.Duration);
            n++;
        }

        return n > 0 ? sum / n : -1f;
    }

    /// <summary>Self-test: pins one clock on the enemy nearest to the local Horatio.</summary>
    public static string DebugPinNearestOne(float now)
    {
        var me = Horatios.LocalHoratio;
        var body = me != null ? me.currentGameplayPlayer : null;
        if (me == null || body == null || Enemy.AllEnemies == null) return "nobody (not in a run)";
        EnemyHealthContainer? best = null;
        float bestD = float.MaxValue;
        foreach (var e in Enemy.AllEnemies)
        {
            var hb = e != null ? e.hitbox : null;
            var h = hb != null ? hb.HealthContainer?.TryCast<EnemyHealthContainer>() : null;
            if (h == null || h.CurrentHealth <= 0f || Book.Has(Key(h), me.OwnerClientId)) continue;
            float d = (e!.transform.position - body.transform.position).sqrMagnitude;
            if (d < bestD)
            {
                bestD = d;
                best = h;
            }
        }

        if (best == null) return "nobody";
        OnBoltHit(best, me.OwnerClientId, now);
        return $"'{best.gameObject.name}'";
    }

    /// <summary>Self-test: kills the first clocked enemy through the game's own hit (for Inheritance).</summary>
    public static string DebugKillClocked()
    {
        foreach (var c in Book.All)
        {
            var hb = c.Payload.Enemy != null ? c.Payload.Enemy.hitbox : null;
            var id = Horatios.Get(c.Owner);
            if (hb == null || id == null) continue;
            var info = new PlayerSpellDamageInfo(c.Owner, Horatios.Host, id.Stats) { Damage = c.Payload.Health.CurrentHealth + 1000f };
            hb.Hit(info);
            return $"'{c.Payload.Health.gameObject.name}'";
        }

        return "none clocked";
    }

    /// <summary>Self-test: logs each live watch's height over its enemy's visible model top (should be WatchGap).</summary>
    public static void LogWatchGaps(string what)
    {
        foreach (var c in Book.All)
        {
            var body = Body(c.Payload);
            if (body == null || c.Payload.Visual == null) continue;
            float hi = float.MinValue;
            foreach (var rd in body)
                if (rd != null && rd.enabled)
                    hi = Math.Max(hi, rd.bounds.max.y);
            var lift = c.Payload.Enemy != null && c.Payload.Enemy.visualsRoot != null ? c.Payload.Enemy.visualsRoot.localPosition.y : 0f;
            ModLog.Info(FormattableString.Invariant(
                $"Visual self-test: {what}: watch bottom over '{(c.Payload.Enemy != null ? c.Payload.Enemy.gameObject.name : "?")}' at {c.Payload.Visual.Y - WatchRadius - hi:0.00} m above the model top (visualsRoot lift {lift:0.00} m)."));
        }
    }

    /// <summary>Self-test: true when a clocked enemy's visualsRoot is lifted more than <paramref name="dy"/> (Air).</summary>
    public static bool AnyLifted(float dy)
    {
        foreach (var c in Book.All)
        {
            var e = c.Payload.Enemy;
            if (e != null && e.visualsRoot != null && e.visualsRoot.localPosition.y > dy) return true;
        }

        return false;
    }

    /// <summary>From the damage hook: a Borrowed Time bolt of <paramref name="owner"/> hit <paramref name="hc"/>.</summary>
    public static void OnBoltHit(EnemyHealthContainer hc, ulong owner, float now, ElementType element = ElementType.None)
    {
        var key = Key(hc);
        if (Book.Has(key, owner) || !Alive(hc)) return;
        var identity = Horatios.Get(owner);
        var (lifeNow, lifeBase) = Horatios.Stat(identity, StatType.LifeTime);
        float duration = BorrowedTimeMath.ScaleByStat(_s.ClockDuration, lifeNow, lifeBase);
        if (VisualSelfTest.DebugElement is { } forced) element = (ElementType)forced;
        var refs = new Refs { Health = hc, Enemy = FindEnemy(hc), Look = ElementColorsGame.For(element) };
        var c = Book.TryPin(key, owner, now, duration, hc.MaxHealth, _s.BankCapMultiplier, refs);
        if (c == null) return;
        c.CastId = ++_castIds;
        // the bolt's hit: flash on the enemy, the cog shrinking into it, the click (the watch pops in on the next frame)
        ImpactFx.BoltHit((refs.Enemy != null ? refs.Enemy.transform.position : hc.transform.position) + Vector3.up * 0.6f);
        if (SpellConfig.VerboseLog.Value || _loggedPins < 5)
        {
            _loggedPins++;
            ModLog.Info(FormattableString.Invariant(
                $"Borrowed Time: clock on '{hc.gameObject.name}' by client {owner}, {duration:0.##} s, cap {c.Cap:0} (max hp {hc.MaxHealth:0})."));
        }
    }

    /// <summary>From the damage hook: <paramref name="hc"/> lost <paramref name="lost"/> health.</summary>
    public static void OnDamage(EnemyHealthContainer hc, float lost)
    {
        int n = Book.Bank(Key(hc), lost, _s.BankShare);
        if (n > 0)
            foreach (var c in Book.All)
                if (c.Enemy == Key(hc))
                    c.Payload.Visual?.Hit(); // the watch jumps and its field flashes
        if (n > 0 && SpellConfig.VerboseLog.Value)
            ModLog.Info(FormattableString.Invariant($"Borrowed Time: banked {lost * _s.BankShare:0.#} of {lost:0.#} into {n} clock(s) on '{hc.gameObject.name}'."));
    }

    private static void Burst(Clock<Refs> c)
    {
        var refs = c.Payload;
        var hc = refs.Health;
        var center = refs.Enemy != null ? refs.Enemy.transform.position : hc.transform.position;
        var identity = Horatios.Get(c.Owner);
        var stats = identity?.stats;
        // the identity's own IPlayerStats (its Stats getter): nothing to construct, no interop wrapper made by hand
        var playerStats = identity?.Stats;
        var (sizeNow, sizeBase) = Horatios.Stat(identity, StatType.Size);
        float radius = BorrowedTimeMath.ScaleByStat(_s.SplashRadius, sizeNow, sizeBase);
        float splash = BorrowedTimeMath.Splash(c.Bank, _s.SplashShare);

        // the watch cracks, the field flashes; one ring and gold sparks; a flash on the enemy, the ding, a 50 ms
        // hit-stop on that enemy only, and a very small shake for big bursts of your own
        refs.Visual?.Burst();
        LastBurstAt = Time.time;
        BurstFx.Play(center, radius, c.Bank > 0f, refs.Look);
        Chain(c, center, now: Time.time);
        ImpactFx.BurstFlash(center + Vector3.up * 0.6f);
        ImpactFx.HitStop(refs.Enemy);
        SpellSound.Burst(center);
        var local = Horatios.LocalHoratio;
        if (local != null && local.OwnerClientId == c.Owner && WatchMath.BigBurst(c.Bank, c.Cap / Math.Max(0.01f, _s.BankCapMultiplier)))
        {
            try
            {
                var cs = Singleton<CameraShaker>.Instance;
                if (cs != null) cs.StartScreenShake(0.15f, 20f, 0.12f, center);
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("bt-shake", $"Borrowed Time: screen shake unavailable ({ex.Message}).");
            }
        }
        if (stats == null || playerStats == null || c.Bank <= 0f) return;

        // collect first: a kill changes the enemy list
        var targets = new List<(Hitbox hb, float dmg)>();
        var mainHb = refs.Enemy != null ? refs.Enemy.hitbox : null;
        if (mainHb != null && Alive(hc)) targets.Add((mainHb, c.Bank));
        if (splash > 0f && radius > 0f && Enemy.AllEnemies != null)
        {
            float r2 = radius * radius;
            foreach (var e in Enemy.AllEnemies)
            {
                if (e == null || refs.Enemy != null && e.Pointer == refs.Enemy.Pointer) continue;
                var p = e.transform.position;
                float dx = p.x - center.x, dz = p.z - center.z;
                if (dx * dx + dz * dz > r2) continue;
                var hb = e.hitbox;
                var h = hb != null ? hb.HealthContainer : null;
                if (hb == null || h == null || h.CurrentHealth <= 0f || h.Pointer == hc.Pointer) continue;
                targets.Add((hb, splash));
            }
        }

        var element = stats.GetElement(Horatios.Host);
        Bursting = true;
        try
        {
            foreach (var (hb, dmg) in targets)
            {
                if (hb == null) continue;
                var info = new PlayerSpellDamageInfo(c.Owner, Horatios.Host, playerStats);
                info.Damage = dmg;
                info.Element = element;
                hb.Hit(info);
            }
        }
        finally
        {
            Bursting = false;
        }

        if (SpellConfig.VerboseLog.Value || _loggedBursts < 8)
        {
            _loggedBursts++;
            ModLog.Info(FormattableString.Invariant(
                $"Borrowed Time: burst of client {c.Owner}: {c.Bank:0.#} to the clocked enemy{(mainHb == null ? " (gone)" : "")}, {splash:0.#} to {targets.Count - (mainHb != null ? 1 : 0)} within {radius:0.##} m, element {element}."));
        }
    }

    private static Vector3 TopOf(Refs r)
    {
        // the top of the visible model (mesh and skinned renderers under visualsRoot), centred on it
        var body = Body(r);
        if (body != null)
        {
            bool any = false;
            Bounds b = default;
            foreach (var rd in body)
            {
                if (rd == null || !rd.enabled || !rd.gameObject.activeInHierarchy) continue;
                var rb = rd.bounds;
                if (!any)
                {
                    b = rb;
                    any = true;
                }
                else b.Encapsulate(rb);
            }

            if (any) return new Vector3(b.center.x, b.max.y + SpellConfig.WatchGap.Value + WatchRadius, b.center.z);
        }

        var t = r.Enemy != null ? r.Enemy.transform : r.Health.transform;
        var pos = t.position;
        float top = pos.y + 1.8f;
        var hb = r.Enemy != null ? r.Enemy.hitbox : null;
        var cols = hb != null ? hb.GetColliders() : null;
        if (cols != null)
        {
            foreach (var col in cols)
            {
                if (col == null || !col.enabled) continue;
                top = col.bounds.max.y;
                break;
            }
        }

        return new Vector3(pos.x, top + SpellConfig.WatchGap.Value + WatchRadius, pos.z);
    }

    /// <summary>Half the watch's height (the case is radius 1 in its own units, scaled to WatchSize / 2).</summary>
    private static float WatchRadius => SpellConfig.WatchSize.Value / 2f;

    /// <summary>The enemy's mesh and skinned renderers under its visualsRoot (no particles or effects), found once.</summary>
    private static List<Renderer>? Body(Refs r)
    {
        if (r.Body != null) return r.Body.Count > 0 ? r.Body : null;
        r.Body = new List<Renderer>();
        try
        {
            var root = r.Enemy != null ? (r.Enemy.visualsRoot != null ? r.Enemy.visualsRoot : r.Enemy.transform) : null;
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
            ModLog.WarnOnce("bt-body", $"Borrowed Time: couldn't read an enemy's model bounds ({ex.Message}); using its collider.");
        }

        return r.Body.Count > 0 ? r.Body : null;
    }

    private static Enemy? FindEnemy(EnemyHealthContainer hc)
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

    /// <summary>Inheritance: moves a dead enemy's clock to the nearest unclocked enemy within 4 m. False = none / not owned.</summary>
    private static bool Inherit(Clock<Refs> c, float now)
    {
        if (RedVariants.Stacks(c.Owner, RedVariantMath.Inheritance) <= 0 || Enemy.AllEnemies == null) return false;
        var from = c.Payload.LastPos;
        EnemyHealthContainer? best = null;
        Enemy? bestE = null;
        float bestD = RedVariantMath.InheritRange * RedVariantMath.InheritRange;
        foreach (var e in Enemy.AllEnemies)
        {
            var hb = e != null ? e.hitbox : null;
            var h = hb != null ? hb.HealthContainer?.TryCast<EnemyHealthContainer>() : null;
            if (h == null || h.CurrentHealth <= 0f || Book.Has(Key(h), c.Owner)) continue;
            var d = e!.transform.position - from;
            d.y = 0f;
            if (d.sqrMagnitude >= bestD) continue;
            bestD = d.sqrMagnitude;
            best = h;
            bestE = e;
        }

        if (best == null || !Book.Move(c, Key(best), BorrowedTimeMath.Cap(best.MaxHealth, _s.BankCapMultiplier))) return false;
        c.Payload.Health = best;
        c.Payload.Enemy = bestE;
        c.Payload.Body = null;
        c.Payload.LastPos = bestE != null ? bestE.transform.position : from;
        ModLog.Info(FormattableString.Invariant(
            $"Borrowed Time: Inheritance: clock of client {c.Owner} ({c.DueAt - now:0.0} s left, bank {c.Bank:0}) jumped to '{best.gameObject.name}' {Mathf.Sqrt(bestD):0.0} m away."));
        return true;
    }

    /// <summary>Chain Reaction: a burst plants smaller clocks (50 % bank share) on N nearby enemies, each once per cast.</summary>
    private static void Chain(Clock<Refs> c, Vector3 center, float now)
    {
        int n = RedVariantMath.ChainTargets(RedVariants.Stacks(c.Owner, RedVariantMath.ChainReaction));
        if (n <= 0 || Enemy.AllEnemies == null) return;
        // only a bolt's own clock chains: the planted ones don't chain again (Stefan's 0.7.21 play-test: one cast kept
        // chaining through the whole horde, 1949 plants in a few minutes, "too many stopwatches")
        if (c.ShareScale < 0.999f) return;
        Chained.Add((c.CastId, c.Enemy));
        var near = new List<(float d, EnemyHealthContainer h, Enemy e)>();
        foreach (var e in Enemy.AllEnemies)
        {
            var hb = e != null ? e.hitbox : null;
            var h = hb != null ? hb.HealthContainer?.TryCast<EnemyHealthContainer>() : null;
            if (h == null || h.CurrentHealth <= 0f) continue;
            long k = Key(h);
            if (k == c.Enemy || Book.Has(k, c.Owner) || Chained.Contains((c.CastId, k))) continue;
            var d = e!.transform.position - center;
            d.y = 0f;
            if (d.sqrMagnitude > RedVariantMath.ChainRange * RedVariantMath.ChainRange) continue;
            near.Add((d.sqrMagnitude, h, e));
        }

        near.Sort((a, b) => a.d.CompareTo(b.d));
        int planted = 0;
        foreach (var (_, h, e) in near)
        {
            if (planted >= n) break;
            var refs = new Refs { Health = h, Enemy = e, Look = c.Payload.Look, LastPos = e.transform.position };
            var nc = Book.TryPin(Key(h), c.Owner, now, c.Duration, h.MaxHealth, _s.BankCapMultiplier, refs);
            if (nc == null) continue;
            nc.CastId = c.CastId;
            nc.ShareScale = c.ShareScale * RedVariantMath.ChainShare;
            Chained.Add((c.CastId, Key(h)));
            planted++;
        }

        if (planted > 0)
            ModLog.Info($"Borrowed Time: Chain Reaction (x{n}) planted {planted} smaller clock(s) from cast {c.CastId}.");
        if (Chained.Count > 4096) Chained.Clear();
    }

    /// <summary>Last Grain ended: the clocks it froze come due now, each 0-60 ms later by its distance (the ripple).</summary>
    private static void OnGrainEnded(ulong owner, Vector3 center)
    {
        if (!IsHost) return;
        float now = Time.time, r = LastGrainSystem.Radius;
        int n = 0;
        foreach (var c in Book.All)
        {
            var pos = c.Payload.Enemy != null ? c.Payload.Enemy.transform.position : c.Payload.LastPos;
            var d = pos - center;
            d.y = 0f;
            if (d.magnitude > r + 0.5f) continue;
            c.Frozen = false;
            c.Start = RedVariantMath.RippleDue(now, d.magnitude, r) - c.Duration;
            n++;
        }

        if (n > 0) ModLog.Info(FormattableString.Invariant($"Borrowed Time: Last Grain ended: {n} frozen clock(s) burst as a ripple (0-60 ms)."));
    }

    private static bool Alive(EnemyHealthContainer? hc)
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

    public static void DebugPinNearest(float now, bool schedule = true)
    {
        var me = Horatios.LocalHoratio;
        var body = me != null ? me.currentGameplayPlayer : null;
        if (me == null || body == null || Enemy.AllEnemies == null)
        {
            ModLog.Info("Borrowed Time debug: Ctrl+B needs you to be the host, playing Horatio, alive in a run.");
            return;
        }

        var from = body.transform.position;
        var list = new List<(float d, EnemyHealthContainer hc)>();
        foreach (var e in Enemy.AllEnemies)
        {
            var hb = e != null ? e.hitbox : null;
            var h = hb != null ? hb.HealthContainer?.TryCast<EnemyHealthContainer>() : null;
            if (h == null || h.CurrentHealth <= 0f) continue;
            list.Add(((e!.transform.position - from).sqrMagnitude, h));
        }

        list.Sort((a, b) => a.d.CompareTo(b.d));
        int n = 0;
        foreach (var (_, h) in list)
        {
            if (n++ >= 6) break;
            OnBoltHit(h, me.OwnerClientId, now);
        }

        ModLog.Info($"Borrowed Time debug: Ctrl+B pinned clocks on {Math.Min(6, list.Count)} enemies ({Book.Count} live).");
        // screenshots of the watches (pop-in, banking, near the burst), like Ctrl+G does for Last Grain
        if (schedule) SpellBrigadeHourglassMage.Game.DebugCapture.Schedule("watch", SpellBrigadeHourglassMage.Game.DebugCapture.WatchTimes);
    }

    private static bool CtrlB()
    {
        var k = Keyboard.current;
        return k != null && (k.leftCtrlKey.isPressed || k.rightCtrlKey.isPressed) && k.bKey.wasPressedThisFrame;
    }

    public static void ClearAll()
    {
        foreach (var c in Book.Clear()) c.Payload.Visual?.Vanish();
    }

    private static void Fail(string what, Exception ex)
    {
        _errors++;
        ModLog.ErrorThrottled("bt:" + what, ex, Time.unscaledTime);
    }
}
