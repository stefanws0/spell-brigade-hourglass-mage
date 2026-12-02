namespace SpellBrigadeHourglassMage.Spell;

using SpellBrigadeHourglassMage.Game;
using System;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

/// <summary>Borrowed Time's entry points, called from Plugin.Load.</summary>
internal static class BorrowedTime
{
    public static void Init(ConfigFile cfg, Harmony harmony)
    {
        SpellConfig.Init(cfg);
        Horatios.Init();
        if (!Horatios.Active)
        {
            ModLog.Info("Borrowed Time is off in the config; Horatio keeps Eugenie's spell.");
            return;
        }

        DamageHook.Install(harmony);
        AllyHitHook.Install(harmony);
        DamagePopupSync.Install(harmony);
        ProcSync.Install(harmony);
        StructureRegistry.Install(harmony);
        DotGuard.Install(harmony);
        CogHitGuard.Install(harmony);
        VariantDetailsGuard.Install(harmony);
        SpellUi.Install(harmony);
        SpellIconHook.Install(harmony);
        EndScreenHook.Install(harmony);
        ProjectileLook.Install(harmony);
        ModLog.Info($"Borrowed Time ready: built on {Horatios.Host}; clocks {(DamageHook.Installed ? "on" : "OFF (damage hook refused)")}.");
    }

    /// <summary>The spell Horatio starts with (CharacterResource.InitialSpell), or null to keep Eugenie's.</summary>
    public static SpellType? InitialSpell => Horatios.Active ? Horatios.Host : null;
}

/// <summary>Borrowed Time's per-frame work (its own injected MonoBehaviour, next to HourglassRunner).</summary>
public class BorrowedTimeRunner : MonoBehaviour
{
    public BorrowedTimeRunner(IntPtr ptr) : base(ptr)
    {
    }

    public void Update()
    {
        var real = Time.realtimeSinceStartup;
        var now = Time.time;
        RunnerSteps.Real = real;
        RunnerSteps.Now = now;
        Run("bt-horatios", RunnerSteps.BtHoratios, real);
        Run("bt-ui", RunnerSteps.BtUi, real);
        Run("bt-icons", RunnerSteps.BtIcons, real);
        Run("bt-wounds", RunnerSteps.BtWounds, real);
        Run("bt-allywounds", RunnerSteps.BtAllyWounds, real);
        Run("bt-bursts", RunnerSteps.BtBursts, real);
        Run("bt-popping", RunnerSteps.BtPopping, real);
        Run("bt-gears", RunnerSteps.BtGears, real);
        Run("bt-selftest", RunnerSteps.BtSelfTest, real);
        Run("bt-upgrades", RunnerSteps.BtUpgrades, real);
        Run("bt-cogsync", RunnerSteps.BtCogSync, real);
        BannerSwitch.Sync();
    }

    public void LateUpdate()
    {
        var real = Time.realtimeSinceStartup;
        Run("bt-cogs", RunnerSteps.BtCogs, real);
        Run("bt-allywounds-late", RunnerSteps.BtAllyLate, real);
        Run("bt-cogsync-late", RunnerSteps.BtCogSyncLate, real);
        Run("bt-hitsound", RunnerSteps.BtHitSound, real);
        Run("bt-procs", RunnerSteps.BtProcs, real);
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
}

/// <summary>
/// The test hotkeys' message for 3 s (top centre). Its own component, switched on only while there is a message: a
/// component with OnGUI makes Unity run its on-screen GUI pass for it several times every frame, message or not.
/// </summary>
public class BannerGui : MonoBehaviour
{
    public BannerGui(IntPtr ptr) : base(ptr)
    {
    }

    public void OnGUI()
    {
        var msg = WoundUpgrades.Banner;
        if (msg.Length == 0) return;
        GUI.Label(new Rect(Screen.width / 2f - 400f, 40f, 800f, 30f), msg);
    }
}

/// <summary>Switches <see cref="BannerGui"/> on while there is a message (kept outside the injected type: it stays field-free).</summary>
internal static class BannerSwitch
{
    private static BannerGui? _gui;
    private static bool _on;

    public static void Attach(BannerGui gui)
    {
        _gui = gui;
        _on = false;
        gui.enabled = false;
    }

    /// <summary>0.9.33: whether the banner component is switched on now (the self-test's banner check).</summary>
    public static bool IsOn => _on && _gui != null && _gui.enabled;

    public static void Sync()
    {
        bool want = WoundUpgrades.Banner.Length > 0;
        if (want == _on || _gui == null) return;
        _on = want;
        _gui.enabled = want;
    }
}
