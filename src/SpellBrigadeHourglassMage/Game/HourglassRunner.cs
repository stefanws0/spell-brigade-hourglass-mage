namespace SpellBrigadeHourglassMage.Game;

using System;
using UnityEngine;

/// <summary>
/// The mod's only injected MonoBehaviour (IL2CPP needs the IntPtr constructor). Lives on BepInEx's persistent manager
/// object. Field-free on purpose: all state is in the static classes it calls.
/// </summary>
public class HourglassRunner : MonoBehaviour
{
    public HourglassRunner(IntPtr ptr) : base(ptr)
    {
    }

    public void Update()
    {
        DebugCapture.Runner = this; // kept outside this injected type: it must stay field-free (a field here broke its injection: 0.9.20)
        var real = Time.realtimeSinceStartup;
        Run("network", () => NetworkSetup.TryRegister("first frames"), real);
        Run("localization", () => LocalizationEntries.Tick(real), real);
        Run("vfxbundle", VfxBundle.Tick, real);
        var now = Time.time;
        Run("lastgrain", () => LastGrainSystem.Tick(now), real);
        Run("hud", () => HudMarker.Tick(now), real);
        Run("capture", () => DebugCapture.Tick(real), real);
        Run("autorun", () => SelfTestAutoRun.Tick(real), real);
        Run("watchdog", () => SpellBrigadeHourglassMage.Spell.VisualSelfTest.Watchdog(real), real);
        Run("storewatch", () => SpellBrigadeHourglassMage.Spell.VisualSelfTest.StoreWatch(real), real);
        Run("skintour", () => SkinCaptureTour.Tick(real), real);
    }

    /// <summary>0.9.28: after every Update, before the frame is drawn: our bolts' cogs resized, then every cog checked.</summary>
    public void LateUpdate()
    {
        var real = Time.realtimeSinceStartup;
        Run("bt-late", SpellBrigadeHourglassMage.Spell.ProjectileLook.LateFix, real);
        Run("cog-guard", SpellBrigadeHourglassMage.Spell.CogGuard.LateCheck, real);
    }

    private static void Run(string key, Action a, float real)
    {
        try
        {
            a();
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled(key, ex, real);
        }
    }

    /// <summary>Marks a normal quit, so the next start can tell a crash from a clean exit.</summary>
    public void OnApplicationQuit() => ModLog.Step(ModLog.CleanExit);
}
