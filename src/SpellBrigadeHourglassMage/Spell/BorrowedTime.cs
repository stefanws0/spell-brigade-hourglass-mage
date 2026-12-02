namespace SpellBrigadeHourglassMage.Spell;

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
        Run("bt-horatios", Horatios.Tick, real);
        Run("bt-ui", () => SpellUi.Tick(real), real);
        Run("bt-icons", SpellIconHook.EndFrame, real);
        Run("bt-wounds", () => WoundSystem.Tick(now), real);
        Run("bt-allywounds", () => AllyWounds.Tick(now), real);
        Run("bt-bursts", () => BurstFx.Tick(now), real);
        Run("bt-popping", () => StuckCog.TickPopping(now), real);
        Run("bt-gears", () => ProjectileLook.Tick(Time.deltaTime), real);
        Run("bt-selftest", () => VisualSelfTest.Tick(real), real);
        Run("bt-upgrades", () => WoundUpgrades.Tick(now), real);
        Run("bt-cogsync", () => CogSync.Tick(now), real);
    }

    /// <summary>The test hotkeys' message for 3 s (top centre).</summary>
    public void OnGUI()
    {
        var msg = WoundUpgrades.Banner;
        if (msg.Length == 0) return;
        GUI.Label(new Rect(Screen.width / 2f - 400f, 40f, 800f, 30f), msg);
    }

    public void LateUpdate()
    {
        var real = Time.realtimeSinceStartup;
        Run("bt-cogs", () => WoundSystem.LateTick(Time.time), real);
        Run("bt-allywounds-late", () => AllyWounds.LateTick(Time.time), real);
        Run("bt-cogsync-late", () => CogSync.LateTick(Time.time), real);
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
