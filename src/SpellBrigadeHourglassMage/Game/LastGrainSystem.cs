namespace SpellBrigadeHourglassMage.Game;

using System;
using System.Collections.Generic;
using SpellBrigadeHourglassMage.Core;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UObject = UnityEngine.Object;

/// <summary>
/// The "Last Grain" perk. Runs on every peer from the players' replicated health (no network messages): each peer
/// sees the same health, so each peer opens and closes the same bubbles. The host slows the enemies (their movement
/// is host-authoritative and replicated); every peer slows its own enemy projectiles (those are local objects) and
/// draws the sand on the enemies it sees inside a bubble.
/// </summary>
internal static class LastGrainSystem
{
    private sealed class Tracked
    {
        public readonly LastGrainState State;
        public GameplayPlayer? Player;
        public IGrainVisual? Bubble;
        public readonly Il2CppSystem.Object Token = new();
        public readonly Membership<IntPtr> Slowed = new();
        public readonly Dictionary<IntPtr, NetworkBehaviourWithSlowDown> Refs = new();
        public bool Local;
        public bool Seen;
        public ulong Id;
        public Vector3 LastPos;

        public Tracked(LastGrainSettings s) => State = new LastGrainState(s);
    }

    private static readonly Dictionary<ulong, Tracked> Players = new();
    private static readonly Dictionary<IntPtr, NetworkBehaviourWithSlowDown[]> SlowablesByEnemy = new();
    private static LastGrainSettings _settings = new();

    // sand on slowed enemies: visual only, on every peer
    private static readonly Membership<IntPtr> Marked = new();
    private static readonly Dictionary<IntPtr, ParticleSystem> MarkFx = new();
    private static readonly Stack<ParticleSystem> FxPool = new();
    private static GameObject? _fxHolder;
    private static ParticleSystem? _checkFx;
    private static float _checkAt;
    private static bool _checked;

    /// <summary>
    /// Raised on every peer when a Last Grain bubble closes (owner client id, centre). A hook for Borrowed Time: clocks
    /// frozen by the dial come due when it ends (step 2).
    /// </summary>
    public static event Action<ulong, Vector3>? LastGrainEnded;

    /// <summary>Set by the visual self-test: open the local bubble next frame, as Ctrl+G does.</summary>
    public static bool DebugRequest;

    /// <summary>0.9.29: set by <see cref="CheatDeathHook"/> on a save: open the local bubble now, cooldown ignored.</summary>
    public static bool SaveRequest;

    private static IntPtr _savedFor;

    /// <summary>Centres (x, z) of the open bubbles, for the projectile patches.</summary>
    public static readonly List<Vector2> ActiveCenters = new();

    public static float Radius => _settings.Radius;
    public static float SpeedMultiplier => _settings.SpeedMultiplier;

    /// <summary>The local player's perk state, for the HUD marker; null if you're not playing the Hourglass Mage.</summary>
    public static LastGrainState? LocalState { get; private set; }

    public static bool IsInAnyBubble(Vector3 p)
    {
        for (int i = 0; i < ActiveCenters.Count; i++)
            if (BubbleMath.IsInside(ActiveCenters[i].x, ActiveCenters[i].y, p.x, p.z, _settings.Radius))
                return true;
        return false;
    }

