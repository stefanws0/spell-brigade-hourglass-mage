namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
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
    }

    private static readonly ClockBook<Refs> Book = new();
    private static BorrowedTimeSettings _s = new();
    private static int _loggedPins, _loggedBursts, _errors;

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

        // enemies that died or were despawned before 12: their clocks just go
        List<long>? dead = null;
        foreach (var c in Book.All)
            if (!Alive(c.Payload.Health))
                (dead ??= new List<long>()).Add(c.Enemy);
        if (dead != null)
            foreach (var e in dead)
                foreach (var c in Book.RemoveEnemy(e))
                    c.Payload.Visual?.Vanish();

        // TODO (step 2): clocks don't freeze inside Last Grain yet. Once they do, the frozen watches all come due on
        // LastGrainSystem.LastGrainEnded (owner, centre), each delayed WatchMath.Stagger(distance to the centre,
        // LastGrainSystem.Radius) so they burst as a ripple. Not wired now: bursting early would change the damage.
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
        BurstFx.Play(center, radius, c.Bank > 0f, refs.Look);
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
