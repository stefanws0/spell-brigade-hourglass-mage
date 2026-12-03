namespace SpellBrigadeHourglassMage;

using BepInEx.Configuration;
using SpellBrigadeHourglassMage.Core;

public enum RigMode
{
    /// <summary>The Hourglass Mage's own skeleton and Idle/Run/Flip animations.</summary>
    Own,

    /// <summary>0.2.0 behaviour: the hourglass mesh on Eugenie's skeleton with her animations.</summary>
    Eugenie,
}

public enum DialStyleMode
{
    /// <summary>Drawn with the game's own magic-circle shader (MagicGlow) and white brush masks (0.5-0.7.11; same as Classic).</summary>
    Game,

    /// <summary>The 0.4.x painted dial with the mod's own simple shader.</summary>
    Painted,

    /// <summary>0.8.0 (look "D"): a painted brass frame, chunky markers and one long hand over a sepia interior.</summary>
    BrassSepia,

    /// <summary>The glowing game-shader dial of 0.5-0.7.11 (the old "Game" value).</summary>
    Classic,

    /// <summary>0.9.0 (the VFX rework): the game's magic-circle shrine as a clock: its outer plate ring, edge and wall, brushed ticks and a hand.</summary>
    Shrine,
}

/// <summary>What the visual self-test covers (0.9.6).</summary>
public enum SelfTestScopeMode
{
    Full,
    LastGrainOnly,

    /// <summary>One wound per element and combo, logging their tick procs (no captures), then quit.</summary>
    TickProcs,

    /// <summary>0.9.8: wounds at 0 / 50 / 100 % for ten elements (one shot each), 3 frames of a full cog's flicker, then quit.</summary>
    WoundOnly,

    /// <summary>0.9.17: no captures: 75 s of the run as it plays (the Test Kit's damage log measures), then quit.</summary>
    Soak,
}

/// <summary>How the enemies a Last Grain bubble slows look (0.9.3).</summary>
public enum SlowedLookMode
{
    /// <summary>A gold rim light (the enemy shader's own fresnel rim, gold), pulsing.</summary>
    GoldRim,

    /// <summary>The 0.8.x sand around them.</summary>
    Sand,
}

public enum VertexColorMode
{
    None,
    White,
    Black,
}

/// <summary>BepInEx/config/com.stefanws0.spellbrigadehourglassmage.cfg</summary>
internal static class ModConfig
{
    public static ConfigEntry<float> HpThreshold = null!;
    public static ConfigEntry<float> Duration = null!;
    public static ConfigEntry<float> Cooldown = null!;
    public static ConfigEntry<float> Radius = null!;

    /// <summary>True when this start moved an old-default radius (6 m) to the 0.7.2 default.</summary>
    public static bool RadiusMigrated;

    /// <summary>True when this start moved an old-default duration (4 s) to the 0.7.5 default.</summary>
    public static bool DurationMigrated;
    public static ConfigEntry<float> SlowFactor = null!;
    public static ConfigEntry<bool> SlowProjectiles = null!;
    public static ConfigEntry<float> BubbleIntensity = null!;
    public static ConfigEntry<float> FaceOpacity = null!;
    public static ConfigEntry<bool> ShowHudMarker = null!;
    public static ConfigEntry<VertexColorMode> VertexColors = null!;
    public static ConfigEntry<bool> SlowedEnemyEffect = null!;
    public static ConfigEntry<bool> DebugHotkey = null!;
    public static ConfigEntry<bool> CaptureOnHotkey = null!;
    public static ConfigEntry<bool> VisualSelfTest = null!, SelfTestAutoRun = null!;
    public static ConfigEntry<int> SelfTestWatchdogMinutes = null!, SelfTestCharacter = null!, SelfTestStartLevel = null!, SelfTestSkin = null!;
    public static ConfigEntry<bool> SelfTestSingleTarget = null!, SelfTestMatrix = null!;
    public static ConfigEntry<int> SelfTestMatrixPasses = null!;
    public static ConfigEntry<string> SelfTestMatrixElements = null!;
    public static ConfigEntry<string> SelfTestGrants = null!, SelfTestVariants = null!;
    public static ConfigEntry<bool> SelfTestBurstCaptures = null!, SelfTestIconCaptures = null!, SelfTestReleaseCheck = null!;
    public static ConfigEntry<bool> SkinCaptures = null!, UnlockAllSkins = null!;
    public static ConfigEntry<string> SkinCaptureTour = null!;
    public static ConfigEntry<RigMode> Rig = null!;
    public static ConfigEntry<bool> PocketWatchSkin = null!, CandleSkin = null!, CuckooSkin = null!;
    public static ConfigEntry<StatType> PassiveStat = null!;
    public static ConfigEntry<float> PassiveValue = null!;

