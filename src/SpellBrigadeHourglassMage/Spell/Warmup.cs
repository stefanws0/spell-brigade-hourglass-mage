namespace SpellBrigadeHourglassMage.Spell;

using System;
using UnityEngine;
using UObject = UnityEngine.Object;

/// <summary>
/// 0.9.32 (perf, the friend's laptop should host): the first bolt and the first stuck cog of a session built their
/// materials, meshes and spark templates, and the first sound listed every FMOD event; that one frame took 98 ms
/// (ProjectileLook.Postfix) in Stefan's co-op log. All of it is cached, so it is done once as soon as a Horatio is in
/// the run (the mission is still loading in): a cog built out of sight and dropped again, the sounds' events resolved.
/// </summary>
internal static class Warmup
{
    private static bool _done;

    public static void Once()
    {
        if (_done) return;
        _done = true;
        float t0 = Time.realtimeSinceStartup;
        try
        {
            var holder = new GameObject("HourglassMage_Warmup");
            holder.SetActive(false);
            try
            {
                var cog = new CogVisual(holder.transform, "Cog");
                cog.SetElement(ElementType.None, ElementColorsGame.For(ElementType.None));
                cog.Destroy();
                var stuck = StuckCog.Create(holder.transform, new Vector3(0f, -500f, 0f), ElementType.None, ElementColorsGame.For(ElementType.None));
                stuck?.Vanish();
            }
            finally
            {
                UObject.Destroy(holder);
            }

            SpellSound.Prewarm();
            ModLog.Info($"Borrowed Time: warmed up the cog's materials and sounds in {(Time.realtimeSinceStartup - t0) * 1000f:0} ms (was the first bolt's hitch).");
        }
        catch (Exception ex)
        {
            ModLog.Warn($"Borrowed Time: warm-up skipped ({ex.Message}); the first bolt builds it instead.");
        }
    }
}