    public static void Tick(float now)
    {
        _settings = ModConfig.Settings();
        ActiveCenters.Clear();
        LocalState = null;
        CheatDeathHook.Configure();
        IntPtr localHealth = IntPtr.Zero;
        var mgr = GameplayPlayerManager.Instance;
        if (mgr == null || mgr.Identities == null)
        {
            ClearAll();
            return;
        }

        foreach (var t in Players.Values) t.Seen = false;
        var identities = mgr.Identities;
        for (int ii = 0, n = identities.Count; ii < n; ii++)
        {
            var identity = identities[ii];
            if (identity == null || !CharacterSetup.IsOurs(identity.Character)) continue;
            ulong id = identity.OwnerClientId;
            if (!Players.TryGetValue(id, out var t))
            {
                t = new Tracked(_settings);
                t.State.Changed += s => ModLog.Info($"{Texts.PerkName} (client {id}): {s}.");
                Players[id] = t;
                ProjectilePatches.EnsureInstalled();
            }

            t.Seen = true;
            t.Id = id;
            t.Player = FindPlayer(mgr, id);
            t.Local = identity.IsOwner;
            if (t.Local && t.Player != null && t.Player.HealthContainer != null) localHealth = t.Player.HealthContainer.Pointer;
            UpdateOne(t, now);
            if (t.Local) LocalState = t.State;
        }

        // 0.9.29: the cheat-death save follows the local Hourglass Mage's own health; a new body (a new run) has it ready
        if (localHealth != _savedFor)
        {
            if (localHealth != IntPtr.Zero) CheatDeathHook.Save.Reset();
            _savedFor = localHealth;
        }

        CheatDeathHook.LocalHealth = localHealth;
        if (localHealth == IntPtr.Zero) SaveRequest = false;

        List<ulong>? gone = null;
        foreach (var kv in Players)
            if (!kv.Value.Seen)
                (gone ??= new List<ulong>()).Add(kv.Key);
        if (gone != null)
            foreach (var id in gone)
            {
                End(Players[id]);
                Players[id].Bubble?.Destroy();
                Players.Remove(id);
            }

        MarkSlowedEnemies();
        BrassDialVisual.TickFlashes(now);
        ShrineVisual.TickEnding(now);
    }

    private static GameplayPlayer? FindPlayer(GameplayPlayerManager mgr, ulong clientId)
    {
        var alive = mgr.AlivePlayers;
        if (alive == null) return null;
        for (int i = 0, n = alive.Count; i < n; i++)
        {
            var p = alive[i];
            if (p != null && p.OwnerClientId == clientId) return p;
        }

        return null;
    }

    private static void UpdateOne(Tracked t, float now)
    {
        float cur = 0f, max = 0f;
        var hc = t.Player != null ? t.Player.HealthContainer : null;
        if (hc != null)
        {
            cur = hc.CurrentHealth;
            max = hc.MaxHealth;
        }

        var before = t.State.State;
        if (t.Local && (DebugRequest || ModConfig.DebugHotkey.Value && CtrlG()))
        {
            DebugRequest = false;
            ModLog.Info($"Debug hotkey pressed -> Last Grain (was {t.State.State}; cooldown and health ignored).");
            t.State.DebugActivate(now);
        }
        if (t.Local && SaveRequest)
        {
            SaveRequest = false;
            ModLog.Info($"Last Grain: cheat-death save opens the bubble (was {t.State.State}).");
            t.State.DebugActivate(now);
            var at = t.Player != null ? t.Player.transform.position : Vector3.zero;
            GrainFeel.Save(at);
        }

        t.State.Update(cur, max, now);
        if (before != GrainState.Active && t.State.State == GrainState.Active && t.Player != null)
        {
            // the glass turns over on every peer (each one sees the same health)
            var anim = OwnRig.FindAnimatorBelow(t.Player.transform);
            if (anim != null)
            {
                anim.PlayFlip();
                anim.PlayRewind(_settings.Duration); // the Pocket Watch's hands spin back and stand still while it lasts
            }
        }

        if (t.State.State != GrainState.Active || t.Player == null)
        {
            if (before == GrainState.Active) Closed(t);
            End(t);
            return;
        }

        var pos = t.Player.transform.position;
        t.LastPos = pos;
        ActiveCenters.Add(new Vector2(pos.x, pos.z));
        if (t.Bubble == null || !t.Bubble.Alive)
        {
            ModLog.Step("LastGrain: creating bubble visual");
            t.Bubble = NewVisual();
        }

        if (t.Bubble is BrassDialVisual brass) brass.Local = t.Local;
        if (t.Bubble is ShrineVisual shrine) shrine.Local = t.Local;
        t.Bubble.Show(pos, _settings.Radius, now - t.State.StateStart, t.State.ActiveRemaining(now), now);
        var nm = NetworkManager.Singleton;
        if (nm != null && nm.IsServer) SlowEnemies(t, pos);
    }

