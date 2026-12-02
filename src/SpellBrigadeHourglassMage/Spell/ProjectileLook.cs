namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SpellBrigadeHourglassMage.Game;
using UnityEngine;
using UnityEngine.VFX;

/// <summary>
/// Borrowed Time's bolt is a spinning painted gold cogwheel. A postfix on
/// <c>ProjectileSpell.GetProjectileInstance(Vector3, ElementType)</c> (where the host spell takes a projectile from
/// its pool) marks every projectile a Horatio fires: all of the Orb's own visuals on it (mesh renderers, particle
/// renderers, VFX graphs) are hidden, and a procedural cogwheel (<see cref="Shapes.Gear"/>) painted with the Sawblade's own
/// gold material (solid and lit like every vanilla projectile core; UVs from <see cref="Shapes.GearUv"/>) is shown in their place. The game's trail renderers stay. Because the projectile's
/// own setup can switch its visuals back on after we got it, <see cref="Tick"/> hides them again every frame while the
/// bolt is ours. A pooled projectile that later goes to another player's Orb gets its visuals back.
/// 0.7.0 drew the gear with the Orb's glow material at 1.2 m, which just looked like the Orb again.
/// </summary>
internal static class ProjectileLook
{
    private const string Label = "ProjectileSpell.GetProjectileInstance(Vector3, ElementType)";
    private const string GearName = "HourglassMage_Gear";

    private sealed class Look
    {
        public GameObject Projectile = null!;
        public Transform Gear = null!;
        public readonly List<Renderer> Renderers = new();
        public readonly List<Behaviour> Effects = new();
        public bool Ours;
        public float Spin;
        public float Born;
        public readonly Dictionary<int, GameObject> Trails = new(); // the vanilla Sawblade trail per element (BoltTrail)
        public CogVisual Cog = null!; // 0.9.17: the same cog as the stuck one
        public float Offset; // 0.9.20: a volley's bolts drawn a little to the side of each other
        public int Element = -1;
        public bool ClearTrail;
        public ulong Owner; // a pooled bolt: clear its trail again once the game has placed it
        public bool Split; // 0.9.28: set up by the game without a cast of ours (a Split red's child bolt)
        public int CastFrame = -1;
    }

    private static readonly Dictionary<IntPtr, Look> Looks = new();
    private static int _logged;