    /// <summary>Whether a skin is switched on (the Sandglass always is).</summary>
    public static bool SkinEnabled(int skinId) => skinId switch
    {
        Ids.PocketWatchSkinId => PocketWatchSkin.Value,
        Ids.CandleSkinId => CandleSkin.Value,
        Ids.CuckooSkinId => CuckooSkin.Value,
        _ => Skins.IsOurs(skinId),
    };
    public static ConfigEntry<DialStyleMode> DialStyle = null!;

    /// <summary>True when this start moved the old default DialStyle (Game) to BrassSepia.</summary>
    public static bool DialStyleMigrated;
    public static ConfigEntry<bool> ShrineBorder = null!, ShrineStrokes = null!, TimeGhosts = null!;
    public static ConfigEntry<SlowedLookMode> SlowedLook = null!;
    public static ConfigEntry<bool> DialParticles = null!, ShrinePlateRim = null!;
    public static ConfigEntry<SelfTestScopeMode> SelfTestScope = null!;
    public static ConfigEntry<float> SepiaStrength = null!;
    public static ConfigEntry<bool> FeelShake = null!, FeelSounds = null!, FeelHaptics = null!, FeelSnapshot = null!;
    public static ConfigEntry<string> SoundSave = null!;
    public static ConfigEntry<bool> CheatDeath = null!;
    public static ConfigEntry<float> CheatDeathCooldown = null!, CheatDeathImmunity = null!;
    public static ConfigEntry<string> SoundActivation = null!, SoundTick = null!, SoundFinalTick = null!, SoundEnd = null!, SoundSnapshot = null!;
    public static ConfigEntry<bool> UseVfxBundle = null!;
    public static ConfigEntry<DialPaletteName> DialPalette = null!;
    public static ConfigEntry<bool> HeadSpring = null!;
    public static ConfigEntry<float> HeadStiffness = null!, HeadDamping = null!, HeadGain = null!, HeadMaxTilt = null!;

