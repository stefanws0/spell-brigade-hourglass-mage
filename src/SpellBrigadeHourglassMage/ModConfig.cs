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
    /// <summary>Drawn with the game's own magic-circle shader (MagicGlow) and white brush masks.</summary>
    Game,

    /// <summary>The 0.4.x painted dial with the mod's own simple shader.</summary>
    Painted,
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
    public static ConfigEntry<bool> SkinCaptures = null!;
    public static ConfigEntry<string> SkinCaptureTour = null!;
    public static ConfigEntry<RigMode> Rig = null!;
    public static ConfigEntry<bool> PocketWatchSkin = null!, CandleSkin = null!, CuckooSkin = null!;

    /// <summary>Whether a skin is switched on (the Sandglass always is).</summary>
    public static bool SkinEnabled(int skinId) => skinId switch
    {
        Ids.PocketWatchSkinId => PocketWatchSkin.Value,
        Ids.CandleSkinId => CandleSkin.Value,
        Ids.CuckooSkinId => CuckooSkin.Value,
        _ => Skins.IsOurs(skinId),
    };
    public static ConfigEntry<DialStyleMode> DialStyle = null!;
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
            "Violet and gold sand around every enemy the bubble is slowing (visual only, shown on every player's screen).");
        DialStyle = cfg.Bind("Visual", "DialStyle", DialStyleMode.Game,
            "Game: the clock dial is drawn with the game's own magic-circle shader (found in memory at runtime) and brush masks. " +
            "Painted: the 0.4.x painted dial. Game falls back to Painted by itself if the game's shader isn't found.");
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
            "For testing: Ctrl+G opens the bubble on your own Hourglass Mage right away (cooldown and health ignored) and saves two screenshots " +
            "into BepInEx/HourglassCaptures (0.6 s and 3 s in); Ctrl+F12 saves a screenshot any time (menu, select screen, run).");
        SkinCaptures = cfg.Bind("Debug", "SkinCaptures", false,
            "For testing the skins: saves screenshots into BepInEx/HourglassCaptures/skins whenever a Horatio skin model shows up " +
            "(select screen, lobby, run): 1.5 s and 4 s after it appears and 1 s into its Select. Leave off.");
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
