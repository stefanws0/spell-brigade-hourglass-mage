namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

/// <summary>
/// 0.9.32 (Stefan, joined client: "acid didn't trigger on chained cogs' mobs"; then "check all elements that have a
/// status"): none of the game's element effects on an enemy are networked. Each is a plain local component, applied by
/// every machine for the hits it simulates. A bolt's hit is simulated everywhere, so its effect shows everywhere; the
/// cogs' own hits (small hits, procs, pops, Chain arrivals, bursts) are dealt on the host alone, so their effects only
/// showed on the host, and a mob only the cogs ever hit looked untouched on a client.
///
/// The host now forwards what those hits apply (a prefix while the mod is paying) and the client shows it on its copy:
/// <list type="bullet">
/// <item>Acid: poison and weaken, through the handler (no damage of its own).</item>
/// <item>Ice: chill and freeze, through the handler (a slow and a freeze stack; the enemy's movement is the host's).</item>
/// <item>Fire: the burn's look only (FireVisualizer, stopped when the host's burn would end): the handler runs its own
/// damage ticks.</item>
/// <item>Dark: the corruption's look only (CorruptionVisualizer factor, kept up to date while it decays, and its hit
/// flash): the handler would turn the client's copy against other enemies. A corrupting kill is networked already.</item>
/// <item>Lightning: the hit flash on each struck enemy (the bounce lines and their damage stay the host's).</item>
/// </list>
/// Combos call the same handlers, so they are covered; their extras (splash, knockback, double strike) deal damage or
/// move enemies (host-synced) and are left alone.
/// </summary>
internal static class ProcSync
{
    private static bool _applying;
    private static int _sent, _shown;
    private static readonly HashSet<ProcKind> Installed = new();

    public static void Install(Harmony harmony)
    {
        Patch(harmony, typeof(AcidEffectHandler), nameof(AcidEffectHandler.Poison), new[] { typeof(float), typeof(float) }, nameof(PoisonPrefix), "Acid poison");
        Patch(harmony, typeof(AcidEffectHandler), nameof(AcidEffectHandler.Weaken), new[] { typeof(float), typeof(float) }, nameof(WeakenPrefix), "Acid weaken");
        Patch(harmony, typeof(IceEffectHandler), nameof(IceEffectHandler.ApplyChill), new[] { typeof(float), typeof(float) }, nameof(ChillPrefix), "Ice chill");
        Patch(harmony, typeof(IceEffectHandler), nameof(IceEffectHandler.Freeze), new[] { typeof(float), typeof(float) }, nameof(FreezePrefix), "Ice freeze");
        Patch(harmony, typeof(FireEffectHandler), nameof(FireEffectHandler.Burn), new[] { typeof(FireEffectConfig) }, nameof(BurnPrefix), "Fire burn");
        Patch(harmony, typeof(CorruptionVisualizer), nameof(CorruptionVisualizer.ShowCorruptionFactor), new[] { typeof(float), typeof(CorruptionState) }, nameof(CorruptionPrefix), "Dark corruption");
        Patch(harmony, typeof(CorruptionVisualizer), nameof(CorruptionVisualizer.PlayHitEffect), new[] { typeof(ElementType) }, nameof(DarkHitPrefix), "Dark hit");
        Patch(harmony, typeof(LightningEffectHandler), nameof(LightningEffectHandler.PlayHitEffect), new[] { typeof(ElementType) }, nameof(LightningHitPrefix), "Lightning hit");
        Patch(harmony, typeof(ElementEffectExecutor), nameof(ElementEffectExecutor.Execute), new[] { typeof(float), typeof(DamageInfo), typeof(HealthContainer) }, nameof(ExecutePrefix), "Earth and Air (Elements mod)");
    }

