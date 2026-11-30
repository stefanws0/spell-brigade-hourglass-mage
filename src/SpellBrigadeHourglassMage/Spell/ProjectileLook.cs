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
        }
        catch (Exception ex)
        {
            ModLog.Warn($"Borrowed Time: could not patch {Label}: {ex.Message}");
        }
    }

    private static void Postfix(ProjectileSpell __instance, ProjectileController __result, ElementType element)
    {
        if (__result == null || __instance == null) return;
        if (VisualSelfTest.DebugElement is { } forced) element = (ElementType)forced;
        try
        {
            bool ours = __instance.SpellType == Horatios.Host && Horatios.IsHoratio(__instance.OwnerClientId);
            Looks.TryGetValue(__result.Pointer, out var look);
            if (look != null && (look.Gear == null || look.Gear.WasCollected)) look = null;
            if (!ours && look == null) return;
            look ??= Create(__result.gameObject, __result.Pointer);
            look.Ours = ours;
            look.Owner = __instance.OwnerClientId;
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
        float lossy = Mathf.Max(0.0001f, projectile.transform.lossyScale.x);
        holder.transform.localScale = Vector3.one * (size * SpellConfig.BoltVisualScale.Value / 2f / lossy);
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
        if (!look.Gear.gameObject.activeSelf) look.Gear.gameObject.SetActive(true);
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
                    BoltTrail.FollowSpin(tkv.Value.transform.Find("Sparks")?.gameObject, look.Cog.Spin);
            float lossy = Mathf.Max(0.0001f, look.Projectile.transform.lossyScale.x);
            look.Gear.localScale = Vector3.one * (SpellConfig.BoltSize.Value * SpellConfig.BoltVisualScale.Value / 2f / lossy * WoundMath.Squash(Time.time - look.Born));
            look.Gear.localPosition = new Vector3(look.Offset / lossy, 0f, 0f);
        }

        if (dead != null)
            foreach (var k in dead)
                Looks.Remove(k);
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