    public static void Install(Harmony harmony)
    {
        try
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            var method = typeof(ProjectileSpell).GetMethod(nameof(ProjectileSpell.GetProjectileInstance), flags, null,
                new[] { typeof(Vector3), typeof(ElementType) }, null);
            if (method == null || !NativeCode.CanPatch(method, Label, out var why))
            {
                ModLog.Warn($"Borrowed Time: not patching {Label}; bolts keep the host spell's look.");
                return;
            }

            harmony.Patch(method, postfix: new HarmonyMethod(AccessTools.Method(typeof(ProjectileLook), nameof(Postfix))));
            ModLog.Step($"Borrowed Time: patched {Label} ({why})");
            InstallSetup(harmony, flags);
            InstallHoming(harmony, flags);
        }
        catch (Exception ex)
        {
            ModLog.Warn($"Borrowed Time: could not patch {Label}: {ex.Message}");
        }
    }

    /// <summary>
    /// 0.9.28 (Stefan: Reginald's orbs among the cogs with the Split red): the Split red's child bolts come from
    /// ProjectileController.SpawnSplittedProjectile, which takes them from the pool through ProjectileController's own
    /// GetProjectileInstance, not ProjectileSpell's, so the cast hook never saw them: a fresh one kept the Orb's look, and
    /// a pooled one kept whatever look it had last (a vanilla Orb's split could even fly as a cog). ProjectileController.Setup
    /// runs for every projectile (cast, split, burst, turret, book) once it has its cast config: the look is settled there
    /// for all of them, from the config's spell and owner.
    /// </summary>
    private static void InstallSetup(Harmony harmony, BindingFlags flags)
    {
        const string label = "ProjectileController.Setup(int, ProjectileConfigAtCastTime)";
        try
        {
            var m = typeof(ProjectileController).GetMethod(nameof(ProjectileController.Setup), flags, null,
                new[] { typeof(int), typeof(ProjectileConfigAtCastTime) }, null);
            if (m == null || !NativeCode.CanPatch(m, label, out var why))
            {
                ModLog.Warn($"Borrowed Time: not patching {label}; split bolts may keep the Orb's look.");
                return;
            }

            harmony.Patch(m, postfix: new HarmonyMethod(AccessTools.Method(typeof(ProjectileLook), nameof(SetupPostfix))));
            ModLog.Info($"Borrowed Time: look hook on {label} ({why}): split and pooled bolts get the right look.");
        }
        catch (Exception ex)
        {
            ModLog.Warn($"Borrowed Time: could not patch {label}: {ex.Message}; split bolts may keep the Orb's look.");
        }
    }

    public static int SplitCogs, Restored, TinyHidden;

    /// <summary>0.9.29: the spell ids of our split bolts' hits (each split gets a new id from the game).</summary>
    /// <summary>0.9.29 option (Wound.SplitHoming): a Split child of Horatio's bolt turns to a free enemy near its own direction.</summary>
    private static void InstallHoming(Harmony harmony, BindingFlags flags)
    {
        const string label = "ProjectileController.SpawnSplittedProjectile(float)";
        try
        {
            var m = typeof(ProjectileController).GetMethod("SpawnSplittedProjectile", flags, null, new[] { typeof(float) }, null);
            if (m == null || !NativeCode.CanPatch(m, label, out var why))
            {
                ModLog.Warn($"Borrowed Time: not patching {label}; split homing unavailable.");
                return;
            }

            harmony.Patch(m, prefix: new HarmonyMethod(AccessTools.Method(typeof(ProjectileLook), nameof(HomingPrefix))));
            ModLog.Info($"Borrowed Time: split homing hook on {label} ({why}).");
        }
        catch (Exception ex)
        {
            ModLog.Warn($"Borrowed Time: could not patch {label}: {ex.Message}; split homing unavailable.");
        }
    }

    private static readonly HashSet<long> HomingTaken = new();
    private static int _homingFrame = -1, _homingLogs;
    public static int HomingTurned;

    // Harmony binds by name: SpawnSplittedProjectile(float angle)
    private static void HomingPrefix(ProjectileController __instance, ref float angle)
    {
        if (!SpellBrigadeHourglassMage.Spell.SpellConfig.SplitHoming.Value || __instance == null) return;
        try
        {
            if (!Looks.TryGetValue(__instance.Pointer, out var look) || !look.Ours) return;
            if (_homingFrame != Time.frameCount)
            {
                _homingFrame = Time.frameCount;
                HomingTaken.Clear(); // siblings of one split (same frame) go to different enemies
            }

            var tr = __instance.transform;
            var at = tr.position;
            var free = WoundSystem.FreeTargets(at, 12f, HomingTaken);
            var pts = new List<(float X, float Z)>(free.Count);
            foreach (var f in free) pts.Add((f.X, f.Z));
            var a = SplitHoming.Angle(tr.forward.x, tr.forward.z, at.x, at.z, angle, pts);
            if (a == null) return;
            foreach (var f in free)
                if (Math.Abs(SplitHoming.Wrap(SplitHoming.Yaw(f.X - at.x, f.Z - at.z) - SplitHoming.Yaw(tr.forward.x, tr.forward.z) - a.Value)) < 0.01f)
                {
                    HomingTaken.Add(f.Key);
                    break;
                }

            if (_homingLogs++ < 4) ModLog.Info(FormattableString.Invariant($"Borrowed Time: split child turned from {angle:0} to {a.Value:0} degrees (a free enemy)."));
            angle = a.Value;
            HomingTurned++;
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-split-homing", ex, Time.unscaledTime, 30f);
        }
    }

    public static readonly RecentIds SplitIds = new(4096);
    private static int _loggedTiny;

    private static void SetupPostfix(ProjectileController __instance, ProjectileConfigAtCastTime projectileConfigAtCastTime)
    {
        if (__instance == null || projectileConfigAtCastTime == null) return;
        try
        {
            var cfg = projectileConfigAtCastTime;
            var info = cfg.DamageInfo;
            ulong owner = info != null ? info.OwnerClientId : __instance.OwnerClientId;
            Looks.TryGetValue(__instance.Pointer, out var look);
            if (look != null && (look.Gear == null || look.Gear.WasCollected)) look = null;
            var act = LookRules.Decide(cfg.SpellType == Horatios.Host, Horatios.IsHoratio(owner), look != null && look.Ours);
            if (act == LookRules.Action.Leave) return;
            if (act == LookRules.Action.Restore)
            {
                look!.Ours = false;
                look.Split = false;
                Restore(look);
                if (Restored++ < 3) ModLog.Info($"Borrowed Time: a pooled cog bolt went to another spell or player ({cfg.SpellType}); its own look is back.");
                return;
            }

            // ours: the cast hook already dressed a cast's own bolts this frame (only resize them: Setup just set their
            // scale); anything else is a split (or another path)
            if (look != null && look.Ours && look.CastFrame == Time.frameCount)
            {
                Rescale(look);
                return;
            }
            var element = info != null ? info.Element : ElementType.None;
            if (VisualSelfTest.DebugElement is { } forced) element = (ElementType)forced;
            look ??= Create(__instance.gameObject, __instance.Pointer);
            look.Ours = true;
            look.Split = true;
            look.Owner = owner;
            if (info != null) SplitIds.Remember(info.SpellId.ToString());
            look.Born = Time.time;
            look.Offset = 0f;
            look.ClearTrail = true;
            Colour(look, element);
            BoltTrail.Show(look.Projectile.transform, element, ElementColorsGame.For(element), look.Trails);
            Hide(look);
            Rescale(look);
            if (SplitCogs++ < 3) ModLog.Info($"Borrowed Time: a split bolt of client {owner} dressed as a cog ({element}).");
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-look-setup", ex, Time.unscaledTime, 30f);
        }
    }

    /// <summary>Self-test: our flying split bolts, all our flying bolts, and ours whose Orb visuals still show (should be 0).</summary>
    public static (int Splits, int Ours, int Leaks) DebugCounts()
    {
        int splits = 0, ours = 0, leaks = 0;
        foreach (var look in Looks.Values)
        {
            if (look.Projectile == null || look.Projectile.WasCollected || !look.Projectile.activeInHierarchy) continue;
            if (!look.Ours) continue;
            ours++;
            if (look.Split) splits++;
            foreach (var r in look.Renderers)
                if (r != null && r.enabled)
                {
                    leaks++;
                    break;
                }
        }

        return (splits, ours, leaks);
    }

    /// <summary>Self-test: the youngest flying split bolt of ours (null: none).</summary>
    public static Transform? DebugSplitBolt()
    {
        Transform? best = null;
        float born = float.MinValue;
        foreach (var look in Looks.Values)
            if (look.Ours && look.Split && look.Projectile != null && !look.Projectile.WasCollected && look.Projectile.activeInHierarchy && look.Born > born)
            {
                born = look.Born;
                best = look.Gear;
            }

        return best;
    }

    private static void Postfix(ProjectileSpell __instance, ProjectileController __result, ElementType element)
    {
        if (__result == null || __instance == null) return;
        if (VisualSelfTest.DebugElement is { } forced) element = (ElementType)forced;
        try
        {
            Looks.TryGetValue(__result.Pointer, out var look);
            if (look != null && (look.Gear == null || look.Gear.WasCollected)) look = null;
            var act = LookRules.Decide(__instance.SpellType == Horatios.Host, Horatios.IsHoratio(__instance.OwnerClientId), look != null && look.Ours);
            bool ours = act == LookRules.Action.MakeCog;
            if (act == LookRules.Action.Leave && look == null) return;
            look ??= Create(__result.gameObject, __result.Pointer);
            look.Ours = ours;
            look.Owner = __instance.OwnerClientId;
            look.Split = false;
            look.CastFrame = ours ? Time.frameCount : -1;
            if (ours)
            {
                look.Born = Time.time; // launch squash
                Colour(look, element);
                look.ClearTrail = true;
                // Haste: one throw at a teammate per cast (a Burst's several bolts count once)
                // 0.9.20 (review: a volley stacked into one gold blob): each bolt of a cast is drawn a little to the side
                // (alternating 0, +0.2, -0.2, +0.4 m) and a quarter-tooth further round, so the cogs read as separate
                // (their hitboxes and paths don't change)
                bool newCast = Time.time - LastCastAt(look.Owner) > 0.05f;
                int idx = newCast ? 0 : (Volley.TryGetValue(look.Owner, out var vi) ? vi + 1 : 1);
                Volley[look.Owner] = idx;
                look.Offset = idx == 0 ? 0f : (idx % 2 == 1 ? 1f : -1f) * 0.2f * ((idx + 1) / 2);
                look.Spin = idx * 37f;
                if (Time.time - LastCastAt(look.Owner) > 0.5f)
                {
                    Casts[look.Owner] = Time.time;
                    WoundUpgrades.OnCast(look.Owner, __instance.transform.position, element, ElementColorsGame.For(element));
                }
                BoltTrail.Show(look.Projectile.transform, element, ElementColorsGame.For(element), look.Trails);
            }

            if (ours) Hide(look);
            else Restore(look);
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-look", ex, Time.unscaledTime, 30f);
        }
    }

    private static readonly Dictionary<ulong, float> Casts = new();
    private static readonly Dictionary<ulong, int> Volley = new();

    private static float LastCastAt(ulong owner) => Casts.TryGetValue(owner, out var t) ? t : -10f;

    /// <summary>
    /// 0.9.22 co-op: from a bolt's hit. When no cast of <paramref name="owner"/> was seen in the last 2 s (a client's
    /// Horatio whose bolt the host never saw leave), starts one here: a new visited set, the +1 cog, Haste. From the
    /// thrower's position when known, else the hit.
    /// </summary>
    public static void CastFromHit(ulong owner, Vector3 hitAt, ElementType element)
    {
        float? last = Casts.TryGetValue(owner, out var t) ? t : null;
        if (!CoopRules.CastFromHit(last, Time.time, 2f)) return;
        Casts[owner] = Time.time;
        var from = hitAt;
        var mgr = GameplayPlayerManager.Instance;
        if (mgr?.AlivePlayers != null)
            foreach (var p in mgr.AlivePlayers)
                if (p != null && p.OwnerClientId == owner)
                    from = p.transform.position;
        if (_loggedHitCasts++ < 3) ModLog.Info($"Borrowed Time: cast of client {owner} started from its bolt's hit (its launch wasn't seen here).");
        WoundUpgrades.OnCast(owner, from, element, ElementColorsGame.For(element));
    }

    private static int _loggedHitCasts;

    /// <summary>Self-test: the spin angle of the youngest flying bolt of ours (degrees), or -1.</summary>
    public static float DebugSpin()
    {
        float best = -1f, born = float.MinValue;
        foreach (var look in Looks.Values)
            if (look.Ours && look.Projectile != null && !look.Projectile.WasCollected && look.Projectile.activeInHierarchy && look.Born > born)
            {
                born = look.Born;
                best = look.Spin;
            }

        return best;
    }

    /// <summary>True while one of our bolts is flying and between <paramref name="min"/> and <paramref name="max"/> s old.</summary>
    public static bool BoltInFlight(float min, float max)
    {
        float now = Time.time;
        foreach (var look in Looks.Values)
            if (look.Ours && look.Projectile != null && !look.Projectile.WasCollected && look.Projectile.activeInHierarchy &&
                now - look.Born >= min && now - look.Born <= max)
                return true;
        return false;
    }

    private static Look Create(GameObject projectile, IntPtr key)
    {
        var look = new Look { Projectile = projectile };
        foreach (var r in projectile.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null || r.TryCast<TrailRenderer>() != null) continue; // trails stay: the game's own streak
            look.Renderers.Add(r);
        }

        try
        {
            foreach (var v in projectile.GetComponentsInChildren<VisualEffect>(true))
                if (v != null)
                    look.Effects.Add(v);
        }
        catch (Exception ex)
        {
            ModLog.WarnOnce("bt-vfx", $"Borrowed Time: couldn't look for VFX graphs on the bolt ({ex.Message}).");
        }

        // the cog: 0.9.17 the shared CogVisual (the stuck cog's too), flat and still; only its body spins
        var holder = new GameObject(GearName);
        holder.transform.SetParent(projectile.transform, false);
        float size = SpellConfig.BoltSize.Value;
        var first = GearScale.Local(size * SpellConfig.BoltVisualScale.Value / 2f, projectile.transform.lossyScale.x);
        holder.transform.localScale = Vector3.one * (first ?? 0f);
        if (first == null) holder.SetActive(false);
        look.Cog = new CogVisual(holder.transform, "Cog");
        look.Gear = holder.transform;
        Looks[key] = look;
        if (_logged++ < 3)
        {
            var names = new List<string>();
            foreach (var r in look.Renderers) names.Add($"{r.gameObject.name}:{r.GetIl2CppType().Name}");
            ModLog.Info(FormattableString.Invariant(
                $"Borrowed Time: cogwheel bolt on '{projectile.name}' ({size:0.##} m); hiding {look.Renderers.Count} renderer(s) [{string.Join(", ", names)}] and {look.Effects.Count} VFX graph(s)."));
        }

        return look;
    }

    private static void Hide(Look look)
    {
        foreach (var r in look.Renderers)
            if (r != null && r.enabled)
                r.enabled = false;
        foreach (var e in look.Effects)
            if (e != null && e.enabled)
                e.enabled = false;
    }

    private static void Restore(Look look)
    {
        foreach (var r in look.Renderers)
            if (r != null)
                r.enabled = true;
        foreach (var e in look.Effects)
            if (e != null)
                e.enabled = true;
        look.Gear.gameObject.SetActive(false);
        BoltTrail.Hide(look.Trails);
    }

    /// <summary>
    /// Every frame: keeps the Orb's visuals off on our bolts and spins the gears (flat to the ground, turning about the
    /// vertical axis like a thrown sawblade, 2 turns a second).
    /// </summary>
    public static void Tick(float dt)
    {
        if (Looks.Count == 0) return;
        List<IntPtr>? dead = null;
        foreach (var kv in Looks)
        {
            var look = kv.Value;
            if (look.Projectile == null || look.Projectile.WasCollected || look.Gear == null || look.Gear.WasCollected)
            {
                (dead ??= new List<IntPtr>()).Add(kv.Key);
                continue;
            }

            if (!look.Ours || !look.Projectile.activeInHierarchy) continue;
            Hide(look);
            if (look.ClearTrail)
            {
                // GetProjectileInstance runs before the game moves the pooled bolt to its new start: clear once more
                // after that, so no streak runs from where it flew last
                look.ClearTrail = false;
                BoltTrail.Clear(look.Trails);
            }
            // 0.9.18 spin check (thrown -8.3 deg/step clockwise, stuck +10.7 counter-clockwise; Stefan: thrown = stuck):
            // the thrown cog turns the stuck cog's way, counter-clockwise on screen
            look.Spin = (look.Spin - SpellConfig.BoltSpin.Value * dt) % 360f;
            // flat to the ground like the flying Sawblade; the body turns inside it (CogVisual), the core and swirl stay
            look.Gear.rotation = Quaternion.Euler(90f, 0f, 0f);
            look.Cog.Tick(0f, Time.time, look.Spin);
            // the sparks turn with the cog (their object follows the spinning body; they simulate in its space)
            foreach (var tkv in look.Trails)
                if (tkv.Value != null && tkv.Value.activeSelf)
                    BoltTrail.FollowSpin(SparksOf(tkv.Value), look.Cog.Spin);
            Rescale(look);
        }

        if (dead != null)
            foreach (var k in dead)
                Looks.Remove(k);
    }

    private static readonly Dictionary<IntPtr, GameObject?> Sparks = new();

    /// <summary>0.9.32 (perf): a trail holder's "Sparks" child, looked up once (not by name every frame).</summary>
    private static GameObject? SparksOf(GameObject holder)
    {
        if (Sparks.TryGetValue(holder.Pointer, out var s) && (ReferenceEquals(s, null) || s != null)) return s; // none, or still alive
        if (Sparks.Count > 2000) Sparks.Clear();
        s = holder.transform.Find("Sparks")?.gameObject;
        Sparks[holder.Pointer] = s;
        return s;
    }

    /// <summary>
    /// 0.9.28: the cog's size under its projectile (<see cref="GearScale"/>): hidden while the projectile is shrunk near 0
    /// (dying, or pooled and not yet set up), never blown up to make up for it.
    /// </summary>
    private static void Rescale(Look look)
    {
        float lossy = look.Projectile.transform.lossyScale.x;
        float world = SpellConfig.BoltSize.Value * SpellConfig.BoltVisualScale.Value / 2f * WoundMath.Squash(Time.time - look.Born);
        var local = GearScale.Local(world, lossy);
        if (local == null)
        {
            if (look.Gear.gameObject.activeSelf)
            {
                look.Gear.gameObject.SetActive(false);
                TinyHidden++;
                if (_loggedTiny++ < 5)
                    ModLog.Info(FormattableString.Invariant(
                        $"Borrowed Time: bolt '{look.Projectile.name}' at scale {lossy:0.#####}: cog hidden (0.9.27 drew it x{world / Mathf.Max(0.0001f, lossy):0.#} of its size)."));
            }

            return;
        }

        if (!look.Gear.gameObject.activeSelf) look.Gear.gameObject.SetActive(true);
        look.Gear.localScale = Vector3.one * local.Value;
        look.Gear.localPosition = new Vector3(look.Offset / lossy, 0f, 0f);
    }

    /// <summary>0.9.28: after every Update (the game sets bolts up and rescales them in its own Update): our bolts' cogs resized once more before the frame is drawn.</summary>
    public static void LateFix()
    {
        foreach (var look in Looks.Values)
            if (look.Ours && look.Projectile != null && !look.Projectile.WasCollected && look.Projectile.activeInHierarchy &&
                look.Gear != null && !look.Gear.WasCollected)
                Rescale(look);
    }

    /// <summary>The cast's element on the cog (CogVisual: its vanilla Sawblade core and swirl, its tooth-tip edge).</summary>
    private static void Colour(Look look, ElementType element)
    {
        if (look.Element == (int)element) return;
        look.Element = (int)element;
        look.Cog.SetElement(element, ElementColorsGame.For(element));
    }

    /// <summary>Self-test: the youngest flying bolt of ours with this element, between min and max s old (null: none).</summary>
    public static Transform? BoltOf(int element, float min, float max)
    {
        float now = Time.time;
        Transform? best = null;
        float born = float.MinValue;
        foreach (var look in Looks.Values)
            if (look.Ours && look.Element == element && look.Projectile != null && !look.Projectile.WasCollected &&
                look.Projectile.activeInHierarchy && now - look.Born >= min && now - look.Born <= max && look.Born > born)
            {
                born = look.Born;
                best = look.Gear;
            }

        return best;
    }
}