    private static void Patch(Harmony harmony, Type type, string method, Type[] args, string prefix, string what)
    {
        string label = $"{type.Name}.{method}";
        try
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            var m = type.GetMethod(method, flags, null, args, null);
            if (m == null || !NativeCode.CanPatch(m, label, out var why))
            {
                ModLog.Warn($"Borrowed Time: not patching {label}; clients won't see the cogs' {what}.");
                return;
            }

            harmony.Patch(m, prefix: new HarmonyMethod(AccessTools.Method(typeof(ProcSync), prefix)));
            ModLog.Info($"Borrowed Time: cogs' {what} for clients via {label} ({why}).");
        }
        catch (Exception ex)
        {
            ModLog.Warn($"Borrowed Time: could not patch {label} ({ex.Message}); clients won't see the cogs' {what}.");
        }
    }

    // ------------------------------------------------------------------ host (Harmony binds by name)

    private static bool ModHit => WoundSystem.Paying || DotGuard.Active;

    private static void PoisonPrefix(AcidEffectHandler __instance, float duration, float resistanceReduction) =>
        Forward(__instance, ProcKind.AcidPoison, 6, duration, resistanceReduction);

    private static void WeakenPrefix(AcidEffectHandler __instance, float duration, float weakenAmount) =>
        Forward(__instance, ProcKind.AcidWeaken, 6, duration, weakenAmount);

    private static void ChillPrefix(IceEffectHandler __instance, float duration, float chillAmount) =>
        Forward(__instance, ProcKind.IceChill, 2, duration, chillAmount);

    private static void FreezePrefix(IceEffectHandler __instance, float duration, float postFreezeImmunityDuration) =>
        Forward(__instance, ProcKind.IceFreeze, 2, duration, postFreezeImmunityDuration);

    private static void BurnPrefix(FireEffectHandler __instance, FireEffectConfig config)
    {
        if (config == null) return;
        Forward(__instance, ProcKind.FireBurn, (ushort)(int)config.Theme, config.NumberOfBurns * config.SecondsBetweenBurns, 0f);
    }

    /// <summary>Dark: the look's factor, on a mod hit and then while it changes (it decays outside any hit).</summary>
    private static void CorruptionPrefix(CorruptionVisualizer __instance, float factor, CorruptionState corruptionState)
    {
        if (_applying || __instance == null || !WoundSystem.IsHost || !CogSync.HasClients) return;
        var key = __instance.Pointer;
        bool tracked = DarkSent.TryGetValue(key, out var last);
        if (!tracked && !ModHit) return;
        if (!DarkRules.Send(tracked, last.Factor, last.State, factor, (int)corruptionState)) return;
        if (factor <= 0f) DarkSent.Remove(key);
        else
        {
            if (DarkSent.Count > 2000) DarkSent.Clear();
            DarkSent[key] = (factor, (int)corruptionState);
        }

        Forward(__instance, ProcKind.DarkFactor, (ushort)(int)corruptionState, factor, 0f, always: true);
    }

    private static readonly Dictionary<IntPtr, (float Factor, int State)> DarkSent = new();

    private static void DarkHitPrefix(CorruptionVisualizer __instance, ElementType elementType) =>
        Forward(__instance, ProcKind.DarkHit, (ushort)(int)elementType, 1f, 0f);

    private static void LightningHitPrefix(LightningEffectHandler __instance, ElementType element) =>
        Forward(__instance, ProcKind.LightningHit, (ushort)(int)element, 1f, 0f);

    /// <summary>
    /// 0.9.32 (Elements 0.6.47's look-only API): the host's Earth burst or Air lift from the cogs' hits (the Elements mod
    /// runs its own on the host from this same call); at most one per enemy per 0.5 s, as the host's own procs.
    /// </summary>
    private static void ExecutePrefix(ElementEffectExecutor __instance, DamageInfo damageInfo)
    {
        if (_applying || __instance == null || damageInfo == null || !ProcRules.Forward(WoundSystem.IsHost, CogSync.HasClients, ModHit)) return;
        int el = (int)damageInfo.Element;
        bool earth = ModPairs.HasEarth(el), air = ModPairs.HasAir(el);
        if (!earth && !air) return;
        try
        {
            var enemy = __instance.GetComponentInParent<Enemy>();
            if (enemy == null) return;
            ulong id = CogSync.NetId(enemy);
            float now = Time.time;
            if (earth && ElementCooldown.Allow(id, (byte)ProcKind.EarthBurst, now, 0.5f)) Forward(__instance, ProcKind.EarthBurst, (ushort)el, 1f, 0f);
            if (air && ElementCooldown.Allow(id, (byte)ProcKind.AirLift, now, 0.5f)) Forward(__instance, ProcKind.AirLift, (ushort)el, AirStrength, 0f);
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-proc-earth", ex, Time.realtimeSinceStartup, 30f);
        }
    }

    private static readonly ProcCooldown ElementCooldown = new();

    /// <summary>The Air lift's strength the host is using now (TickProcs' small hop sets it around its call; 1 = a full lift).</summary>
    public static float AirStrength = 1f;

    private static void Forward(Component h, ProcKind kind, ushort element, float x, float amount, bool always = false)
    {
        if (_applying || h == null || !ProcRules.Forward(WoundSystem.IsHost, CogSync.HasClients, always || ModHit)) return;
        try
        {
            var enemy = h.GetComponentInParent<Enemy>();
            if (enemy == null) return;
            CogSync.HostProc(CogSync.NetId(enemy), (byte)kind, element, x, amount);
            if (Installed.Add(kind)) ModLog.Info($"Borrowed Time: first cog {kind} sent to clients.");
            _sent++;
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-proc-send", ex, Time.realtimeSinceStartup, 30f);
        }
    }

    // ------------------------------------------------------------------ client

    private static readonly HashSet<ProcKind> ShownKinds = new();
    private static readonly Dictionary<IntPtr, (FireVisualizer V, FireEffectHandler? H, float StopAt)> Burning = new();

    /// <summary>The client: the host's effect on this game's copy of the enemy (look only; health stays the host's).</summary>
    public static void Show(CogEvent e, Transform? enemy)
    {
        if (enemy == null) return;
        var kind = (ProcKind)e.Flags;
        try
        {
            _applying = true;
            try
            {
                if (!Apply(kind, e, enemy)) return;
            }
            finally
            {
                _applying = false;
            }

            _shown++;
            if (ShownKinds.Add(kind)) ModLog.Info($"Borrowed Time: first cog {kind} from the host shown.");
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-proc-show", ex, Time.realtimeSinceStartup, 30f);
        }
    }

    private static bool Apply(ProcKind kind, CogEvent e, Transform enemy)
    {
        switch (kind)
        {
            case ProcKind.AcidPoison:
            case ProcKind.AcidWeaken:
            {
                var h = enemy.GetComponentInChildren<AcidEffectHandler>();
                if (h == null || !(e.X > 0f)) return false;
                if (kind == ProcKind.AcidWeaken) h.Weaken(e.X, e.Radius);
                else h.Poison(e.X, e.Radius);
                return true;
            }
            case ProcKind.IceChill:
            case ProcKind.IceFreeze:
            {
                var h = enemy.GetComponentInChildren<IceEffectHandler>();
                if (h == null || !(e.X > 0f)) return false;
                if (kind == ProcKind.IceFreeze) h.Freeze(e.X, e.Radius);
                else h.ApplyChill(e.X, e.Radius);
                return true;
            }
            case ProcKind.FireBurn:
            {
                var h = enemy.GetComponentInChildren<FireEffectHandler>();
                var v = h != null ? h.fireVisualizer : enemy.GetComponentInChildren<FireVisualizer>();
                if (v == null || !(e.X > 0f)) return false;
                v.PlayEffect((FireTheme)e.Element);
                float stop = Time.time + e.X;
                if (Burning.TryGetValue(v.Pointer, out var b) && b.StopAt > stop) stop = b.StopAt;
                Burning[v.Pointer] = (v, h, stop);
                return true;
            }
            case ProcKind.DarkFactor:
            {
                var v = enemy.GetComponentInChildren<CorruptionVisualizer>();
                if (v == null) return false;
                v.ShowCorruptionFactor(Mathf.Clamp01(e.X), (CorruptionState)e.Element);
                return true;
            }
            case ProcKind.DarkHit:
            {
                var v = enemy.GetComponentInChildren<CorruptionVisualizer>();
                if (v == null) return false;
                v.PlayHitEffect((ElementType)e.Element);
                return true;
            }
            case ProcKind.EarthBurst:
                return ElementsVisualsApi.ShowEarth(enemy.gameObject);
            case ProcKind.AirLift:
                return ElementsVisualsApi.ShowAir(enemy.gameObject, e.X > 0f ? e.X : 1f);
            case ProcKind.LightningHit:
            {
                var h = enemy.GetComponentInChildren<LightningEffectHandler>();
                if (h == null) return false;
                h.PlayHitEffect((ElementType)e.Element);
                return true;
            }
            default:
                return false;
        }
    }

    /// <summary>The client, once a frame: the forwarded burns' looks end when the host's burn would.</summary>
    public static void Tick(float now)
    {
        if (Burning.Count == 0) return;
        List<IntPtr>? done = null;
        foreach (var kv in Burning)
            if (now >= kv.Value.StopAt)
                (done ??= new List<IntPtr>()).Add(kv.Key);
        if (done == null) return;
        foreach (var k in done)
        {
            var (v, h, _) = Burning[k];
            Burning.Remove(k);
            try
            {
                // a burn of this machine's own (a bolt's) still running keeps its look: the game stops it itself
                if (v == null || h != null && now < h.nextTickTime + h.secondsBetweenTicks) continue;
                v.StopEffect();
            }
            catch (Exception ex)
            {
                ModLog.ErrorThrottled("bt-proc-burn", ex, Time.realtimeSinceStartup, 30f);
            }
        }
    }

    public static void Clear() => Burning.Clear();
}