    private static void SlowEnemies(Tracked t, Vector3 center)
    {
        var enemies = Enemy.AllEnemies;
        var inside = SlowBuf;
        inside.Clear();
        if (enemies != null)
        {
            for (int i = 0, n = enemies.Count; i < n; i++)
            {
                var e = enemies[i];
                if (e == null) continue;
                var p = e.transform.position;
                if (!BubbleMath.IsInside(center.x, center.z, p.x, p.z, _settings.Radius)) continue;
                foreach (var s in Slowables(e))
                {
                    if (s == null) continue;
                    inside.Add(s.Pointer);
                    t.Refs[s.Pointer] = s;
                }
            }
        }

        var (entered, left) = t.Slowed.Update(inside);
        foreach (var p in entered)
            if (t.Refs.TryGetValue(p, out var s) && s != null)
                s.AddOrUpdateSlowDownStack(t.Token, _settings.SlowFactor);
        foreach (var p in left) Unslow(t, p);
    }

    /// <summary>
    /// Everything on the enemy that uses the game's slow-down stacks: movement (EnemyNavigationController and the
    /// event navigators), shooting (EnemyProjectileShooter), and timers like healing or exploding.
    /// </summary>
    private static NetworkBehaviourWithSlowDown[] Slowables(Enemy e)
    {
        if (SlowablesByEnemy.TryGetValue(e.Pointer, out var arr)) return arr;
        var found = e.GetComponentsInChildren<NetworkBehaviourWithSlowDown>(true);
        arr = new NetworkBehaviourWithSlowDown[found.Length];
        for (int i = 0; i < found.Length; i++) arr[i] = found[i];
        if (SlowablesByEnemy.Count > 4000) SlowablesByEnemy.Clear(); // enemies come and go; pointers get reused
        SlowablesByEnemy[e.Pointer] = arr;
        return arr;
    }

    private static void Unslow(Tracked t, IntPtr p)
    {
        if (t.Refs.TryGetValue(p, out var s))
        {
            try
            {
                if (s != null) s.RemoveSlowDownStack(t.Token);
            }
            catch (Exception ex)
            {
                ModLog.ErrorThrottled("unslow", ex, Time.realtimeSinceStartup);
            }

            t.Refs.Remove(p);
        }
    }

    /// <summary>The bubble just closed (time ran out): end flash, shake and sound, then the LastGrainEnded hook.</summary>
    private static void Closed(Tracked t)
    {
        try
        {
            if (t.Bubble is BrassDialVisual brass) brass.Ended(t.LastPos);
            if (t.Bubble is ShrineVisual shrine) shrine.Ended(t.LastPos);
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("grain-end", ex, Time.realtimeSinceStartup);
        }

        try
        {
            LastGrainEnded?.Invoke(t.Id, t.LastPos);
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("grain-ended-hook", ex, Time.realtimeSinceStartup);
        }
    }

    private static void End(Tracked t)
    {
        foreach (var p in t.Slowed.Clear()) Unslow(t, p);
        t.Refs.Clear();
        t.Bubble?.Hide();
    }

    private static void ClearAll()
    {
        foreach (var t in Players.Values)
        {
            End(t);
            t.Bubble?.Destroy();
        }

        Players.Clear();
        SlowablesByEnemy.Clear();
        MarkSlowedEnemies();
    }

    // ---------- sand on slowed enemies (every peer, from local positions) ----------

    // 0.9.32 (perf): reused every frame, not made anew
    private static readonly List<IntPtr> SlowBuf = new(), MarkBuf = new();
    private static readonly Dictionary<IntPtr, Enemy> MarkByPtr = new();
    private static readonly List<Enemy> LitBuf = new();
    private static readonly Dictionary<IntPtr, Transform?> FeetOf = new();