    public static void Init(ConfigFile cfg)
    {
        HpThreshold = cfg.Bind("LastGrain", "HpThreshold", 0.30f,
            new ConfigDescription("Health fraction below which the bubble opens (0.30 = 30 %).", new AcceptableValueRange<float>(0.05f, 0.95f)));
        Duration = cfg.Bind("LastGrain", "Duration", new LastGrainSettings().Duration,
            new ConfigDescription("Seconds the bubble stays open.", new AcceptableValueRange<float>(0.5f, 30f)));
        // 0.7.5: the bubble lasts 50 % longer (4 -> 6 s). A config still on the old default moves with it; a hand-picked duration stays.
        if (System.Math.Abs(Duration.Value - LastGrainSettings.OldDefaultDuration) < 0.001f)
        {
            Duration.Value = new LastGrainSettings().Duration;
            DurationMigrated = true;
        }
        Cooldown = cfg.Bind("LastGrain", "Cooldown", 45f,
            new ConfigDescription("Seconds before the bubble can open again (counted from when it closes).", new AcceptableValueRange<float>(1f, 600f)));
        Radius = cfg.Bind("LastGrain", "Radius", new LastGrainSettings().Radius,
            new ConfigDescription("Bubble radius in metres (the game's units). The dial and the slowed area both use it.", new AcceptableValueRange<float>(1f, 20f)));
        // 0.7.2: the dial grew 30 % (6 -> 7.8 m). A config still on the old default moves with it; a hand-picked radius stays.
        if (System.Math.Abs(Radius.Value - LastGrainSettings.OldDefaultRadius) < 0.001f)
        {
            Radius.Value = new LastGrainSettings().Radius;
            RadiusMigrated = true;
        }
        SlowFactor = cfg.Bind("LastGrain", "SlowFactor", 0.7f,
            new ConfigDescription("How much enemies inside are slowed: 0.7 = they move, shoot and fire projectiles at 30 % speed. Uses the game's own " +
                                  "slow-down (the same one quicksand and the slow bushes use), applied by the host; bosses and some elites resist part of it.", new AcceptableValueRange<float>(0.05f, 0.95f)));
        SlowProjectiles = cfg.Bind("LastGrain", "SlowProjectiles", true,
            "Also slow enemy projectiles inside the bubble (by the same factor).");
        CheatDeath = cfg.Bind("LastGrain", "CheatDeath", true,
            "0.9.29: Last Grain's save: a hit that would take your Hourglass Mage to 0 health leaves 1 instead, opens the bubble at once (even while it " +
            "recharges) and makes you immune for a moment. Then it recharges on its own timer (CheatDeathCooldown). The one-hit curse still kills.");
        CheatDeathCooldown = cfg.Bind("LastGrain", "CheatDeathCooldown", 180f,
            new ConfigDescription("Seconds before the cheat-death save is ready again (separate from Last Grain's own Cooldown).", new AcceptableValueRange<float>(10f, 1800f)));
        CheatDeathImmunity = cfg.Bind("LastGrain", "CheatDeathImmunity", 0.5f,
            new ConfigDescription("Seconds of immunity right after a save (so the next hit of the same swarm doesn't finish you).", new AcceptableValueRange<float>(0f, 5f)));
        BubbleIntensity = cfg.Bind("Visual", "BubbleIntensity", 1f,
            new ConfigDescription("How strongly the clock dial is drawn overall (face, numerals, hands, rim, sparkles): 0 = invisible, 1 = normal.",
                new AcceptableValueRange<float>(0f, 2f)));
        FaceOpacity = cfg.Bind("Visual", "FaceOpacity", 0.7f,
            new ConfigDescription("Opacity of the clock's violet face on the ground. Lower it if it hides ground hazards; the numerals, hands and rim stay visible.",
                new AcceptableValueRange<float>(0f, 1f)));
        ShowHudMarker = cfg.Bind("Visual", "ShowHudMarker", true,
            "Show the Last Grain marker on your health bar (like Spud's Frenzy marker) when you play the Hourglass Mage.");
        VertexColors = cfg.Bind("Visual", "VertexColors", VertexColorMode.None,
            "Vertex colours given to the model. The game's wizard shader uses the mesh's vertex colour as an effect mask; " +
            "if the model looks wrong in game (too dark, glowing, flat), try White or Black.");
        SlowedEnemyEffect = cfg.Bind("Visual", "SlowedEnemyEffect", true,
            "Sand around every enemy the bubble is slowing (visual only, shown on every player's screen).");
        DialStyle = cfg.Bind("Visual", "DialStyle", DialStyleMode.BrassSepia,
            "BrassSepia (0.8.0): a painted brass clock with chunky markers and one long hand over an old-photo sepia interior (framed by the shrine border, " +
            "Visual.ShrineBorder). Shrine (0.9.x): the shrine border alone. " +
            "Classic: the glowing game-shader dial of 0.5-0.7.11 (Game is the same). Painted: the 0.4.x painted dial.");
        // 0.8.0: Stefan picked look D. A config still on the old default (Game) moves to it; Classic or Painted stay.
        // 0.9.2 (Stefan): the brass dial inside, the shrine border around it; a config moved to Shrine by 0.9.0/0.9.1 (or on Game) comes back
        if (DialStyle.Value == DialStyleMode.Game || DialStyle.Value == DialStyleMode.Shrine)
        {
            DialStyle.Value = DialStyleMode.BrassSepia;
            DialStyleMigrated = true;
        }

        ShrineBorder = cfg.Bind("Visual", "ShrineBorder", true,
            "0.9.2: the shrine border around Last Grain's dial: one ring of painted brass plates with gold glowing gaps, the game's magic-circle edge and a low gold wall.");
        ShrineStrokes = cfg.Bind("Visual", "ShrineStrokes", false, "DialStyle Shrine only: the 0.9.1 brushed ticks and hand.");
        SlowedLook = cfg.Bind("Visual", "SlowedLook", SlowedLookMode.GoldRim,
            "0.9.3: how the enemies a Last Grain bubble slows look: GoldRim (a pulsing gold rim light, always gold) or Sand (the 0.8.x sand).");
        DialParticles = cfg.Bind("Visual", "DialParticles", false,
            "0.9.6: the 0.8.x sand inside Last Grain (orbiting sand, suck-in, unfold burst, tick flash, rim sparkles). Off: only the clock, the border, the rims and the cogs inside.");
        ShrinePlateRim = cfg.Bind("Visual", "ShrinePlateRim", false, "0.9.6: a gold outline around each border plate (off: the gold is only in the gaps).");
        TimeGhosts = cfg.Bind("Visual", "TimeGhosts", false,
            "Gold afterimages behind slowed enemies instead of the sand (0.9.1 experiment, off: a replacement for the sand is being designed).");
        SepiaStrength = cfg.Bind("Visual", "SepiaStrength", 0.7f,
            new ConfigDescription("BrassSepia: how strongly the ground inside the dial turns old-photo sepia (0 = not at all).", new AcceptableValueRange<float>(0f, 1f)));
        FeelShake = cfg.Bind("Feel", "ScreenShake", true, "A small screen shake when your Last Grain opens and closes (never for other players' bubbles).");
        FeelSounds = cfg.Bind("Feel", "Sounds", true, "Game sounds for Last Grain: activation, a tick every second, the end (other players' at half volume).");
        FeelHaptics = cfg.Bind("Feel", "Haptics", true, "A short controller rumble when your Last Grain opens.");
        FeelSnapshot = cfg.Bind("Feel", "Snapshot", false, "Also run the game's 'dark sludge' audio snapshot (muffled sound) while your bubble is open.");
        SoundActivation = cfg.Bind("Feel", "ActivationSound", "bell spawn",
            "FMOD event for the activation: a full event path (event:/...) or words that must all appear in the path (picked from the game's banks; logged).");
        SoundTick = cfg.Bind("Feel", "TickSound", "timertick", "FMOD event for each tick (words or a full path; the final-seconds variant is skipped).");
        SoundFinalTick = cfg.Bind("Feel", "FinalTickSound", "timertick finalseconds", "FMOD event for the ticks in the last 3 seconds.");
        SoundEnd = cfg.Bind("Feel", "EndSound", "bell detonate", "FMOD event for the end of the bubble.");
        SoundSave = cfg.Bind("Feel", "SaveSound", "shatter", "0.9.29: FMOD event for the cheat-death save (words or a full path); nothing matching = silent.");
        SoundSnapshot = cfg.Bind("Feel", "SnapshotSound", "snapshot darksludge", "FMOD snapshot used when Feel.Snapshot is on.");
        DialPalette = cfg.Bind("Visual", "DialPalette", DialPaletteName.SunlitGold,
            "Colours of the clock dial (game style): SunlitGold (A), AmberSand (B), FrozenTime (C), Minimal (D, rim and hands only), " +
            "SandVortex (E, mostly sand), Classic (the 0.5-0.6.2 violet look). Previews: docs/concepts/last-grain/options_v2.");
        UseVfxBundle = cfg.Bind("Visual", "UseVfxBundle", true,
            "Game style only: use the mod's Unity-made effects (HourglassVfx.bundle: particle sand, sparkles, bursts). Off = the 0.5.0 dial built in code.");
        Rig = cfg.Bind("Model", "Rig", RigMode.Own,
            "Own: the Hourglass Mage's own skeleton with its own Idle, Run and Flip animations. Eugenie: the 0.2.0 fallback, " +
            "the hourglass mesh on Eugenie's skeleton with her animations (use it if the own rig misbehaves). Restart the game after changing.");
        PocketWatchSkin = cfg.Bind("Model", "PocketWatchSkin", true,
            "Offer Horatio's second skin, the Pocket Watch (ticking clock hands that rewind on Last Grain). Off = only the Sandglass " +
            "(a saved Pocket Watch choice falls back to it). Everyone in a co-op lobby needs the same setting, like the same mod version. " +
            "Restart the game after changing.");
        CandleSkin = cfg.Bind("Model", "CandleSkin", true,
            "Offer the Candle Clock skin (a wax candle with a flickering flame that flares on Last Grain). Same setting for every co-op player. Restart after changing.");
        CuckooSkin = cfg.Bind("Model", "CuckooSkin", true,
            "Offer the Cuckoo Clock skin (ticking dial hands, a bird that pops out on Last Grain and level-ups). Same setting for every co-op player. Restart after changing.");
        HeadSpring = cfg.Bind("Model", "HeadSpring", true,
            "The heavy glass leans and wobbles with Horatio's real movement (starting, stopping, turning) and settles.");
        HeadStiffness = cfg.Bind("Model", "HeadSpringStiffness", 90f, "Spring constant: higher = quicker, snappier wobble.");
        HeadDamping = cfg.Bind("Model", "HeadSpringDamping", 9f, "Damping: higher settles sooner; 19 = no overshoot at all.");
        HeadGain = cfg.Bind("Model", "HeadSpringGain", 0.35f, "Degrees of lean per m/s² of acceleration.");
        HeadMaxTilt = cfg.Bind("Model", "HeadSpringMaxTilt", 4f, "Largest lean in degrees, at most 4 (the hourglass rocks on its base; more would lift the rim off the body).");
        DebugHotkey = cfg.Bind("Debug", "Hotkey", false,
            "For testing: Ctrl+G opens the bubble on your own Hourglass Mage right away (cooldown and health ignored); " +
            "Ctrl+F12 saves a screenshot any time (menu, select screen, run) into BepInEx/HourglassCaptures.");
        VisualSelfTest = cfg.Bind("Debug", "VisualSelfTest", false,
            "Developer check: once you're in a run as Horatio (solo or host), plays a scripted look at Last Grain and every " +
            "Borrowed Time element, saves captures into BepInEx/HourglassCaptures/selftest_<time>, logs frame times, then QUITS the game. Leave off.");
        SelfTestAutoRun = cfg.Bind("Debug", "SelfTestAutoRun", false,
            "Developer check, with VisualSelfTest on: walks the menus into a solo run by itself (Play solo, then ready with the selected character), so the self-test runs unattended. Leave off.");
        SelfTestWatchdogMinutes = cfg.Bind("Debug", "SelfTestWatchdogMinutes", 4,
            new ConfigDescription("With VisualSelfTest on: if the self-test hasn't finished this many minutes after the game started, it logs it and quits the game (0 = never).",
                new AcceptableValueRange<int>(0, 120)));
        PassiveStat = cfg.Bind("Model", "PassiveStat", StatType.XPGain,
            "0.9.21: Horatio's passive stat, like the vanilla wizards' (Reginald Luck +2, MoonMage XPGain +3, ...). Restart after changing.");
        PassiveValue = cfg.Bind("Model", "PassiveValue", 3f,
            "0.9.21: the passive stat's value, in the game's own units (XPGain +3 = MoonMage's). 0 = no passive. Restart after changing.");
        SelfTestCharacter = cfg.Bind("Debug", "SelfTestCharacter", -1,
            "Developer check (balance), with SelfTestAutoRun: the wizard the run is played as (a vanilla CharacterId: 0 Reginald, 6 Hatty, 9 Smithy, ...); -1 = Horatio. The save's selection is put back.");
        SelfTestSkin = cfg.Bind("Debug", "SelfTestSkin", -1,
            "Developer check (balance), with SelfTestCharacter: the vanilla wizard's skin for the run (a SkinId; a Prestige skin starts with the prestige spell). " +
            "-1 = the save's. The save's skin is put back.");
        SelfTestGrants = cfg.Bind("Debug", "SelfTestGrants", "",
            "Developer check (balance), Soak scope: Borrowed Time's red upgrades granted for the soak, comma-separated (204 Overkill, 205 Chain, 206 Haste, 207 +1 cog). Empty = none.");
        SelfTestVariants = cfg.Bind("Debug", "SelfTestVariants", "",
            "Developer check (balance), Soak scope, Test Kit 0.3.24+: red variants granted to the starting attack (slot 0), 'Name=count|Name=count'. " +
            "The attack's variant list is always logged. A leading '~' grants them only after the first control window (that window is the no-reds reference). Empty = none.");
        SelfTestBurstCaptures = cfg.Bind("Debug", "SelfTestBurstCaptures", false,
            "Developer check (visual), Soak scope: 20 s into the soak, 16 full-screen captures 0.25 s apart plus close-ups of split bolts, " +
            "each logged with the flying bolts (ours, splits, ones still showing the Orb) and the pop shakes so far.");
        SelfTestReleaseCheck = cfg.Bind("Debug", "SelfTestReleaseCheck", false,
            "Developer check (visual), Soak scope: 0.9.29's release checks: Last Grain close-ups with an Earth-infused spell (the dial must stay " +
            "translucent), a second bubble, then (after any icon captures) the cheat-death save: two lethal hits, god mode off for that step only.");
        SelfTestIconCaptures = cfg.Bind("Debug", "SelfTestIconCaptures", false,
            "Developer check (visual), Soak scope: Borrowed Time's icon with Fire, Ice and Fire+Lightning: the HUD spell slot, a level-up card and " +
            "the red (variant) store, each captured while open (with the UI).");
        SelfTestMatrix = cfg.Bind("Debug", "SelfTestMatrix", false,
            "Developer check (balance), Soak scope: instead of one 75 s soak, every element and pair in turn for 30 s (the cogs, their ticks and pops forced to it), " +
            "logged with its run time, so the Test Kit's damage log gives Borrowed Time's damage per element.");
        SelfTestMatrixPasses = cfg.Bind("Debug", "SelfTestMatrixPasses", 2,
            new ConfigDescription("Developer check (balance), with SelfTestMatrix: how many times the whole element list is measured (each window after a fresh no-element control).", new AcceptableValueRange<int>(1, 10)));
        SelfTestMatrixElements = cfg.Bind("Debug", "SelfTestMatrixElements", "",
            "Developer check (balance), with SelfTestMatrix: only these elements (comma-separated element numbers); empty = all.");
        SelfTestSingleTarget = cfg.Bind("Debug", "SelfTestSingleTarget", false,
            "Developer check (balance), Soak scope: during the 75 s soak only one enemy is kept (the nearest; the others are despawned as they come), " +
            "so the damage log measures single-target damage. Off: the Test Kit's horde, a pack fight.");
        SelfTestStartLevel = cfg.Bind("Debug", "SelfTestStartLevel", 0,
            "Developer check (balance), Soak scope: raises the party to this level first (XP, as the Test Kit's +1 level does; level-ups auto-picked), then soaks 75 s. 0 = from the start.");
        SelfTestScope = cfg.Bind("Debug", "SelfTestScope", SelfTestScopeMode.Full,
            "What the visual self-test covers: Full (Last Grain, every Borrowed Time element and combo, the red upgrades), LastGrainOnly (about 30 s: Last Grain's shots, then it quits) " +
            "TickProcs (one wound per element and combo for 3.5 s each, logging the tick procs; no captures) " +
            "or WoundOnly (about 30 s: cogs at 0 / 50 / 100 % for ten elements, and a full cog's flicker over 3 frames) " +
            "or Soak (no captures: 75 s of the run as it plays, for the Test Kit's damage log, then it quits).");
        CaptureOnHotkey = cfg.Bind("Debug", "CaptureOnHotkey", false,
            "With Hotkey on: Ctrl+G (Last Grain) and Ctrl+K (Borrowed Time, Spell.DebugWoundKey) also save ONE screenshot (2 s into the bubble, " +
            "1.5 s after the pin). Off by default: the game build has no ScreenCapture, so a shot re-renders the cameras " +
            "and hitches for a moment.");
        SkinCaptures = cfg.Bind("Debug", "SkinCaptures", false,
            "For testing the skins: saves screenshots into BepInEx/HourglassCaptures/skins whenever a Horatio skin model shows up " +
            "(select screen, lobby, run): 1.5 s and 4 s after it appears and 1 s into its Select. Leave off.");
        UnlockAllSkins = cfg.Bind("Debug", "UnlockAllSkins", false,
            "For testing: every Horatio skin is unlocked, whatever his rank and prestige (normally the Pocket Watch opens at rank 3, " +
            "the Candle Clock at rank 6 and the Cuckoo Clock at Prestige 1). Leave off.");
        SkinCaptureTour = cfg.Bind("Debug", "SkinCaptureTour", "",
            "For testing the skins without anyone at the keyboard: \"menus,1002\" walks into a solo game, shows every Horatio skin in the " +
            "lobby and on the select screen, then plays a short run as skin 1002, saving screenshots into BepInEx/HourglassCaptures/tour, " +
            "and quits the game. It changes your selected character for the tour and puts it back. Leave empty.");
    }

    public static LastGrainSettings Settings() => new()
    {
        HpThreshold = HpThreshold.Value,
        Duration = Duration.Value,
        Cooldown = Cooldown.Value,
        Radius = Radius.Value,
        SlowFactor = SlowFactor.Value,
    };
}
