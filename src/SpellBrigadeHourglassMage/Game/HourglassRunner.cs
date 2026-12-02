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
        RunnerSteps.Real = real;
        RunnerSteps.Now = Time.time;
        Run("network", RunnerSteps.Network, real);
        Run("localization", RunnerSteps.Localization, real);
        Run("vfxbundle", RunnerSteps.VfxBundleTick, real);
        Run("lastgrain", RunnerSteps.LastGrain, real);
        Run("hud", RunnerSteps.Hud, real);
        Run("capture", RunnerSteps.Capture, real);
        Run("autorun", RunnerSteps.AutoRun, real);
        Run("watchdog", RunnerSteps.Watchdog, real);
        Run("storewatch", RunnerSteps.StoreWatch, real);
        Run("skintour", RunnerSteps.SkinTour, real);
    }

    /// <summary>0.9.28: after every Update, before the frame is drawn: our bolts' cogs resized, then every cog checked.</summary>
    public void LateUpdate()
    {
        var real = Time.realtimeSinceStartup;
        Run("bt-late", RunnerSteps.BoltLate, real);
        Run("cog-guard", RunnerSteps.CogGuard, real);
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

/// <summary>
/// 0.9.32 (perf): the runners' steps as delegates made once. Lambdas that captured the frame's time made two new
/// objects per step per frame (about 9 000 a second at 400 fps). Outside the injected runner types (they stay
/// field-free).
/// </summary>
internal static class RunnerSteps
{
    public static float Now, Real;

    public static readonly Action Network = () => NetworkSetup.TryRegister("first frames");
    public static readonly Action Localization = () => LocalizationEntries.Tick(Real);
    public static readonly Action VfxBundleTick = VfxBundle.Tick;
    public static readonly Action LastGrain = () => LastGrainSystem.Tick(Now);
    public static readonly Action Hud = () => HudMarker.Tick(Now);
    public static readonly Action Capture = () => DebugCapture.Tick(Real);
    public static readonly Action AutoRun = () => SelfTestAutoRun.Tick(Real);
    public static readonly Action Watchdog = () => SpellBrigadeHourglassMage.Spell.VisualSelfTest.Watchdog(Real);
    public static readonly Action StoreWatch = () => SpellBrigadeHourglassMage.Spell.VisualSelfTest.StoreWatch(Real);
    public static readonly Action SkinTour = () => SkinCaptureTour.Tick(Real);
    public static readonly Action BoltLate = SpellBrigadeHourglassMage.Spell.ProjectileLook.LateFix;
    public static readonly Action CogGuard = SpellBrigadeHourglassMage.Spell.CogGuard.LateCheck;

    // Borrowed Time's runner
    public static readonly Action BtHoratios = SpellBrigadeHourglassMage.Spell.Horatios.Tick;
    public static readonly Action BtUi = () => SpellBrigadeHourglassMage.Spell.SpellUi.Tick(Real);
    public static readonly Action BtIcons = SpellBrigadeHourglassMage.Spell.SpellIconHook.EndFrame;
    public static readonly Action BtWounds = () => SpellBrigadeHourglassMage.Spell.WoundSystem.Tick(Now);
    public static readonly Action BtAllyWounds = () => SpellBrigadeHourglassMage.Spell.AllyWounds.Tick(Now);
    public static readonly Action BtBursts = () => SpellBrigadeHourglassMage.Spell.BurstFx.Tick(Now);
    public static readonly Action BtPopping = () => SpellBrigadeHourglassMage.Spell.StuckCog.TickPopping(Now);
    public static readonly Action BtGears = () => SpellBrigadeHourglassMage.Spell.ProjectileLook.Tick(Time.deltaTime);
    public static readonly Action BtSelfTest = () => SpellBrigadeHourglassMage.Spell.VisualSelfTest.Tick(Real);
    public static readonly Action BtUpgrades = () => SpellBrigadeHourglassMage.Spell.WoundUpgrades.Tick(Now);
    public static readonly Action BtCogSync = () => SpellBrigadeHourglassMage.Spell.CogSync.Tick(Now);
    public static readonly Action BtCogs = () => SpellBrigadeHourglassMage.Spell.WoundSystem.LateTick(Time.time);
    public static readonly Action BtAllyLate = () => SpellBrigadeHourglassMage.Spell.AllyWounds.LateTick(Time.time);
    public static readonly Action BtCogSyncLate = () => SpellBrigadeHourglassMage.Spell.CogSync.LateTick(Time.time);
    public static readonly Action BtHitSound = SpellBrigadeHourglassMage.Spell.SpellSound.FlushHits;
    public static readonly Action BtProcs = () => SpellBrigadeHourglassMage.Spell.ProcSync.Tick(Time.time);
}
