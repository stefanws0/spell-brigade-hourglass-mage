namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

/// <summary>
/// 0.9.32 (Stefan, joined client: "acid didn't trigger on chained cogs' mobs"): the game's element effects
/// (AcidEffectHandler, ...) are plain local components: each machine applies them for the hits it simulates. A bolt's
/// hit is simulated on every machine, so its Acid shows everywhere; but the cogs' own hits (small hits and their procs,
/// pops, Chain arrival strikes) are dealt on the host alone, so their Acid only showed on the host, and a chained mob
/// (only ever hit by the host's strikes) never looked poisoned on a client. The host now forwards each Acid poison and
/// weaken the mod's own hits apply (a prefix on the handler: the mod is paying) and the client applies the same call to
/// its copy of the enemy (the visual; the health stays the host's). Fire burns, Ice chills and Dark corruption are not
/// forwarded: on a client they would run their own damage ticks or state.
/// </summary>
internal static class ProcSync
{
    public const byte AcidPoison = 0, AcidWeaken = 1;
    private static bool _applying;
    private static int _sent, _shown;

    public static void Install(Harmony harmony)
    {
        Patch(harmony, nameof(AcidEffectHandler.Poison), nameof(PoisonPrefix));
        Patch(harmony, nameof(AcidEffectHandler.Weaken), nameof(WeakenPrefix));
    }

    private static void Patch(Harmony harmony, string method, string prefix)
    {
        string label = $"AcidEffectHandler.{method}(float, float)";
        try
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            var m = typeof(AcidEffectHandler).GetMethod(method, flags, null, new[] { typeof(float), typeof(float) }, null);
            if (m == null || !NativeCode.CanPatch(m, label, out var why))
            {
                ModLog.Warn($"Borrowed Time: not patching {label}; clients won't see the cogs' Acid.");
                return;
            }

            harmony.Patch(m, prefix: new HarmonyMethod(AccessTools.Method(typeof(ProcSync), prefix)));
            ModLog.Info($"Borrowed Time: cogs' Acid for clients via {label} ({why}).");
        }
        catch (Exception ex)
        {
            ModLog.Warn($"Borrowed Time: could not patch {label} ({ex.Message}); clients won't see the cogs' Acid.");
        }
    }

    // Harmony binds by name: Poison(float duration, float resistanceReduction), Weaken(float duration, float weakenAmount)
    private static void PoisonPrefix(AcidEffectHandler __instance, float duration, float resistanceReduction) => Forward(__instance, AcidPoison, duration, resistanceReduction);

    private static void WeakenPrefix(AcidEffectHandler __instance, float duration, float weakenAmount) => Forward(__instance, AcidWeaken, duration, weakenAmount);

    private static void Forward(AcidEffectHandler h, byte kind, float duration, float amount)
    {
        if (_applying || h == null || !ProcRules.Forward(WoundSystem.IsHost, CogSync.HasClients, WoundSystem.Paying || DotGuard.Active)) return;
        try
        {
            var enemy = h.GetComponentInParent<Enemy>();
            if (enemy == null) return;
            CogSync.HostProc(CogSync.NetId(enemy), kind, duration, amount);
            if (_sent++ == 0) ModLog.Info($"Borrowed Time: first cog Acid ({(kind == AcidPoison ? "poison" : "weaken")}) sent to clients.");
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-proc-send", ex, Time.realtimeSinceStartup, 30f);
        }
    }

    /// <summary>The client: the host's Acid on this game's copy of the enemy.</summary>
    public static void Show(CogEvent e, Transform? enemy)
    {
        if (enemy == null || !(e.X > 0f)) return;
        try
        {
            var h = enemy.GetComponentInChildren<AcidEffectHandler>();
            if (h == null) return;
            _applying = true;
            try
            {
                if (e.Flags == AcidWeaken) h.Weaken(e.X, e.Radius);
                else h.Poison(e.X, e.Radius);
            }
            finally
            {
                _applying = false;
            }

            if (_shown++ == 0) ModLog.Info("Borrowed Time: first cog Acid from the host shown.");
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-proc-show", ex, Time.realtimeSinceStartup, 30f);
        }
    }
}