/// <summary>
/// 0.9.32: the Elements mod's look-only API (0.6.47+: SpellBrigadeElements.ElementsVisuals.ShowEarth / ShowAir), by
/// reflection (a soft dependency: without it, or with an older Elements, nothing is shown and it is logged once).
/// </summary>
internal static class ElementsVisualsApi
{
    private static bool _looked;
    private static MethodInfo? _earth, _air;

    private static void Look()
    {
        if (_looked) return;
        _looked = true;
        try
        {
            var t = Type.GetType("SpellBrigadeElements.ElementsVisuals, SpellBrigadeElements");
            _earth = t?.GetMethod("ShowEarth", new[] { typeof(GameObject), typeof(float) });
            _air = t?.GetMethod("ShowAir", new[] { typeof(GameObject), typeof(float) });
        }
        catch (Exception ex)
        {
            ModLog.Warn($"Borrowed Time: the Elements mod's visuals API isn't reachable ({ex.Message}).");
        }

        ModLog.Info(_earth != null && _air != null
            ? "Borrowed Time: clients show the cogs' Earth and Air through the Elements mod's ElementsVisuals."
            : "Borrowed Time: no Elements ElementsVisuals (Elements older than 0.6.47, or not loaded): clients don't see the cogs' Earth and Air.");
    }

    public static bool ShowEarth(GameObject enemy) => Call(enemy, 0f, true);

    public static bool ShowAir(GameObject enemy, float strength) => Call(enemy, strength, false);

    private static bool Call(GameObject enemy, float value, bool earth)
    {
        Look();
        var method = earth ? _earth : _air;
        if (method == null || enemy == null) return false;
        try
        {
            return method.Invoke(null, new object[] { enemy, value }) is true;
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-elements-visuals", ex, Time.realtimeSinceStartup, 30f);
            return false;
        }
    }
}