    private static void MarkSlowedEnemies()
    {
        var inside = MarkBuf;
        inside.Clear();
        var byPtr = MarkByPtr;
        byPtr.Clear();
        var all = Enemy.AllEnemies;
        if (ActiveCenters.Count > 0 && ModConfig.SlowedEnemyEffect.Value && all != null)
        {
            for (int i = 0, n = all.Count; i < n; i++)
            {
                var e = all[i];
                if (e == null || !e.gameObject.activeInHierarchy || !IsInAnyBubble(e.transform.position)) continue;
                inside.Add(e.Pointer);
                byPtr[e.Pointer] = e;
            }
        }

        // Visual.TimeGhosts (0.9.1 experiment, off by default): afterimages behind the slowed enemies instead of the sand
        if (ModConfig.TimeGhosts.Value)
        {
            var ghosts = LitBuf;
            ghosts.Clear();
            ghosts.AddRange(byPtr.Values);
            if (ghosts.Count > TimeGhosts.MaxEnemies && ActiveCenters.Count > 0)
            {
                var c = ActiveCenters[0];
                ghosts.Sort((a, b) => Flat(a, c).CompareTo(Flat(b, c)));
            }

            TimeGhosts.Update(ghosts, Time.time);
            inside.Clear();
        }
        else if (TimeGhosts.Count > 0) TimeGhosts.Clear();

        // 0.9.3 (Stefan's pick): a gold rim light on the slowed enemies instead of the sand (Visual.SlowedLook)
        if (ModConfig.SlowedLook.Value == SlowedLookMode.GoldRim)
        {
            var lit = LitBuf;
            lit.Clear();
            lit.AddRange(byPtr.Values);
            if (lit.Count > GoldRim.MaxEnemies && ActiveCenters.Count > 0)
            {
                var c0 = ActiveCenters[0];
                lit.Sort((a, b) => Flat(a, c0).CompareTo(Flat(b, c0)));
            }

            GoldRim.Update(lit, Time.time, Time.deltaTime);
            inside.Clear();
        }
        else if (GoldRim.Count > 0) GoldRim.Clear();

        var (entered, left) = Marked.Update(inside);
        if (!_checked && _checkFx != null && Time.realtimeSinceStartup >= _checkAt)
        {
            _checked = true;
            var r = _checkFx.GetComponent<ParticleSystemRenderer>();
            ModLog.Info($"Slowed-enemy effect check: {Marked.Inside.Count} enemies marked, first effect active {_checkFx.gameObject.activeInHierarchy}, " +
                        $"playing {_checkFx.isPlaying}, particles {_checkFx.particleCount}, renderer enabled {r != null && r.enabled}, " +
                        $"material {(r != null && r.sharedMaterial != null ? r.sharedMaterial.name : "none")}, " +
                        $"world scale {_checkFx.transform.lossyScale}.");
        }

        foreach (var p in left) Unmark(p);
        foreach (var fx in MarkFx.Values)
        {
            if (fx == null) continue;
            // 0.9.32 (perf): the ring looked up once per effect (a pooled effect keeps its ring), not by name every frame
            if (!FeetOf.TryGetValue(fx.Pointer, out var feet))
            {
                feet = fx.transform.Find("FeetMotes");
                FeetOf[fx.Pointer] = feet;
            }

            if (feet != null) feet.localRotation = Quaternion.Euler(90f, Time.time * 140f, 0f);
        }

        foreach (var p in entered)
        {
            try
            {
                var fx = TakeFx();
                var e = byPtr[p];
                fx.transform.SetParent(e.transform, false);
                fx.transform.localPosition = new Vector3(0, 1.0f, 0);
                fx.gameObject.SetActive(true);
                fx.Play();
                MarkFx[p] = fx;
                if (_checkFx == null) { _checkFx = fx; _checkAt = Time.realtimeSinceStartup + 1f; }
            }
            catch (Exception ex)
            {
                ModLog.ErrorThrottled("markfx", ex, Time.realtimeSinceStartup);
            }
        }
    }

    /// <summary>Self-test: the slowed enemy with the largest model inside a bubble (name and size), or "none".</summary>
    public static string BiggestSlowed()
    {
        string best = "none";
        float size = 0f;
        if (Enemy.AllEnemies == null) return best;
        foreach (var e in Enemy.AllEnemies)
        {
            if (e == null || !e.gameObject.activeInHierarchy || !IsInAnyBubble(e.transform.position)) continue;
            var root = e.visualsRoot != null ? e.visualsRoot : e.transform;
            foreach (var r in root.GetComponentsInChildren<Renderer>(false))
            {
                if (r == null) continue;
                float s = r.bounds.size.magnitude;
                if (s > size)
                {
                    size = s;
                    best = $"'{e.gameObject.name}' ({s:0.0} m)";
                }
            }
        }

        return best;
    }

    private static float Flat(Enemy e, Vector2 c)
    {
        var p = e.transform.position;
        return (p.x - c.x) * (p.x - c.x) + (p.z - c.y) * (p.z - c.y);
    }

