namespace SpellBrigadeHourglassMage;

using System;
using System.Linq;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using SpellBrigadeHourglassMage.Game;

/// <summary>BepInEx entry point: config, Harmony patches and the per-frame runner.</summary>
[BepInPlugin(Guid, Name, Version)]
public class Plugin : BasePlugin
{
    public const string Guid = "com.stefanws0.spellbrigadehourglassmage";
    public const string Name = "SpellBrigadeHourglassMage";
    public const string Version = "0.9.37";

    public override void Load()
    {
        ModLog.Init(Log);
        ModLog.Step("Load: config");
        ModConfig.Init(Config);
        if (ModConfig.RadiusMigrated) ModLog.Info($"Config: LastGrain.Radius moved from the old default 6 m to {ModConfig.Radius.Value:0.#} m (the dial is 30 % bigger since 0.7.2).");
        if (ModConfig.DurationMigrated) ModLog.Info($"Config: LastGrain.Duration moved from the old default 4 s to {ModConfig.Duration.Value:0.#} s (50 % longer since 0.7.5).");
        ModelAssets.Load();
        ModLog.Step("Load: registering HourglassAnimator");
        Il2CppInterop.Runtime.Injection.ClassInjector.RegisterTypeInIl2Cpp<HourglassAnimator>();

        var harmony = new Harmony(Guid);
        ModLog.Step("Load: Borrowed Time");
        Spell.BorrowedTime.Init(Config, harmony);
        CheatDeathHook.Install(harmony); // 0.9.29
        ProjectilePatches.Prepare(harmony); // put on when an Hourglass Mage is in a mission, see there
        foreach (var t in new[]
                 {
                     typeof(RepositoryPatches), typeof(NetworkSetup), typeof(MenuPatches), typeof(LobbyPatches),
                     typeof(SavePatches), typeof(SkinLocks),
                 }.Concat(ModConfig.VisualSelfTest.Value && ModConfig.SelfTestMatrix.Value ? new[] { typeof(LevelFreezePatch) } : System.Type.EmptyTypes)) // OneSpellPatch replaced by the covenant Abstinence
        {
            ModLog.Step($"Load: patching {t.Name}");
            try
            {
                harmony.CreateClassProcessor(t).Patch();
            }
            catch (Exception ex)
            {
                ModLog.Error($"Patch group {t.Name} failed: {ex.Message}");
            }
        }

        ModLog.Step("Load: registering HourglassRunner");
        AddComponent<HourglassRunner>();
        AddComponent<Spell.BorrowedTimeRunner>();
        Spell.BannerSwitch.Attach(AddComponent<Spell.BannerGui>());
        ModLog.Step("Load: done");
        ModLog.Info($"{Name} {Version} loaded. Adds the Hourglass Mage (CharacterId {Core.Ids.CharacterId}). " +
                    "Every player in a co-op lobby needs this mod: the game refuses joins between players with different prefab lists.");
    }
}
