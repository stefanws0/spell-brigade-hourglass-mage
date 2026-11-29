namespace SpellBrigadeHourglassMage.Game;

using HarmonyLib;
using SpellBrigadeHourglassMage.Core;
using UnityEngine;

/// <summary>
/// Enemy projectiles inside an open bubble move at the bubble's speed. EnemyProjectile is a plain local object on
/// every peer (moved in its own Update), so each peer slows its own copies; HomingProjectile is networked and moved
/// with a speed factor.
/// </summary>
[HarmonyPatch]
internal static class ProjectilePatches
{
    [HarmonyPrefix]
    [HarmonyPatch(typeof(EnemyProjectile), nameof(EnemyProjectile.Update))]
    private static void BeforeMove(EnemyProjectile __instance, out Vector3 __state)
    {
        __state = LastGrainSystem.ActiveCenters.Count > 0 && ModConfig.SlowProjectiles.Value
            ? __instance.transform.position
            : new Vector3(float.NaN, 0, 0);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(EnemyProjectile), nameof(EnemyProjectile.Update))]
    private static void AfterMove(EnemyProjectile __instance, Vector3 __state)
    {
        if (float.IsNaN(__state.x) || __instance == null) return;
        var tr = __instance.transform;
        if (tr == null) return;
        var cur = tr.position;
        if (!LastGrainSystem.IsInAnyBubble(cur)) return;
        float k = LastGrainSystem.SpeedMultiplier;
        tr.position = new Vector3(BubbleMath.Slowed(__state.x, cur.x, k), BubbleMath.Slowed(__state.y, cur.y, k), BubbleMath.Slowed(__state.z, cur.z, k));
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(HomingProjectile), nameof(HomingProjectile.GetSpeedFactor))]
    private static void HomingSpeed(HomingProjectile __instance, ref float __result)
    {
        if (LastGrainSystem.ActiveCenters.Count == 0 || !ModConfig.SlowProjectiles.Value || __instance == null) return;
        if (LastGrainSystem.IsInAnyBubble(__instance.transform.position)) __result *= LastGrainSystem.SpeedMultiplier;
    }
}