    private static void Unmark(IntPtr p)
    {
        if (!MarkFx.TryGetValue(p, out var fx)) return;
        MarkFx.Remove(p);
        if (fx == null) return; // destroyed together with its enemy
        fx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        fx.gameObject.SetActive(false);
        fx.transform.SetParent(FxHolder(), false);
        FxPool.Push(fx);
    }

    private static Transform FxHolder()
    {
        if (_fxHolder == null)
        {
            _fxHolder = new GameObject("HourglassMage_SlowFxPool");
            UObject.DontDestroyOnLoad(_fxHolder);
        }

        return _fxHolder.transform;
    }

    private static ParticleSystem TakeFx()
    {
        while (FxPool.Count > 0)
        {
            var fx = FxPool.Pop();
            if (fx != null) return fx;
        }

        ModLog.StepOnce("markfx", "LastGrain: first slowed-enemy effect");
        if (VfxBundle.Ready && VfxBundle.Slowed != null)
        {
            try
            {
                var b = VfxBundle.Spawn(VfxBundle.Slowed, FxHolder());
                TintSlowed(b);
                AddFeetMotes(b.transform);
                var ps = b.GetComponent<ParticleSystem>();
                if (ps != null)
                {
                    ModLog.InfoOnce("slowfx-bundle", "Slowed-enemy effect: VFX bundle path.");
                    return ps;
                }

                UObject.Destroy(b);
            }
            catch (Exception ex)
            {
                ModLog.ErrorThrottled("slowfx-bundle", ex, Time.realtimeSinceStartup);
            }
        }

        // sepia-gold grains around the enemy's body, slowly sinking like sand in an hourglass (0.8.0: no more violet)
        var made = Fx.Sand(FxHolder(), "HourglassMage_SlowedSand", 0.6f, 22f, 0.05f, 0.28f, SepiaSand, ParticleSystemShapeType.Sphere, 1.1f);
        var gold = Fx.Sand(made.transform, "Gold", 0.5f, 10f, 0.15f, 0.2f, Fx.Gold, ParticleSystemShapeType.Sphere, 0.9f);
        gold.transform.localRotation = Quaternion.identity;
        // grains frozen in the air above the enemy, as if time stopped mid-fall
        var frozen = Fx.Sand(made.transform, "Frozen", 0.55f, 16f, 0f, 0.18f, Fx.Gold, ParticleSystemShapeType.Sphere, 1.6f, speed: 0.01f);
        frozen.transform.localPosition = new Vector3(0f, 0.9f, 0f);
        frozen.transform.localRotation = Quaternion.identity;
        AddFeetMotes(made.transform);
        return made;
    }

    private static readonly Color SepiaSand = new(0.93f, 0.76f, 0.45f, 1f);

    /// <summary>
    /// 0.8.0 (BrassSepia): six sand motes at the enemy's feet (r 0.4 m), twinkling, carried round by the ring's own
    /// turn (MarkSlowedEnemies spins every "FeetMotes" child). The effect sits 1 m above the enemy's origin, so the
    /// ring goes 0.95 m below it.
    /// </summary>
    private static void AddFeetMotes(Transform fx)
    {
        if (ModConfig.DialStyle.Value != DialStyleMode.BrassSepia) return;
        try
        {
            var ring = Fx.Sand(fx, "FeetMotes", 0.4f, 6f / 1.4f, 0f, 0.12f, SepiaSand, ParticleSystemShapeType.Circle, 1.4f, speed: 0f);
            var sim = ring.main;
            sim.simulationSpace = ParticleSystemSimulationSpace.Local;
            ring.transform.localPosition = new Vector3(0f, -0.95f, 0f);
            var main = ring.main;
            main.maxParticles = 6;
            // the game build has no orbital velocity on particle systems: the ring itself turns (FeetMotesSpin)
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("feet-motes", ex, Time.realtimeSinceStartup);
        }
    }

