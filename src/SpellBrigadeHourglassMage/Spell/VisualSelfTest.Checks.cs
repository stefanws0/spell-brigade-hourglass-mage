namespace SpellBrigadeHourglassMage.Spell;

using System;
using SpellBrigadeHourglassMage.Core;
using SpellBrigadeHourglassMage.Game;
using UnityEngine;

/// <summary>
/// 0.9.33 (the Test Kit's all-mods rounds don't press keys or watch projectiles): two checks that log PASS / FAIL /
/// SKIP lines, run only inside the visual self-test (Debug.VisualSelfTest, off in release).
/// <list type="bullet">
/// <item>Projectile slow: while the Last Grain dial is open, the speed factor real enemy projectiles get inside the
/// dial against outside it (normal ones: their slowed step over their own step; homing ones: GetSpeedFactor).</item>
/// <item>Banner: the Ctrl+1 hotkey's call (WoundUpgrades.Grant(Overkill)) switches BannerGui on, and off about 3 s
/// after the last message.</item>
/// </list>
/// </summary>
internal static partial class VisualSelfTest
{
    private static readonly BannerCheck Banner = new();

    private static void StartProjectileCheck()
    {
        ProjectilePatches.Normal.Clear();
        ProjectilePatches.Homing.Clear();
        ProjectilePatches.Probe = true;
    }

    private static void EndProjectileCheck()
    {
        if (!ProjectilePatches.Probe) return;
        ProjectilePatches.Probe = false;
        float k = LastGrainSystem.SpeedMultiplier;
        ModLog.Info($"Visual self-test: projectile slow (normal): {Describe(ProjectilePatches.Normal, k)}.");
        ModLog.Info($"Visual self-test: projectile slow (homing): {Describe(ProjectilePatches.Homing, k)}.");
    }

    private static string Describe(SpeedSamples s, float k)
    {
        if (s.Inside == 0)
            return FormattableString.Invariant($"SKIP: no such projectile inside the open dial ({s.Outside} sample(s) outside)");
        string outside = s.OutsideIsReference
            ? FormattableString.Invariant($"{s.OutsideAverage:0.###} without the dial (none flew outside it)")
            : FormattableString.Invariant($"{s.OutsideAverage:0.###} outside ({s.Outside} samples)");
        return FormattableString.Invariant($"{s.Verdict}: factor {s.InsideAverage:0.###} inside ({s.Inside} samples) vs {outside}; dial setting {k:0.###}");
    }

    private static void StartBannerCheck() => Banner.Start(Time.unscaledTime);

    /// <summary>Every self-test frame (not paused).</summary>
    private static void TickChecks()
    {
        if (!Banner.Running) return;
        Banner.Observe(Time.unscaledTime, BannerSwitch.IsOn, WoundUpgrades.LastSayAt);
        if (!Banner.Done) return;
        ModLog.Info(Banner.SawOn
            ? FormattableString.Invariant($"Visual self-test: Ctrl+1 banner: {Banner.Verdict}: BannerGui on after the grant, off {Banner.OffAfter:0.00} s after the last message (expected {BannerCheck.Hold:0} s).")
            : $"Visual self-test: Ctrl+1 banner: {Banner.Verdict}: BannerGui never switched on after the grant.");
    }
}
