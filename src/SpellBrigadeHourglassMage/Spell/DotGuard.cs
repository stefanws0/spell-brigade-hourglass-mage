namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Reflection;
using HarmonyLib;

/// <summary>
/// Tells the wound whether the damage arriving now is a damage-over-time tick (Stefan: "DoT and burn ticks do NOT
/// count"). The game deals them with the original hit's DamageInfo, so the type can't tell; instead a prefix/postfix
/// pair marks the game's tick methods while they run: FireEffectHandler.HandleDamageTick (Fire's burn),
/// HomingTornado.TickDamage and Explosion.TickDamage (lingering zones). Each is patched only if NativeCode allows it.
/// </summary>
internal static class DotGuard
{
    private static int _depth;

    public static bool Active => _depth > 0;

    public static void Install(Harmony harmony)
    {
        Hook(harmony, typeof(FireEffectHandler), nameof(FireEffectHandler.HandleDamageTick), "FireEffectHandler.HandleDamageTick");
        Hook(harmony, typeof(HomingTornado), nameof(HomingTornado.TickDamage), "HomingTornado.TickDamage");
        Hook(harmony, typeof(Explosion), nameof(Explosion.TickDamage), "Explosion.TickDamage");
    }

    private static void Hook(Harmony harmony, Type type, string name, string label)
    {
        try
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            var m = type.GetMethod(name, flags, null, Type.EmptyTypes, null);
            if (m == null || !NativeCode.CanPatch(m, label, out var why))
            {
                ModLog.Warn($"Borrowed Time: not marking {label} as damage over time; its ticks may count as hits on a wound.");
                return;
            }

            harmony.Patch(m,
                prefix: new HarmonyMethod(AccessTools.Method(typeof(DotGuard), nameof(Enter))),
                postfix: new HarmonyMethod(AccessTools.Method(typeof(DotGuard), nameof(Leave))));
            ModLog.Step($"Borrowed Time: {label} marked as damage over time ({why})");
        }
        catch (Exception ex)
        {
            ModLog.Warn($"Borrowed Time: couldn't mark {label} as damage over time: {ex.Message}");
        }
    }

    private static void Enter() => _depth++;

    private static void Leave()
    {
        if (_depth > 0) _depth--;
    }

    /// <summary>Once a frame: a tick that threw never reached its postfix; don't stay "in a DoT" because of it.</summary>
    public static void EndFrame() => _depth = 0;
}