    /// <summary>The slowed-enemy effect in the dial's palette (BrassSepia: sepia sand and a brass mini dial).</summary>
    private static void TintSlowed(GameObject b)
    {
        if (ModConfig.DialStyle.Value == DialStyleMode.BrassSepia)
        {
            var mini = b.transform.Find("MiniDial");
            if (mini != null)
            {
                var r = mini.GetComponent<MeshRenderer>();
                if (r != null) GameVfx.SetGlow(r.sharedMaterial, new Color(1f, 0.86f, 0.62f, 1f), new Color(0.6f, 0.45f, 0.2f, 1f), 0.5f);
            }

            foreach (var pr in b.GetComponentsInChildren<ParticleSystemRenderer>(true))
            {
                if (pr.sharedMaterial == null) continue;
                var m = new Material(pr.sharedMaterial) { name = "HourglassMage_SlowedSand" };
                m.hideFlags = HideFlags.HideAndDontSave;
                if (m.HasProperty(Props.Id("_BaseColor"))) m.SetColor(Props.Id("_BaseColor"), SepiaSand);
                pr.sharedMaterial = m;
            }

            return;
        }

        var p = DialPalette.Get(ModConfig.DialPalette.Value);
        Color Col(Rgba c, float k = 1f) => new(Mathf.Min(1f, c.R * k), Mathf.Min(1f, c.G * k), Mathf.Min(1f, c.B * k), 1f);
        var dial = b.transform.Find("MiniDial");
        if (dial != null)
        {
            var r = dial.GetComponent<MeshRenderer>();
            if (r != null) GameVfx.SetGlow(r.sharedMaterial, Col(p.RimTint), new Color(p.RimGlow.R, p.RimGlow.G, p.RimGlow.B, 1f), Mathf.Max(0.35f, p.Rim));
        }

        foreach (var pr in b.GetComponentsInChildren<ParticleSystemRenderer>(true))
        {
            if (pr.sharedMaterial == null) continue;
            var m = new Material(pr.sharedMaterial) { name = "HourglassMage_SlowedSand" };
            m.hideFlags = HideFlags.HideAndDontSave;
            if (m.HasProperty(Props.Id("_BaseColor"))) m.SetColor(Props.Id("_BaseColor"), Col(p.Particles, 1.6f));   // alpha-blended sand needs it brighter than the additive glints
            pr.sharedMaterial = m;
        }
    }

    /// <summary>
    /// Fallback chain: the dial from the mod's VFX bundle (0.6.0), else the game-shader dial built in code (0.5.0),
    /// else the painted dial (0.4.1).
    /// </summary>
    private static IGrainVisual NewVisual()
    {
        if (ModConfig.DialStyle.Value == DialStyleMode.Shrine)
        {
            try
            {
                return new ShrineVisual();
            }
            catch (Exception ex)
            {
                ModLog.Error($"Shrine dial failed ({ex.Message}); using the brass dial.");
            }
        }

        if (ModConfig.DialStyle.Value == DialStyleMode.BrassSepia)
        {
            try
            {
                return new BrassDialVisual();
            }
            catch (Exception ex)
            {
                ModLog.Error($"Brass dial failed ({ex.Message}); using the classic dial.");
            }
        }

        bool classic = ModConfig.DialStyle.Value != DialStyleMode.Painted;
        if (classic && VfxBundle.Ready)
        {
            try
            {
                var v = new DialVisual(VfxBundle.Dial!);
                ModLog.InfoOnce("dial-path-bundle", $"Last Grain dial: VFX bundle path (game shader swapped in: {GameVfx.Available}).");
                return v;
            }
            catch (Exception ex)
            {
                ModLog.Error($"Bundle dial failed ({ex.Message}); using the game-shader dial.");
            }
        }

        if (classic && GameVfx.Available)
        {
            try
            {
                var v = new DialVisual();
                ModLog.InfoOnce("dial-path", "Last Grain dial: game shader path (MagicGlow).");
                return v;
            }
            catch (Exception ex)
            {
                ModLog.Error($"Game-shader dial failed ({ex.Message}); using the fallback dial.");
            }
        }

        ModLog.InfoOnce("dial-path-fb", $"Last Grain dial: fallback painted dial (style {ModConfig.DialStyle.Value}, game shader found {GameVfx.Available}).");
        return new ClockVisual();
    }

    private static bool CtrlG()
    {
        var k = Keyboard.current;
        return k != null && (k.leftCtrlKey.isPressed || k.rightCtrlKey.isPressed) && k.gKey.wasPressedThisFrame;
    }
}
