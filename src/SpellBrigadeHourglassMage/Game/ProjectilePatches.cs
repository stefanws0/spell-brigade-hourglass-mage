namespace SpellBrigadeHourglassMage.Game;

using HarmonyLib;
using SpellBrigadeHourglassMage.Core;
using UnityEngine;

/// <summary>
/// Enemy projectiles inside an open bubble move at the bubble's speed. EnemyProjectile is a plain local object on
/// every peer (moved in its own Update), so each peer slows its own copies; HomingProjectile is networked and moved
/// with a speed factor.
/// </summary>
/// <remarks>
/// EnemyProjectile.Update runs for every enemy projectile every frame, and a patched game method costs a trip out of
/// the game's code and back on every call. So these patches are not put on at load: they go on the first time an
/// Hourglass Mage is in a mission (<see cref="EnsureInstalled"/>). A session without one never pays for them.
/// </remarks>
[HarmonyPatch]
internal static class ProjectilePatches
{
    private static Harmony? _harmony;
    private static bool _installed;

    /// <summary>From Plugin.Load: remembers the Harmony instance; nothing is patched yet.</summary>
    public static void Prepare(Harmony harmony) => _harmony = harmony;

    /// <summary>Puts the patches on, once (called when an Hourglass Mage shows up in a mission).</summary>
    public static void EnsureInstalled()
    {
        if (_installed || _harmony == null) return;
        _installed = true;
        try
        {
            _harmony.CreateClassProcessor(typeof(ProjectilePatches)).Patch();
            ModLog.Info("Last Grain: enemy projectile slow-down patches on (an Hourglass Mage is in the mission).");
        }
        catch (System.Exception ex)
        {
            ModLog.Error($"Patch group {nameof(ProjectilePatches)} failed: {ex.Message}");
        }
    }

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
        if (!LastGrainSystem.IsInAnyBubble(cur))
        {
            if (Probe) ProbeNormal(false, __state, cur, cur);
            return;
        }

        float k = LastGrainSystem.SpeedMultiplier;
        var slowed = new Vector3(BubbleMath.Slowed(__state.x, cur.x, k), BubbleMath.Slowed(__state.y, cur.y, k), BubbleMath.Slowed(__state.z, cur.z, k));
        tr.position = slowed;
        if (Probe) ProbeNormal(true, __state, cur, slowed);
    }

    /// <summary>
    /// 0.9.33: the self-test's projectile check (on only while it measures, under Debug.VisualSelfTest): the speed
    /// factors real enemy projectiles get inside an open dial and outside it.
    /// </summary>
    public static bool Probe;

    public static readonly SpellBrigadeHourglassMage.Spell.SpeedSamples Normal = new(), Homing = new();

    private static void ProbeNormal(bool inside, Vector3 from, Vector3 raw, Vector3 moved)
    {
        float rawStep = (raw - from).magnitude;
        if (rawStep < 1e-5f) return; // not moving this frame
        Normal.Add(inside, (moved - from).magnitude / rawStep, 1f);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(HomingProjectile), nameof(HomingProjectile.GetSpeedFactor))]
    private static void HomingSpeed(HomingProjectile __instance, ref float __result)
    {
        if (LastGrainSystem.ActiveCenters.Count == 0 || !ModConfig.SlowProjectiles.Value || __instance == null) return;
        float before = __result;
        bool inside = LastGrainSystem.IsInAnyBubble(__instance.transform.position);
        if (inside) __result *= LastGrainSystem.SpeedMultiplier;
        if (Probe) Homing.Add(inside, __result, before);
    }
}
