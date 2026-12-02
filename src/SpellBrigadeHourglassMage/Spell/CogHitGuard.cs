namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Reflection;
using HarmonyLib;

/// <summary>
/// 0.9.10: marks the moments when the game deals a hit that may carry Horatio's spell but is NOT his bolt: a
/// Dark-corrupted enemy attacking its neighbours (CorruptedEnemyAttacker.DealDamageToNotCorruptedEnemiesInRange deals
/// them with the corrupter's info). <see cref="DamageHook"/> sticks no cog while it runs. Patched only if NativeCode allows.
/// </summary>
internal static class CogHitGuard
{
    private static int _depth, _bounce;

    public static bool Active => _depth > 0;

    /// <summary>0.9.11: the game's Lightning chain is dealing a bounce (ElectricityDistributor's ricochet coroutine).</summary>
    public static bool Bounce => _bounce > 0;

    public static void Install(Harmony harmony)
    {
        InstallBounce(harmony);
        const string label = "CorruptedEnemyAttacker.DealDamageToNotCorruptedEnemiesInRange";
        try
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            var m = typeof(CorruptedEnemyAttacker).GetMethod(nameof(CorruptedEnemyAttacker.DealDamageToNotCorruptedEnemiesInRange), flags, null, Type.EmptyTypes, null);
            if (m == null)
            {
                ModLog.Info($"Borrowed Time: {label} isn't in this game version; the element check alone keeps its hits from sticking cogs.");
                return;
            }

            if (!NativeCode.CanPatch(m, label, out var why))
            {
                ModLog.Info($"Borrowed Time: {label} can't be patched ({why}); the element check alone keeps its hits from sticking cogs.");
                return;
            }

            harmony.Patch(m,
                prefix: new HarmonyMethod(AccessTools.Method(typeof(CogHitGuard), nameof(Enter))),
                postfix: new HarmonyMethod(AccessTools.Method(typeof(CogHitGuard), nameof(Leave))));
            ModLog.Step($"Borrowed Time: {label} marked as no cog hit ({why})");
        }
        catch (Exception ex)
        {
            ModLog.Info($"Borrowed Time: couldn't mark {label} ({ex.Message}); the element check alone keeps its hits from sticking cogs.");
        }
    }

    /// <summary>
    /// The Lightning chain's bounces are dealt inside ElectricityDistributor+_PerformRicochetsCoroutine's MoveNext
    /// (game code: it calls HealthContainer.RemoveHealth for each bounce), so that coroutine step is marked.
    /// </summary>
    private static void InstallBounce(Harmony harmony)
    {
        const string label = "ElectricityDistributor ricochet coroutine";
        try
        {
            Type? iter = null;
            foreach (var t in typeof(ElectricityDistributor).GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
                if (t.Name.Contains("PerformRicochets"))
                    iter = t;
            var m = iter?.GetMethod("MoveNext", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null);
            if (m == null)
            {
                ModLog.Info($"Borrowed Time: no {label} in this game version; Lightning bounces may stick cogs.");
                return;
            }

            if (!NativeCode.CanPatch(m, label, out var why))
            {
                ModLog.Info($"Borrowed Time: {label} can't be patched ({why}); Lightning bounces may stick cogs.");
                return;
            }

            harmony.Patch(m,
                prefix: new HarmonyMethod(AccessTools.Method(typeof(CogHitGuard), nameof(EnterBounce))),
                postfix: new HarmonyMethod(AccessTools.Method(typeof(CogHitGuard), nameof(LeaveBounce))));
            ModLog.Step($"Borrowed Time: {label} marked as Lightning bounces ({why})");
        }
        catch (Exception ex)
        {
            ModLog.Info($"Borrowed Time: couldn't mark the {label} ({ex.Message}); Lightning bounces may stick cogs.");
        }
    }

    private static void EnterBounce() => _bounce++;

    private static void LeaveBounce()
    {
        if (_bounce > 0) _bounce--;
    }

    private static void Enter() => _depth++;

    private static void Leave()
    {
        if (_depth > 0) _depth--;
    }

    public static void EndFrame()
    {
        _depth = 0;
        _bounce = 0;
    }
}
