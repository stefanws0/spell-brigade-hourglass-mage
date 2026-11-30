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
    private static int _depth;

    public static bool Active => _depth > 0;

    public static void Install(Harmony harmony)
    {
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

    private static void Enter() => _depth++;

    private static void Leave()
    {
        if (_depth > 0) _depth--;
    }

    public static void EndFrame() => _depth = 0;
}
